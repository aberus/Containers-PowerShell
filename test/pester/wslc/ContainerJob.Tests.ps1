#Requires -Version 7.6
#Requires -Modules @{ ModuleName = 'Pester'; ModuleVersion = '5.0' }

<#
.DESCRIPTION
    Tests pulling missing images, attached output, restarting, and running WSLC containers as jobs. Needs
    WSL 3.0 or later, internet access, and the module built by build.ps1.

    Everything runs in a session of its own. Pass @session to every command that takes it:
    without a session name, commands use the user's default session, and its containers.
#>

BeforeAll {
    $modulePath = Join-Path $PSScriptRoot '..\..\..\bin\WSLC\WSLC.psd1'
    if (!(Test-Path $modulePath)) {
        throw 'The WSLC module was not found. Run build.ps1 first.'
    }

    Import-Module $modulePath -Force

    $id = [guid]::NewGuid().ToString('N').Substring(0, 8)
    $testRoot = Join-Path ([IO.Path]::GetTempPath()) "wslc-tests-$id"
    $session = @{ SessionName = "wslc-tests-$id" }
    $null = New-WslcContainerSession -Name $session.SessionName -StoragePath (Join-Path $testRoot 'main')

    # Runs a shell command in a new container, as a job.
    function Start-TestJob([string] $Command, [hashtable] $Options = @{}) {
        Invoke-WslcContainerImage alpine @session @Options -AsJob -Command sh, -c, $Command
    }
}

AfterAll {
    if ($session) {
        Get-Job | Where-Object PSJobTypeName -eq 'ContainerJob' | Remove-Job -Force
        Get-WslcContainer @session | Remove-WslcContainer @session -Force
        Stop-WslcContainerSession -Name $session.SessionName
        # The service can hold on to the storage for a moment.
        foreach ($attempt in 1..10) {
            Remove-Item $testRoot -Recurse -Force -ErrorAction SilentlyContinue
            if (!(Test-Path $testRoot)) { break }
            Start-Sleep -Milliseconds 500
        }
    }
}

# First, while the session has no images yet.
Describe 'Missing images' {
    It 'are pulled when creating a container' {
        Get-WslcContainerImage @session | Should -BeNullOrEmpty
        New-WslcContainer alpine @session -Command true | Should -Not -BeNullOrEmpty
        (Get-WslcContainerImage @session).Name | Should -Be 'alpine:latest'
    }

    It 'that cannot be pulled are an error' {
        { New-WslcContainer docker.io/library/no-such-image-wslc @session -ErrorAction Stop } | Should -Throw
    }
}

Describe 'Attached output' {
    It 'keeps characters that arrive in two parts' {
        # The output goes to the host, so it takes another process, with its own session, to read it.
        $script = {
            param($module, $name, $storage)
            [Console]::OutputEncoding = [Text.Encoding]::UTF8
            Import-Module $module
            $null = New-WslcContainerSession -Name $name -StoragePath $storage
            try {
                Invoke-WslcContainerImage alpine -SessionName $name -RemoveAutomatically -Command sh, -c, "printf '<\304'; sleep 0.5; printf '\215>\n'"
            }
            finally {
                Stop-WslcContainerSession -Name $name
            }
        }

        $encoding = [Console]::OutputEncoding
        try {
            [Console]::OutputEncoding = [Text.Encoding]::UTF8
            $file = Join-Path $testRoot 'attached.ps1'
            Set-Content $file $script.ToString()
            $output = & (Get-Process -Id $PID).Path -NoProfile -File $file $modulePath "$($session.SessionName)-attached" (Join-Path $testRoot 'attached')
        }
        finally {
            [Console]::OutputEncoding = $encoding
        }

        $output | Should -Contain "<$([char]0x10D)>"
    }
}

Describe 'A failing exit code' {
    It 'is an error when running an image, which still removes the container' {
        { Invoke-WslcContainerImage alpine @session -Name failed -RemoveAutomatically -Command sh, -c, 'exit 4' -ErrorAction Stop } |
            Should -Throw '*exit code: 4*'
        { Get-WslcContainer failed @session -ErrorAction Stop } | Should -Throw
    }

    It 'is reported once, and the container is still returned' {
        $container = Invoke-WslcContainerImage alpine @session -PassThru -Command sh, -c, 'exit 4' -ErrorVariable problems -ErrorAction SilentlyContinue
        $container.State | Should -Be 'Exited'
        $problems | Should -HaveCount 1
    }

    It 'is an error when starting a container with -Attach, but not without' {
        $container = New-WslcContainer alpine @session -Command sh, -c, 'exit 4'
        { $container | Start-WslcContainer @session -Attach -ErrorAction Stop } | Should -Throw '*exit code: 4*'
        { $container | Start-WslcContainer @session -ErrorAction Stop } | Should -Not -Throw
    }

    It 'is an error for a command in a running container' {
        $container = New-WslcContainer alpine @session -Command sleep, 100
        $container | Start-WslcContainer @session
        { $container | Start-WslcContainerProcess @session -Command sh, -c, 'exit 4' -ErrorAction Stop } | Should -Throw '*exit code: 4*'
        { $container | Start-WslcContainerProcess @session -Command true -ErrorAction Stop } | Should -Not -Throw
    }
}

Describe 'A container that has exited' {
    BeforeAll {
        # Counts its runs in a file.
        $container = New-WslcContainer alpine @session -Name restarted -Command sh, -c, 'echo run >> /runs; wc -l < /runs'
        function Wait-Exit { Wait-WslcContainer restarted @session -ErrorAction Stop }
    }

    It 'can be started again by name' {
        Start-WslcContainer restarted @session -ErrorAction Stop
        Wait-Exit
        Start-WslcContainer restarted @session -ErrorAction Stop
        Wait-Exit
    }

    It 'can be started again from the object that created it' {
        $container | Start-WslcContainer @session -ErrorAction Stop
        Wait-Exit
        $container | Start-WslcContainer @session -ErrorAction Stop
        Wait-Exit
    }

    It 'can be started again with -Attach' {
        Start-WslcContainer restarted @session -Attach -ErrorAction Stop
        (Get-WslcContainer restarted @session).State | Should -Be 'Exited'
    }

    It 'can be started again as a job, which returns the output of that run only' {
        Start-WslcContainer restarted @session -AsJob -ErrorAction Stop | Receive-Job -Wait | Should -Be '6'
        $container | Start-WslcContainer @session -AsJob -ErrorAction Stop | Receive-Job -Wait | Should -Be '7'
    }

    It 'is not affected by starting it while it runs' {
        $running = New-WslcContainer alpine @session -Command sleep, 100
        $running | Start-WslcContainer @session -ErrorAction Stop
        try { $running | Start-WslcContainer @session -ErrorAction Stop } catch { }
        $running.State | Should -Be 'Running'
        $running.InitProcess.State | Should -Be 'Running'
    }
}

Describe 'Container jobs' {
    It 'return the output line by line' {
        $output = Start-TestJob 'echo one; echo; printf three' @{ RemoveAutomatically = $true } | Receive-Job -Wait -AutoRemoveJob
        $output | Should -Be 'one', '', 'three'
    }

    It 'keep every line and character of long output' {
        $character = [char]0x10D
        $output = Start-TestJob "i=0; while [ `$i -lt 20000 ]; do echo `"$character `$i`"; i=`$((i+1)); done" | Receive-Job -Wait
        $output.Count | Should -Be 20000
        $output[0] | Should -Be "$character 0"
        $output[-1] | Should -Be "$character 19999"
        @($output | Where-Object { $_[0] -ne $character }).Count | Should -Be 0
    }

    It 'complete on exit code 0, whatever is written to standard error' {
        $job = Start-TestJob 'echo warning >&2; echo fine'
        $output = $job | Receive-Job -Wait -ErrorVariable problems -ErrorAction SilentlyContinue
        $job.State | Should -Be 'Completed'
        $output | Should -Be 'fine'
        $problems | Should -HaveCount 1
        "$problems" | Should -Be 'warning'
    }

    It 'fail with a reason on another exit code' {
        $job = Start-TestJob 'exit 3'
        $null = $job | Receive-Job -Wait -ErrorVariable problems -ErrorAction SilentlyContinue
        $job.State | Should -Be 'Failed'
        $job.JobStateInfo.Reason.Message | Should -BeLike '*exit code: 3'
        $problems.FullyQualifiedErrorId | Should -BeLike 'JobStateFailed*'
    }

    It 'can start an existing container, by name or from the pipeline' {
        $null = New-WslcContainer alpine @session -Name existing -Command echo, hello
        Start-WslcContainer existing @session -AsJob | Receive-Job -Wait | Should -Be 'hello'
        New-WslcContainer alpine @session -Command echo, hello | Start-WslcContainer @session -AsJob | Receive-Job -Wait | Should -Be 'hello'
    }

    It 'are named after the container, or by -JobName, which implies -AsJob' {
        (Start-TestJob 'true' @{ Name = 'named' }).Name | Should -Be 'named'
        (Invoke-WslcContainerImage alpine @session -JobName other -Command true).Name | Should -Be 'other'
    }

    It 'are found and removed by the job cmdlets, which keeps the container' {
        $job = Start-TestJob 'true' @{ Name = 'kept' }
        $null = Wait-Job $job -Timeout 30
        (Get-Job -Name kept).Id | Should -Be $job.Id
        (Get-Job -Id $job.Id).Name | Should -Be 'kept'
        Remove-Job $job
        Get-Job | Where-Object Id -eq $job.Id | Should -BeNullOrEmpty
        (Get-WslcContainer kept @session).State | Should -Be 'Exited'
    }

    It 'stop their container and keep the output' {
        $job = Start-TestJob 'trap "echo bye; exit 0" TERM; echo up; while :; do sleep 0.1; done' @{ Name = 'stopped' }
        while (!$job.HasMoreData -and $job.State -eq 'Running') { Start-Sleep -Milliseconds 50 }
        Stop-Job $job
        $job.State | Should -Be 'Stopped'
        $job | Receive-Job | Should -Be 'up', 'bye'
        (Get-WslcContainer stopped @session).State | Should -Be 'Exited'
    }

    It 'stop in parallel' {
        # Each ignores the signal, and is killed after 10 seconds.
        $jobs = 1..3 | ForEach-Object { Start-TestJob 'exec sleep 100' }
        (Measure-Command { $jobs | Stop-Job }).TotalSeconds | Should -BeLessThan 20
        $jobs.State | Should -Be 'Stopped', 'Stopped', 'Stopped'
    }

    It 'are not created when the container cannot start' {
        $count = @(Get-Job).Count
        { Invoke-WslcContainerImage alpine @session -AsJob -Command no-such-command -ErrorAction Stop } | Should -Throw
        @(Get-Job).Count | Should -Be $count
    }

    It 'cannot be combined with <_>' -ForEach 'Detach', 'Input', 'PassThru' {
        $options = @{ $_ = $true }
        { Invoke-WslcContainerImage alpine @session @options -AsJob -Command true } | Should -Throw '*cannot be combined*'
    }
}

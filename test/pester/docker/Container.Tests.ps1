#Requires -Modules @{ ModuleName = 'Pester'; ModuleVersion = '5.0' }

<#
.DESCRIPTION
    Tests creating, starting, running and building containers. Needs the module built by
    build.ps1, internet access, and a docker daemon that runs Linux containers: the one that the
    docker command would use. Skipped when there is none.

    Everything the tests create has a name of its own and is removed afterwards. The alpine image
    is pulled when it is missing, and kept.
#>

BeforeDiscovery {
    $modulePath = Join-Path $PSScriptRoot '..\..\..\bin\Docker\Docker.psd1'
    $skip = $true
    if (Test-Path $modulePath) {
        Import-Module $modulePath -Force
        try {
            $null = Get-Container -ErrorAction Stop
            $skip = $false
        }
        catch {
            Write-Warning "Skipping the container tests, because no docker daemon answers: $($_.Exception.GetBaseException().Message)"
        }
    }
    else {
        Write-Warning 'Skipping the container tests, because the module is not built. Run build.ps1 first.'
    }
}

Describe 'Containers' -Skip:$skip {
    BeforeAll {
        $prefix = "docker-tests-$([guid]::NewGuid().ToString('N').Substring(0, 8))"
        $folder = (New-Item -ItemType Directory (Join-Path ([IO.Path]::GetTempPath()) $prefix)).FullName
        # The containers need no network, and not every daemon has one.
        $offline = @{ HostConfiguration = New-ContainerHostConfig -NetworkMode none }

        function Get-TestContainer([string] $Name) {
            Get-Container -All | Where-Object Names -contains "/$prefix-$Name"
        }
    }

    AfterAll {
        if ($prefix) {
            Get-Container -All | Where-Object { $_.Names -like "/$prefix-*" } | Remove-Container -Force
            # The second is built from the first, so it has to go before it. By name, since
            # removing an image by its id would take any other tags with it.
            $tags = (Get-ContainerImage).RepoTags
            "$prefix-two`:v2", "$prefix-one`:latest" | Where-Object { $_ -in $tags } | ForEach-Object { Remove-ContainerImage $_ }

            Remove-Item $folder -Recurse -Force
        }
    }

    It 'can be created, which pulls a missing image' {
        $container = New-Container alpine:latest -Name "$prefix-new" @offline -Command echo, hello -ErrorAction Stop
        $container.Names | Should -Be "/$prefix-new"
        $container.State | Should -Be 'created'
        (Get-ContainerImage alpine:latest).RepoTags | Should -Contain 'alpine:latest'
    }

    It 'get the limits of a host configuration' {
        $limits = New-ContainerHostConfig -NetworkMode none -Memory 64mb -CapDrop ALL -RestartPolicyName on-failure -RestartPolicyMaximumRetryCount 2
        $null = New-Container alpine:latest -Name "$prefix-limits" -HostConfiguration $limits -ErrorAction Stop
        $actual = (Get-ContainerDetail "$prefix-limits").HostConfig
        $actual.Memory | Should -Be 64MB
        $actual.CapDrop | Should -Be 'ALL'
        $actual.RestartPolicy.Name | Should -Be 'OnFailure'
        $actual.RestartPolicy.MaximumRetryCount | Should -Be 2
    }

    It 'can be started and waited for' {
        $container = New-Container alpine:latest -Name "$prefix-start" @offline -Command true -ErrorAction Stop
        $container | Start-Container -ErrorAction Stop
        $container | Wait-Container -ErrorAction Stop
        (Get-TestContainer start).State | Should -Be 'exited'
    }

    It 'report a failing exit code when waited for' {
        $container = New-Container alpine:latest -Name "$prefix-fail" @offline -Command sh, -c, 'exit 3' -ErrorAction Stop
        $container | Start-Container -ErrorAction Stop
        { $container | Wait-Container -ErrorAction Stop } | Should -Throw '*exit code: 3*'
    }

    It 'can be run detached, stopped and removed' {
        $container = Invoke-ContainerImage alpine:latest -Name "$prefix-detach" @offline -Detach -PassThru -ErrorAction Stop -Command sh, -c, 'trap "exit 0" TERM; while :; do sleep 0.1; done'
        $container.State | Should -Be 'running'
        Stop-Container "$prefix-detach" -ErrorAction Stop
        (Get-TestContainer detach).State | Should -Be 'exited'
        Remove-Container "$prefix-detach" -Force -ErrorAction Stop
        Get-TestContainer detach | Should -BeNullOrEmpty
    }

    It 'can exchange files with the host' {
        Set-Content (Join-Path $folder 'in.txt') 'from the host'
        $null = New-Container alpine:latest -Name "$prefix-copy" @offline -Command cp, /tmp/in.txt, /tmp/out.txt -ErrorAction Stop
        Copy-ContainerFile "$prefix-copy" -Path (Join-Path $folder 'in.txt') -Destination /tmp -ToContainer -ErrorAction Stop
        Start-Container "$prefix-copy" -ErrorAction Stop
        Wait-Container "$prefix-copy" -ErrorAction Stop
        Copy-ContainerFile "$prefix-copy" -Path /tmp/out.txt -Destination $folder -ErrorAction Stop
        Get-Content (Join-Path $folder 'out.txt') | Should -Be 'from the host'
    }

    It 'can use an image built from another built image' {
        $context = (New-Item -ItemType Directory (Join-Path $folder 'context')).FullName
        Set-Content (Join-Path $context 'one.txt') $prefix
        Set-Content (Join-Path $context 'Dockerfile') 'FROM alpine:latest', 'COPY one.txt /one.txt'
        (New-ContainerImage $context -Repository "$prefix-one" -ErrorAction Stop).RepoTags | Should -Be "$prefix-one`:latest"
        Set-Content (Join-Path $context 'Dockerfile') "FROM $prefix-one", "CMD [`"grep`", `"$prefix`", `"/one.txt`"]"
        (New-ContainerImage $context -Repository "$prefix-two" -Tag v2 -ErrorAction Stop).RepoTags | Should -Be "$prefix-two`:v2"

        # Fails when the file did not make it into the image.
        $container = Invoke-ContainerImage "$prefix-two`:v2" -Name "$prefix-built" @offline -Detach -PassThru -ErrorAction Stop
        $container | Wait-Container -ErrorAction Stop
    }

    Context 'that are attached' -Skip:([Console]::IsOutputRedirected) {
        # The output goes straight to the console, which is why these need one.
        It 'report a failing exit code, and are still removed' {
            { Invoke-ContainerImage alpine:latest -Name "$prefix-code" @offline -RemoveAutomatically -Command sh, -c, 'exit 4' -ErrorAction Stop } |
                Should -Throw '*exit code: 4*'
            Get-TestContainer code | Should -BeNullOrEmpty
        }

        It 'report it once, and still return the container' {
            $container = Invoke-ContainerImage alpine:latest -Name "$prefix-once" @offline -PassThru -Command sh, -c, 'exit 4' -ErrorVariable problems -ErrorAction SilentlyContinue
            $container.State | Should -Be 'exited'
            $problems | Should -HaveCount 1
        }

        It 'report it when the daemon removes the container' {
            $automatic = New-ContainerHostConfig -NetworkMode none -AutoRemove
            { Invoke-ContainerImage alpine:latest -Name "$prefix-auto" -HostConfiguration $automatic -Command sh, -c, 'sleep 0.5; exit 4' -ErrorAction Stop } |
                Should -Throw '*exit code: 4*'
        }

        It 'report it when an existing container is started' {
            $container = New-Container alpine:latest -Name "$prefix-existing" @offline -Command sh, -c, 'exit 4' -ErrorAction Stop
            { $container | Start-Container -Attach -ErrorAction Stop } | Should -Throw '*exit code: 4*'
            { $container | Start-Container -ErrorAction Stop } | Should -Not -Throw
        }

        It 'report that of a command in a running container' {
            $container = Invoke-ContainerImage alpine:latest -Name "$prefix-exec" @offline -Detach -PassThru -Command sleep, 100 -ErrorAction Stop
            { $container | Start-ContainerProcess -Command sh, -c, 'exit 4' -ErrorAction Stop } | Should -Throw '*exit code: 4*'
            { $container | Start-ContainerProcess -Command true -ErrorAction Stop } | Should -Not -Throw
        }
    }

    It 'can be run attached, and removed afterwards' -Skip:([Console]::IsOutputRedirected) {
        # The output goes straight to the console, which is why this needs one.
        Invoke-ContainerImage alpine:latest -Name "$prefix-attached" @offline -RemoveAutomatically -Command echo, attached -ErrorAction Stop
        Get-TestContainer attached | Should -BeNullOrEmpty
    }
}

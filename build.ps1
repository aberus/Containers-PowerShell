#Requires -Version 7.6
#Requires -Modules Microsoft.PowerShell.PlatyPS

<#
.SYNOPSIS
Builds the Docker and WSLC modules, with their help, into bin\Docker and bin\WSLC.

.DESCRIPTION
Each module's version comes from its manifest. The build fails if a module does not load, or if
its help markdown does not match its cmdlets.

.EXAMPLE
./build.ps1

.EXAMPLE
./build.ps1 -Install

.EXAMPLE
./build.ps1 -Repository Local
#>
[CmdletBinding()]
param(
    # Also install both modules for the current user of PowerShell 7.
    [switch] $Install,

    # Install through this registered repository, which has to be a local folder, instead of a
    # temporary one. The packages stay in it, replacing any of the same version. Implies -Install.
    [string] $Repository
)

$ErrorActionPreference = 'Stop'

# Checked before building, and so that the modules are never published online.
if ($Repository -and !(Get-PSResourceRepository -Name $Repository).Uri.IsFile) {
    throw "The repository '$Repository' is not a local folder."
}

function Build-Module([string] $Name) {
    $source = Join-Path $PSScriptRoot "src\$Name.PowerShell"
    $output = Join-Path $PSScriptRoot "bin\$Name"

    # Start clean, so files dropped from the project do not linger in the module.
    if (Test-Path $output) {
        Remove-Item $output -Recurse -Force
    }

    dotnet publish $source -c Release -o $output
    if ($LASTEXITCODE -ne 0) {
        throw "Publishing the $Name module failed."
    }

    $manifest = Join-Path $output "$Name.psd1"

    # Compile the help markdown (Microsoft.PowerShell.PlatyPS, schema 2024-05-01) into the MAML
    # the module loads at runtime. Only the command files are compiled; Help\<module>.md is the
    # module landing page. Export-MamlCommandHelp writes into a folder named for the module, so
    # the result is copied up into en-US.
    $markdown = (Measure-PlatyPSMarkdown -Path (Join-Path $source 'Help\*.md') |
        Where-Object FileType -match 'CommandHelp').FilePath
    $staging = Join-Path $PSScriptRoot "bin\maml"
    $null = Export-MamlCommandHelp -CommandHelp (Import-MarkdownCommandHelp -Path $markdown) -OutputFolder $staging -Force
    $null = New-Item -ItemType Directory -Force -Path (Join-Path $output 'en-US')
    Copy-Item (Join-Path $staging "$Name\*.xml") (Join-Path $output 'en-US') -Force
    Remove-Item $staging -Recurse -Force

    # Check the module in a separate process, since importing it keeps its files locked. The
    # import fails when an assembly the module needs was not published with it.
    $check = {
        param($manifest, [string[]] $markdown)
        $ErrorActionPreference = 'Stop'
        $module = Import-Module $manifest -PassThru
        $expected = (Import-PowerShellDataFile $manifest).CmdletsToExport.Count
        if ($module.ExportedCmdlets.Count -ne $expected) {
            throw "The manifest lists $expected cmdlets, but $($module.ExportedCmdlets.Count) were exported."
        }

        # Update-MarkdownCommandHelp is additive rather than idempotent, so regenerating the
        # files would always show a difference. Compare the parsed help with the cmdlets instead,
        # except for what is written by hand and cannot be derived from the assembly.
        $prose = 'Description', 'Synopsis', 'Examples', 'Notes', 'RelatedLinks', 'Inputs', 'Outputs',
            'Metadata', 'ModuleName', 'Aliases', 'AliasHeaderFound', 'ModuleGuid', 'Locale',
            'ExternalHelpFile', 'OnlineVersionUrl', 'Diagnostics'
        Import-Module Microsoft.PowerShell.PlatyPS
        $help = Import-MarkdownCommandHelp -Path $markdown
        $outdated = @($module.ExportedCmdlets.Keys | Where-Object { $_ -notin $help.Title })
        foreach ($documented in $help) {
            if (!$module.ExportedCmdlets.ContainsKey($documented.Title)) {
                $outdated += $documented.Title
                continue
            }

            # WSLC is imported with a prefix, which the markdown leaves out. New-CommandHelp has to
            # get the prefixed name, or its search for existing help takes very long and fails, so
            # the names are not compared below.
            $prefixed = $documented.Title -replace '-', "-$($module.Prefix)"
            $actual = New-CommandHelp -CommandInfo (Get-Command $prefixed -Module $module.Name)
            # New-CommandHelp leaves this off the syntax items even for cmdlets that bind it.
            foreach ($syntax in $actual.Syntax) { $syntax.HasCmdletBinding = $true }
            $differences = Compare-CommandHelp -ReferenceCommandHelp $actual -DifferenceCommandHelp $documented -PropertyNamesToExclude ($prose + 'Title', 'CommandName') |
                Where-Object { $_ -match '^D ' }
            if ($differences) {
                $outdated += $documented.Title
                Write-Host "$($documented.Title):"
                $differences | ForEach-Object { Write-Host "  $_" }
            }
        }

        if ($outdated) {
            throw "The help markdown does not match these cmdlets: $($outdated -join ', ')."
        }

        "$($module.Name) $($module.Version): $expected cmdlets"
    }
    & (Get-Process -Id $PID).Path -NoProfile -Command $check -args $manifest, $markdown
    if ($LASTEXITCODE -ne 0) {
        throw "The built $Name module failed its checks."
    }
}

Build-Module Docker
Build-Module WSLC

if ($Install -or $Repository) {
    $names = 'Docker', 'WSLC'

    # Modules can only be installed from a repository, so without one this registers a
    # temporary one.
    $source = $Repository
    if ($Repository) {
        $folder = (Get-PSResourceRepository -Name $Repository).Uri.LocalPath
    }
    else {
        $source = "docker-build-$PID"
        $folder = Join-Path $PSScriptRoot 'bin\repository'
        if (Test-Path $folder) {
            Remove-Item $folder -Recurse -Force
        }
    }

    $null = New-Item -ItemType Directory -Path $folder -Force
    if (!$Repository) {
        Register-PSResourceRepository -Name $source -Uri $folder
    }

    try {
        foreach ($name in $names) {
            # A version that is already in the repository cannot be published again.
            $version = (Import-PowerShellDataFile (Join-Path $PSScriptRoot "bin\$name\$name.psd1")).ModuleVersion
            $package = Join-Path $folder "$name.$version.nupkg"
            if (Test-Path $package) {
                Remove-Item $package
            }

            Publish-PSResource -Path (Join-Path $PSScriptRoot "bin\$name") -Repository $source
        }

        foreach ($name in $names) {
            Install-PSResource -Name $name -Repository $source -Reinstall -TrustRepository
        }
    }
    finally {
        if (!$Repository) {
            Unregister-PSResourceRepository -Name $source
        }
    }

    foreach ($name in $names) {
        Get-InstalledPSResource -Name $name | Sort-Object Version | Select-Object -Last 1
    }
}

# To regenerate a module's help markdown from scratch (this discards the hand-written prose):
# Import-Module .\bin\Docker\Docker.psd1
# New-MarkdownCommandHelp -ModuleInfo (Get-Module Docker) -OutputFolder src\Docker.PowerShell\Help -WithModulePage

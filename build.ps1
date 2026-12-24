#Requires -Version 7.6
#Requires -Modules Microsoft.PowerShell.PlatyPS

<#
.SYNOPSIS
Builds the Docker and WSLC modules, with their help, into bin\Docker and bin\WSLC.

.DESCRIPTION
Each module's version comes from its manifest. On AppVeyor the build number is added to the
built copy, except for tags; the sources are never changed.

.EXAMPLE
./build.ps1

.EXAMPLE
./build.ps1 -Install
#>
[CmdletBinding()]
param(
    # Also package the Docker module into testRepo and install it from there for the current user.
    [switch] $Install
)

$ErrorActionPreference = 'Stop'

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
    if ($env:APPVEYOR_BUILD_VERSION -and $env:APPVEYOR_REPO_TAG -ne 'true') {
        $build = $env:APPVEYOR_BUILD_VERSION.Split('-')[0]
        (Get-Content $manifest -Raw) -replace "(?m)^(ModuleVersion = '[^']+)'", "`$1.$build'" |
            Set-Content $manifest -NoNewline
    }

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

    # Import in a separate process, which would otherwise keep the module's files locked. This
    # fails when an assembly the module needs was not published with it.
    $check = {
        param($manifest)
        $ErrorActionPreference = 'Stop'
        $module = Import-Module $manifest -PassThru
        $expected = (Import-PowerShellDataFile $manifest).CmdletsToExport.Count
        if ($module.ExportedCmdlets.Count -ne $expected) {
            throw "The manifest lists $expected cmdlets, but $($module.ExportedCmdlets.Count) were exported."
        }

        "$($module.Name) $($module.Version): $expected cmdlets"
    }
    & (Get-Process -Id $PID).Path -NoProfile -Command $check -args $manifest
    if ($LASTEXITCODE -ne 0) {
        throw "The built $Name module failed to load."
    }
}

Build-Module Docker
Build-Module WSLC

if ($Install) {
    $repository = Join-Path $PSScriptRoot 'testRepo'
    $null = New-Item -ItemType Directory -Force -Path $repository
    # A version that is already in the repository cannot be published again.
    Remove-Item (Join-Path $repository 'Docker.*.nupkg')

    Register-PSResourceRepository -Name test -Uri $repository -Trusted -Force
    Publish-PSResource -Path (Join-Path $PSScriptRoot 'bin\Docker') -Repository test
    Install-PSResource -Name Docker -Repository test -Reinstall
}

# To regenerate a module's help markdown from scratch (this discards the hand-written prose):
# Import-Module .\bin\Docker\Docker.psd1
# New-MarkdownCommandHelp -ModuleInfo (Get-Module Docker) -OutputFolder src\Docker.PowerShell\Help -WithModulePage

# Containers for PowerShell

Two PowerShell modules for working with containers:

* **Docker** manages a [Docker Engine](https://docs.docker.com/engine/), local or remote, running
  Linux or Windows containers. It talks to the engine directly, so the `docker` command-line tool
  is not needed.
* **WSLC** manages Linux containers that run on Windows through
  [WSL containers](https://learn.microsoft.com/en-us/windows/wsl/wsl-container), without Docker.

Both use the same cmdlet names where they can. Those of WSLC have a `Wslc` prefix, so that the two
can be used side by side: `New-Container` and `New-WslcContainer`.

This is a fork of [Microsoft/Docker-PowerShell](https://github.com/microsoft/Docker-PowerShell),
which Microsoft no longer maintains.

## Requirements

| | Docker | WSLC |
|---|---|---|
| PowerShell | Windows PowerShell 5.1, or PowerShell 7.6 or later | PowerShell 7.6 or later |
| Runs containers with | a Docker Engine | WSL 3.0 or later on Windows; networks and capabilities need WSL 3.1 |

## Installation

The modules are not published, so build them from source. The `Docker` module in the PowerShell
Gallery is a different one.

You need Windows, PowerShell 7.6 or later, the
[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and the PlatyPS module, which
compiles the help:

```powershell
Install-PSResource Microsoft.PowerShell.PlatyPS
./build.ps1
```

This builds the modules into `bin\Docker` and `bin\WSLC`. Import them from there, or copy the
folders to a directory in `$env:PSModulePath`:

```powershell
Import-Module .\bin\Docker\Docker.psd1
Import-Module .\bin\WSLC\WSLC.psd1
```

`./build.ps1 -Install` also installs both modules for the current user of PowerShell 7. Close other
windows that have them loaded first. To keep the packages in a repository of your own, which has to
be a local folder, use `./build.ps1 -Repository <name>`.

## Usage

### Docker

```powershell
# Run a command in a container that is removed afterwards.
Invoke-ContainerImage alpine -RemoveAutomatically -Command echo, hello

# Create a container with limits, and start it.
$hostConfig = New-ContainerHostConfig -Memory 512m -Cpus 1.5
New-Container nginx -Name web -HostConfiguration $hostConfig | Start-Container
Get-Container
```

The cmdlets connect to the engine that the `docker` command would use: the one in `DOCKER_HOST`,
else the current Docker context, else the local engine. Use `-HostAddress` or `-Context` to
choose another.

For an engine that requires TLS, give the folder with `cert.pem`, `key.pem` and `ca.pem`, or set
`DOCKER_TLS_VERIFY` and `DOCKER_CERT_PATH` as for the `docker` command. Certificates stored in a
Docker context are not used.

```powershell
Get-Container -HostAddress tcp://server.example.com:2376 -CertificateLocation C:\certs\server
```

### WSLC

```powershell
# Run a command in a container that is removed afterwards.
Invoke-WslcContainerImage alpine -RemoveAutomatically -Command echo, hello

# Run a container as a PowerShell job, and keep its output.
$files = Invoke-WslcContainerImage alpine -AsJob -Command ls, /etc | Receive-Job -Wait

# Start a web server in the background, on port 8080 of this computer.
Invoke-WslcContainerImage nginx -Name web -Publish 8080:80 -Detach
Get-WslcContainer
```

### Help

All cmdlets are documented: see the lists for [Docker](src/Docker.PowerShell/Help/Docker.md) and
[WSLC](src/WSLC.PowerShell/Help/WSLC.md), or use `Get-Help New-Container`.

## Development

### Tests

The tests need Pester 5 or later and the modules built by `build.ps1`:

```powershell
Invoke-Pester .\test\pester\docker, .\test\pester\wslc
```

The container tests for Docker use the engine that the `docker` command would use, which has to run
Linux containers, and are skipped when there is none. Those for WSLC need WSL, and run in a
temporary session of their own.

### Help files

The help is written in the markdown files in each module's `Help` folder. The build fails if a
cmdlet has no help file, or if a file does not match the parameters of its cmdlet. When you change
a cmdlet, edit its file by hand; `Update-MarkdownCommandHelp` duplicates existing text.

For a new cmdlet, generate a file, fill in the placeholders and move it to the `Help` folder:

```powershell
Import-Module .\bin\Docker\Docker.psd1
New-MarkdownCommandHelp -CommandInfo (Get-Command New-Container) -OutputFolder .\bin\help
```

## Contributing

Pull requests are welcome.

## License

[MIT](LICENSE)

#Requires -Version 7.6
#Requires -Modules @{ ModuleName = 'Pester'; ModuleVersion = '5.0' }

<#
.DESCRIPTION
    Tests connecting to a docker daemon with TLS, in this PowerShell and in Windows PowerShell.
    Needs no docker: the daemons are small local servers that only list containers. Needs the
    module built by build.ps1.
#>

BeforeDiscovery {
    $shells = @(@{ Shell = 'PowerShell 7' })
    if ($IsWindows) { $shells += @{ Shell = 'Windows PowerShell' } }
}

BeforeAll {
    $modulePath = Join-Path $PSScriptRoot '..\..\..\bin\Docker\Docker.psd1'
    if (!(Test-Path $modulePath)) {
        throw 'The Docker module was not found. Run build.ps1 first.'
    }

    $root = Join-Path ([IO.Path]::GetTempPath()) "docker-tls-tests-$([guid]::NewGuid().ToString('N'))"

    function New-Certificate([string] $Name, $Issuer, [string] $HostName) {
        $key = [Security.Cryptography.RSA]::Create(2048)
        $request = [Security.Cryptography.X509Certificates.CertificateRequest]::new(
            "CN=$Name", $key, 'SHA256', [Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $request.CertificateExtensions.Add(
            [Security.Cryptography.X509Certificates.X509BasicConstraintsExtension]::new(!$Issuer, $false, 0, $true))
        if ($HostName) {
            $names = [Security.Cryptography.X509Certificates.SubjectAlternativeNameBuilder]::new()
            if ($HostName -as [ipaddress]) { $names.AddIpAddress($HostName) } else { $names.AddDnsName($HostName) }
            $request.CertificateExtensions.Add($names.Build())
        }

        $from = [DateTimeOffset]::Now.AddDays(-1)
        if (!$Issuer) { return $request.CreateSelfSigned($from, $from.AddDays(10)) }
        $certificate = $request.Create($Issuer, $from, $from.AddDays(9), [guid]::NewGuid().ToByteArray())
        [Security.Cryptography.X509Certificates.RSACertificateExtensions]::CopyWithPrivateKey($certificate, $key)
    }

    function Export-Folder([string] $Name, $Client, $Authority) {
        $folder = (New-Item -ItemType Directory (Join-Path $root $Name)).FullName
        Set-Content "$folder/cert.pem" $Client.ExportCertificatePem()
        Set-Content "$folder/key.pem" $Client.PrivateKey.ExportPkcs8PrivateKeyPem()
        if ($Authority) { Set-Content "$folder/ca.pem" $Authority.ExportCertificatePem() }
        $folder
    }

    # Answers every request with an empty list, over TLS to clients with a certificate of the
    # authority, or over plain HTTP without a server certificate.
    function Start-Daemon($Certificate, [ipaddress] $Address = [Net.IPAddress]::Loopback) {
        $listener = [Net.Sockets.TcpListener]::new($Address, 0)
        $listener.Start()
        $listeners.Add($listener)
        # Windows cannot use a key that only exists in memory for a TLS server.
        $pfx = if ($Certificate) { , $Certificate.Export('Pfx') }
        $null = Start-ThreadJob -ThrottleLimit 20 -ArgumentList $listener, $pfx {
            param($listener, $pfx)
            # A script block cannot validate the client's certificate, because it would run on a
            # thread without a runspace.
            Add-Type @'
                public static class ClientCheck {
                    public static readonly System.Net.Security.RemoteCertificateValidationCallback IsIssuedByAuthority =
                        (sender, certificate, chain, errors) => certificate != null && certificate.Issuer == "CN=authority";
                }
'@
            while ($true) {
                try { $client = $listener.AcceptTcpClient() } catch { return }
                try {
                    $stream = $client.GetStream()
                    $stream.ReadTimeout = 1000
                    if ($pfx) {
                        $certificate = [Security.Cryptography.X509Certificates.X509CertificateLoader]::LoadPkcs12($pfx, $null)
                        $stream = [Net.Security.SslStream]::new($stream, $false, [ClientCheck]::IsIssuedByAuthority)
                        $stream.AuthenticateAsServer($certificate, $true, 'Tls12', $false)
                    }

                    $buffer = [byte[]]::new(8192)
                    $text = ''
                    while ($text -notmatch "`r`n`r`n") {
                        $count = $stream.Read($buffer, 0, $buffer.Length)
                        if (!$count) { break }
                        $text += [Text.Encoding]::ASCII.GetString($buffer, 0, $count)
                    }

                    $reply = [Text.Encoding]::ASCII.GetBytes("HTTP/1.1 200 OK`r`nContent-Type: application/json`r`nContent-Length: 2`r`nConnection: close`r`n`r`n[]")
                    $stream.Write($reply, 0, $reply.Length)
                    $stream.Flush()
                }
                catch { }
                finally { $client.Dispose() }
            }
        }
        $listener.LocalEndpoint.Port
    }

    $listeners = [Collections.Generic.List[Net.Sockets.TcpListener]]::new()
    $null = New-Item -ItemType Directory $root
    $authority = New-Certificate authority
    $otherAuthority = New-Certificate other-authority
    $client = New-Certificate client $authority
    $good = Export-Folder good $client $authority
    $wrongAuthority = Export-Folder wrong-authority $client $otherAuthority
    $noAuthority = Export-Folder no-authority $client
    $noKey = Export-Folder no-key $client $authority
    Remove-Item "$noKey/key.pem"

    $tls = Start-Daemon (New-Certificate daemon $authority 127.0.0.1)
    $otherName = Start-Daemon (New-Certificate elsewhere $authority elsewhere.example)
    $plain = Start-Daemon
    $localhost = Start-Daemon (New-Certificate localhost $authority localhost)
    $plainIPv6 = Start-Daemon -Address ([Net.IPAddress]::IPv6Loopback)

    $contexts = @{ remote = "tcp://127.0.0.1:$tls"; https = "https://127.0.0.1:$plain" }
    foreach ($name in $contexts.Keys) {
        $contextId = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($name))).ToLowerInvariant()
        $contextFolder = New-Item -ItemType Directory "$root/config/contexts/meta/$contextId"
        @{ Name = $name; Metadata = @{}; Endpoints = @{ docker = @{ Host = $contexts[$name]; SkipTLSVerify = $false } } } |
            ConvertTo-Json -Depth 5 | Set-Content "$contextFolder/meta.json"
    }

    $cases = [ordered]@{
        Folder           = @{ Parameters = @{ HostAddress = "tcp://127.0.0.1:$tls"; CertificateLocation = $good } }
        RelativeFolder   = @{ Parameters = @{ HostAddress = "tcp://127.0.0.1:$tls"; CertificateLocation = 'good' } }
        Context          = @{ Parameters = @{ Context = 'remote'; CertificateLocation = $good } }
        Environment      = @{ Environment = @{ DOCKER_HOST = "tcp://127.0.0.1:$tls"; DOCKER_TLS_VERIFY = '1'; DOCKER_CERT_PATH = $good } }
        PlainAddress     = @{ Parameters = @{ HostAddress = "tcp://127.0.0.1:$plain" } }
        PathWithoutTls   = @{ Parameters = @{ HostAddress = "tcp://127.0.0.1:$plain" }; Environment = @{ DOCKER_CERT_PATH = $good } }
        WrongAuthority   = @{ Parameters = @{ HostAddress = "tcp://127.0.0.1:$tls"; CertificateLocation = $wrongAuthority } }
        UnknownAuthority = @{ Parameters = @{ HostAddress = "tcp://127.0.0.1:$tls"; CertificateLocation = $noAuthority } }
        OtherName        = @{ Parameters = @{ HostAddress = "tcp://127.0.0.1:$otherName"; CertificateLocation = $good } }
        PlainDaemon      = @{ Parameters = @{ HostAddress = "tcp://127.0.0.1:$plain"; CertificateLocation = $good } }
        HttpsPlainDaemon = @{ Parameters = @{ HostAddress = "https://127.0.0.1:$plain" } }
        HttpsContext     = @{ Parameters = @{ Context = 'https' } }
        Localhost        = @{ Parameters = @{ HostAddress = "tcp://localhost:$plain" } }
        LocalhostIPv6    = @{ Parameters = @{ HostAddress = "tcp://localhost:$plainIPv6" } }
        LocalhostTls     = @{ Parameters = @{ HostAddress = "tcp://localhost:$localhost"; CertificateLocation = $good } }
        LocalhostName    = @{ Parameters = @{ HostAddress = "tcp://localhost:$otherName"; CertificateLocation = $good } }
        MissingFolder    = @{ Parameters = @{ HostAddress = "tcp://127.0.0.1:$tls"; CertificateLocation = "$root/none" } }
        MissingKey       = @{ Parameters = @{ HostAddress = "tcp://127.0.0.1:$tls"; CertificateLocation = $noKey } }
    }
    ConvertTo-Json $cases -Depth 5 | Set-Content "$root/cases.json"

    # Runs all cases in one process, since Windows PowerShell needs a process of its own.
    Set-Content "$root/run.ps1" {
        param($Module, $Root)
        Import-Module $Module
        Set-Location $Root
        $env:DOCKER_CONFIG = "$Root/config"
        $results = @{}
        foreach ($case in (Get-Content "$Root/cases.json" -Raw | ConvertFrom-Json).PSObject.Properties) {
            foreach ($name in 'DOCKER_HOST', 'DOCKER_CONTEXT', 'DOCKER_TLS_VERIFY', 'DOCKER_CERT_PATH') {
                [Environment]::SetEnvironmentVariable($name, $case.Value.Environment.$name)
            }

            $parameters = @{}
            if ($case.Value.Parameters) {
                $case.Value.Parameters.PSObject.Properties | ForEach-Object { $parameters[$_.Name] = $_.Value }
            }

            $time = [Diagnostics.Stopwatch]::StartNew()
            $results[$case.Name] = try {
                $null = Get-Container @parameters -ErrorAction Stop
                'connected'
            }
            catch { $_.Exception.GetBaseException().Message }
            $results["$($case.Name)Time"] = $time.ElapsedMilliseconds
        }

        ConvertTo-Json $results -Compress
    }.ToString()

    $results = @{
        'PowerShell 7' = & (Get-Process -Id $PID).Path -NoProfile -File "$root/run.ps1" $modulePath $root | ConvertFrom-Json
    }
    if ($IsWindows) {
        $results['Windows PowerShell'] = powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$root/run.ps1" $modulePath $root | ConvertFrom-Json
    }
}

AfterAll {
    foreach ($listener in $listeners) { $listener.Stop() }
    if ($root) { Remove-Item $root -Recurse -Force }
}

Describe 'Connecting from <Shell>' -ForEach $shells {
    BeforeAll { $result = $results[$Shell] }

    It 'works with a certificate folder' { $result.Folder | Should -Be 'connected' }
    It 'works with a relative certificate folder' { $result.RelativeFolder | Should -Be 'connected' }
    It 'works with a docker context and a certificate folder' { $result.Context | Should -Be 'connected' }
    It 'works with DOCKER_TLS_VERIFY and DOCKER_CERT_PATH' { $result.Environment | Should -Be 'connected' }
    It 'works without TLS' { $result.PlainAddress | Should -Be 'connected' }
    It 'does not use TLS for DOCKER_CERT_PATH alone' { $result.PathWithoutTls | Should -Be 'connected' }

    It 'refuses a daemon whose certificate is from another authority' { $result.WrongAuthority | Should -BeLike '*certificate*' }
    It 'refuses a daemon whose authority is not known' { $result.UnknownAuthority | Should -BeLike '*certificate*' }
    It 'refuses a daemon whose certificate is for another name' { $result.OtherName | Should -BeLike '*certificate*' }
    It 'never falls back to plain HTTP with a certificate folder' { $result.PlainDaemon | Should -Not -Be 'connected' }
    It 'never uses plain HTTP for an https address' { $result.HttpsPlainDaemon | Should -Not -Be 'connected' }

    It 'never uses plain HTTP for an https address of a context' { $result.HttpsContext | Should -Not -Be 'connected' }

    It 'works with localhost, without waiting for IPv6' {
        $result.Localhost | Should -Be 'connected'
        $result.LocalhostTime | Should -BeLessThan 1500
    }
    It 'works with localhost for a daemon that only uses IPv6' { $result.LocalhostIPv6 | Should -Be 'connected' }
    It 'works with localhost and TLS' { $result.LocalhostTls | Should -Be 'connected' }
    It 'checks the certificate for the name localhost' { $result.LocalhostName | Should -BeLike '*certificate*' }

    It 'reports a missing folder' { $result.MissingFolder | Should -BeLike '*does not exist*' }
    It 'reports a missing file' { $result.MissingKey | Should -BeLike '*does not contain key.pem*' }
}

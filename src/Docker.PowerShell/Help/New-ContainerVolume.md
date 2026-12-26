---
document type: cmdlet
external help file: Docker.PowerShell.dll-Help.xml
HelpUri: https://github.com/aberus/Containers-PowerShell/blob/master/src/Docker.PowerShell/Help/New-ContainerVolume.md
Locale: en-US
Module Name: Docker
ms.date: 12/26/2026
PlatyPS schema version: 2024-05-01
title: New-ContainerVolume
---

# New-ContainerVolume

## SYNOPSIS

Creates a new volume.

## SYNTAX

### Default (Default)

```
New-ContainerVolume [[-Name] <string>] [[-Driver] <string>]
 [-Options <IDictionary`2[string,string]>] [-Labels <IDictionary`2[string,string]>]
 [-HostAddress <string>] [-Context <string>] [-CertificateLocation <string>] [-WhatIf] [-Confirm]
 [<CommonParameters>]
```

## ALIASES

This cmdlet has no aliases.

## DESCRIPTION

Creates a new volume and writes the created volume to the pipeline.

## EXAMPLES

### Example 1

Creates a new volume called "db-data" using the daemon's default driver.

```powershell
PS C:\> New-ContainerVolume -Name db-data
```

### Example 2

Creates an anonymous volume, letting the daemon generate its name.

```powershell
PS C:\> New-ContainerVolume
```

### Example 3

Creates a tmpfs-backed volume called "scratch" using the "local" driver.

```powershell
PS C:\> $opt = New-Object 'System.Collections.Generic.Dictionary[String,String]'
PS C:\> $opt.add("type","tmpfs")
PS C:\> $opt.add("device","tmpfs")
PS C:\> New-ContainerVolume -Name scratch -Driver local -Options $opt
```

## PARAMETERS

### -CertificateLocation

The folder that holds the certificates for connecting to the docker daemon with TLS, as in DOCKER_CERT_PATH: the client certificate (cert.pem), its key (key.pem) and, if the operating system does not trust the certificate of the daemon, the authority that issued it (ca.pem). The certificate of the daemon has to match the address it is reached at.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Confirm

Prompts you for confirmation before running the cmdlet.

```yaml
Type: System.Management.Automation.SwitchParameter
DefaultValue: ''
SupportsWildcards: false
Aliases:
- cf
ParameterSets:
- Name: (All)
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Context

The name of a docker context to connect through, instead of giving -HostAddress. The context supplies the address of the docker daemon. If the daemon requires TLS, use -CertificateLocation too, because certificates stored in the context are not used.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Driver

The name of the volume driver plugin to use.  If not specified, uses the default configured on the daemon.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: 1
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -HostAddress

The address of the docker daemon to connect to.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Labels

A dictionary containing labels to set on the volume.

```yaml
Type: System.Collections.Generic.IDictionary`2[System.String,System.String]
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Name

The volume name to use.  If not specified, the daemon generates one.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: 0
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Options

A dictionary containing driver specific volume options.

```yaml
Type: System.Collections.Generic.IDictionary`2[System.String,System.String]
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -WhatIf

Shows what would happen if the cmdlet runs. The cmdlet is not run.

```yaml
Type: System.Management.Automation.SwitchParameter
DefaultValue: ''
SupportsWildcards: false
Aliases:
- wi
ParameterSets:
- Name: (All)
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### CommonParameters

This cmdlet supports the common parameters: -Debug, -ErrorAction, -ErrorVariable,
-InformationAction, -InformationVariable, -OutBuffer, -OutVariable, -PipelineVariable,
-ProgressAction, -Verbose, -WarningAction, and -WarningVariable. For more information, see
[about_CommonParameters](https://go.microsoft.com/fwlink/?LinkID=113216).

## INPUTS

### None

## OUTPUTS

### Docker.DotNet.Models.VolumeResponse

## NOTES

## RELATED LINKS


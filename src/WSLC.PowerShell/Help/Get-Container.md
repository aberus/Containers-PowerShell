---
document type: cmdlet
external help file: WSLC.PowerShell.dll-Help.xml
HelpUri: https://github.com/aberus/Containers-PowerShell/blob/master/src/WSLC.PowerShell/Help/Get-Container.md
Locale: en-US
Module Name: WSLC
ms.date: 12/25/2026
PlatyPS schema version: 2024-05-01
title: Get-Container
---

# Get-Container

## SYNOPSIS

Returns a list of containers.

## SYNTAX

### Default (Default)

```
Get-Container [[-ContainerIdOrName] <string[]>] [-Session <Session>] [-SessionName <string>]
 [<CommonParameters>]
```

## ALIASES

This cmdlet has no aliases.

## DESCRIPTION

Returns the containers of the sessions registered in this process and of the default session, including ones created by an earlier PowerShell process or by another client such as the wslc CLI. The WSLC SDK cannot enumerate a session’s containers, so they are listed from the WSLC service’s internal API, which this module supports for WSL 3.0.x and 3.1.x only; with another WSL version nothing is listed, though a container can still be named explicitly. The default session is started for this when it has been used before. A named session has to be created or started in this process with New-ContainerSession or Start-ContainerSession, and a session held by another process is reported with a warning, since the SDK cannot open its containers.

## EXAMPLES

### Example 1

Lists every container this module knows about

```powershell
PS C:\> Get-WslcContainer
```

### Example 2

Gets one container by name

```powershell
PS C:\> Get-WslcContainer web
```

## PARAMETERS

### -ContainerIdOrName

The names or ids of the containers to get. An id prefix is accepted as long as it matches only one container. When omitted, every known container is returned.

```yaml
Type: System.String[]
DefaultValue: ''
SupportsWildcards: false
Aliases:
- Name
- Id
ParameterSets:
- Name: Default
  Position: 0
  IsRequired: false
  ValueFromPipeline: true
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Session

The WSLC session to operate on. When neither -Session nor -SessionName is given, the module’s default session is created or reused.

```yaml
Type: Microsoft.WSL.Containers.Session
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

### -SessionName

The name of the WSLC session to operate on, as registered by New-ContainerSession.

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

### CommonParameters

This cmdlet supports the common parameters: -Debug, -ErrorAction, -ErrorVariable,
-InformationAction, -InformationVariable, -OutBuffer, -OutVariable, -PipelineVariable,
-ProgressAction, -Verbose, -WarningAction, and -WarningVariable. For more information, see
[about_CommonParameters](https://go.microsoft.com/fwlink/?LinkID=113216).

## INPUTS

### System.String[]

The names or ids to operate on.

## OUTPUTS

### Microsoft.WSL.Containers.Container

## NOTES

## RELATED LINKS


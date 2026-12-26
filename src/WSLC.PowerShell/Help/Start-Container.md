---
document type: cmdlet
external help file: WSLC.PowerShell.dll-Help.xml
HelpUri: https://github.com/aberus/Containers-PowerShell/blob/master/src/WSLC.PowerShell/Help/Start-Container.md
Locale: en-US
Module Name: WSLC
ms.date: 12/26/2026
PlatyPS schema version: 2024-05-01
title: Start-Container
---

# Start-Container

## SYNOPSIS

Starts a container.

## SYNTAX

### Default (Default)

```
Start-Container [-ContainerIdOrName] <string[]> [-Attach] [-Input] [-PassThru] [-AsJob]
 [-JobName <string>] [-Session <Session>] [-SessionName <string>] [-WhatIf] [-Confirm]
 [<CommonParameters>]
```

### ContainerObject

```
Start-Container [-Container] <Container[]> [-Attach] [-Input] [-PassThru] [-AsJob]
 [-JobName <string>] [-Session <Session>] [-SessionName <string>] [-WhatIf] [-Confirm]
 [<CommonParameters>]
```

## ALIASES

This cmdlet has no aliases.

## DESCRIPTION

Starts one or more containers that have already been created. With -Attach the container’s output is written to the console and the cmdlet waits for its init process to exit. With -AsJob the container runs as a PowerShell job.

## EXAMPLES

### Example 1

Starts a container in the background

```powershell
PS C:\> Start-WslcContainer web
```

### Example 2

Starts a container and streams its output until it exits

```powershell
PS C:\> Start-WslcContainer build -Attach
```

### Example 3

Starts a container as a job and shows its output so far

```powershell
PS C:\> $job = Start-WslcContainer build -AsJob
PS C:\> Receive-Job $job -Keep
```

## PARAMETERS

### -AsJob

Runs the container as a PowerShell job and outputs the job instead of the container. Receive-Job returns what the container writes to standard output, a line at a time, and reports standard error as errors. The job ends when the container exits, and fails if the exit code is not zero. Stop-Job stops the container. Cannot be combined with -Attach, -Input or -PassThru.

```yaml
Type: System.Management.Automation.SwitchParameter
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

### -Attach

Writes the container’s output to the console and waits until its init process exits. A non-zero exit code is reported as an error.

```yaml
Type: System.Management.Automation.SwitchParameter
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

### -Container

The container objects to operate on, as output by Get-Container.

```yaml
Type: Microsoft.WSL.Containers.Container[]
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: ContainerObject
  Position: 0
  IsRequired: true
  ValueFromPipeline: true
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -ContainerIdOrName

The names or ids of the containers to operate on. An id prefix is accepted as long as it matches only one container.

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
  IsRequired: true
  ValueFromPipeline: true
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Input

With -Attach, copies PowerShell's standard input to the container's init process until end of file or until the process exits, like `wslc container start --attach --interactive`. This is the standard input of the PowerShell process (the console, or whatever was redirected into pwsh), not pipeline input. The container must have been created with -Input.

```yaml
Type: System.Management.Automation.SwitchParameter
DefaultValue: ''
SupportsWildcards: false
Aliases:
- Interactive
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

### -JobName

A name for the job, instead of the name of the container. Implies -AsJob.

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

### -PassThru

If specified, the container object is written to the pipeline once it has started.

```yaml
Type: System.Management.Automation.SwitchParameter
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

### System.String[]

The names or ids to operate on.

### Microsoft.WSL.Containers.Container[]

The containers to operate on.

## OUTPUTS

### Microsoft.WSL.Containers.Container

### WSLC.PowerShell.Support.ContainerJob

## NOTES

## RELATED LINKS


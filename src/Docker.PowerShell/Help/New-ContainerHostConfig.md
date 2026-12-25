---
document type: cmdlet
external help file: Docker.PowerShell.dll-Help.xml
HelpUri: https://github.com/aberus/Containers-PowerShell/blob/master/src/Docker.PowerShell/Help/New-ContainerHostConfig.md
Locale: en-US
Module Name: Docker
ms.date: 12/25/2026
PlatyPS schema version: 2024-05-01
title: New-ContainerHostConfig
---

# New-ContainerHostConfig

## SYNOPSIS

Creates a host configuration to use when creating a container.

## SYNTAX

### Default (Default)

```
New-ContainerHostConfig [[-Binds] <string[]>] [-NetworkMode <string>] [-PublishAllPorts]
 [-Privileged] [-CapAdd <string[]>] [-CapDrop <string[]>] [-ExtraHosts <string[]>]
 [-VolumesFrom <string[]>] [-RestartPolicyName <string>] [-RestartPolicyMaximumRetryCount <int>]
 [-Cpus <double>] [-Memory <string>] [-MemorySwap <string>] [-AutoRemove] [-Devices <string[]>]
 [-HostAddress <string>] [-Context <string>] [-CertificateLocation <string>] [<CommonParameters>]
```

## ALIASES

This cmdlet has no aliases.

## DESCRIPTION

Creates an object that holds the host settings of a container, such as its mounts, resource limits, capabilities and restart policy. Pass it to the -HostConfiguration parameter of New-Container or Invoke-ContainerImage. Nothing is sent to the docker daemon until then.

## EXAMPLES

### Example 1

Creates a container that is limited to 512 MB of memory and one and a half CPUs, and that restarts unless it is stopped.

```powershell
PS C:\> $hostConfig = New-ContainerHostConfig -Memory 512m -Cpus 1.5 -RestartPolicyName unless-stopped
PS C:\> New-Container nginx -Name web -HostConfiguration $hostConfig
```

### Example 2

Runs a container that has the NET_ADMIN capability but not MKNOD, and that can read the C:\src folder of the host.

```powershell
PS C:\> $hostConfig = New-ContainerHostConfig "C:\src:/src:ro" -CapAdd NET_ADMIN -CapDrop MKNOD
PS C:\> Invoke-ContainerImage alpine -HostConfiguration $hostConfig -Command ls,/src
```

## PARAMETERS

### -AutoRemove

Removes the container as soon as it exits.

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

### -Binds

The volumes and host folders to mount, each in the form source:destination[:options]. For example, "data:/var/lib/data" or "C:\src:/src:ro".

```yaml
Type: System.String[]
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

### -CapAdd

Linux capabilities to add to the container, such as NET_ADMIN.

```yaml
Type: System.String[]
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

### -CapDrop

Linux capabilities to drop from the container, such as MKNOD. Use ALL to drop every capability.

```yaml
Type: System.String[]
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

### -CertificateLocation

Not used, because this cmdlet does not contact the docker daemon. Give it to the cmdlet that creates the container instead.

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

### -Context

Not used, because this cmdlet does not contact the docker daemon. Give it to the cmdlet that creates the container instead.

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

### -Cpus

The number of CPUs the container may use, such as 1.5. If not specified, there is no limit.

```yaml
Type: System.Double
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

### -Devices

Host devices to expose to the container, each in the form host[:container[:permissions]]. The path in the container defaults to the path on the host, and the permissions default to "rwm" (read, write and create device nodes).

```yaml
Type: System.String[]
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

### -ExtraHosts

Extra entries for the hosts file of the container, each in the form hostname:ip.

```yaml
Type: System.String[]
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

### -HostAddress

Not used, because this cmdlet does not contact the docker daemon. Give it to the cmdlet that creates the container instead.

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

### -Memory

The memory limit, as a number of bytes or with a unit, such as "512m" or "2g". If not specified, there is no limit.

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

### -MemorySwap

The combined limit for memory and swap, in the same form as -Memory. Use -1 for unlimited swap.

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

### -NetworkMode

The network to attach the container to: "bridge", "host", "none", "container:<name or id>", or the name of a network.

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

### -Privileged

Gives the container extended privileges on the host.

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

### -PublishAllPorts

Publishes every exposed port to a port that the host picks.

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

### -RestartPolicyMaximumRetryCount

The number of times to restart the container before giving up. Can only be used when -RestartPolicyName is on-failure.

```yaml
Type: System.Int32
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

### -RestartPolicyName

When to restart the container after it exits: no, always, unless-stopped or on-failure.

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

### -VolumesFrom

Containers whose volumes this container should also mount.

```yaml
Type: System.String[]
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

### None

## OUTPUTS

### Docker.DotNet.Models.HostConfig

## NOTES

## RELATED LINKS


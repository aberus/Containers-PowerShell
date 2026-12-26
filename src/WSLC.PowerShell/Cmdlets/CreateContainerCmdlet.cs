using System;
using System.Linq;
using System.Management.Automation;
using System.Threading.Tasks;
using Microsoft.WSL.Containers;
using System.Collections.Generic;
using Windows.Networking;
using WSLC.PowerShell.Support;

namespace WSLC.PowerShell.Cmdlets;

public abstract class CreateContainerCmdlet : ImageOperationCmdlet
{
    #region Parameters

    /// <summary>
    /// The name to use for the new container.
    /// </summary>
    [Parameter(ParameterSetName = CommonParameterSetNames.Default)]
    [Parameter(ParameterSetName = CommonParameterSetNames.ImageObject)]
    [ValidateNotNullOrEmpty]
    public string? Name { get; set; }

    /// <summary>
    /// Ports to publish to the Windows host, in "windowsPort:containerPort[/tcp|/udp]"
    /// or "port" form.
    /// </summary>
    [Parameter(ParameterSetName = CommonParameterSetNames.Default)]
    [Parameter(ParameterSetName = CommonParameterSetNames.ImageObject)]
    [ValidateNotNullOrEmpty]
    public string[]? Publish { get; set; }

    /// <summary>
    /// The command to use by default when starting the new container.
    /// </summary>
    [Parameter(ParameterSetName = CommonParameterSetNames.Default,
        ValueFromRemainingArguments = true,
        Position = 1)]
    [Parameter(ParameterSetName = CommonParameterSetNames.ImageObject,
        ValueFromRemainingArguments = true,
        Position = 1)]
    [ValidateNotNullOrEmpty]
    public string[]? Command { get; set; }

    /// <summary>
    /// Environment variables for the container's init process, in "NAME=VALUE" form.
    /// </summary>
    [Parameter(ParameterSetName = CommonParameterSetNames.Default)]
    [Parameter(ParameterSetName = CommonParameterSetNames.ImageObject)]
    [ValidateNotNullOrEmpty]
    public string[]? Environment { get; set; }

    /// <summary>
    /// Windows paths to mount into the container, in "windowsPath:containerPath[:ro]" form.
    /// </summary>
    [Parameter(ParameterSetName = CommonParameterSetNames.Default)]
    [Parameter(ParameterSetName = CommonParameterSetNames.ImageObject)]
    [ValidateNotNullOrEmpty]
    public string[]? Volume { get; set; }

    /// <summary>
    /// The networking mode for the container. Defaults to Bridged, matching the wslc
    /// CLI and docker; the SDK's own default of None would reject published ports and
    /// leave the container without network access.
    /// </summary>
    [Parameter(ParameterSetName = CommonParameterSetNames.Default)]
    [Parameter(ParameterSetName = CommonParameterSetNames.ImageObject)]
    public ContainerNetworkingMode NetworkingMode { get; set; } = ContainerNetworkingMode.Bridged;

    /// <summary>
    /// The networks to connect the container to, by name, id, id prefix or network object. The
    /// first is the primary network. Replaces -NetworkingMode.
    /// </summary>
    [Parameter(ParameterSetName = CommonParameterSetNames.Default)]
    [Parameter(ParameterSetName = CommonParameterSetNames.ImageObject)]
    [ValidateNotNullOrEmpty]
    [NetworkNameTransformation]
    [ArgumentCompleter(typeof(NetworkArgumentCompleter))]
    public string[]? Network { get; set; }

    /// <summary>
    /// Extra DNS names for the container on the first -Network, like
    /// `wslc container create --network-alias`.
    /// </summary>
    [Parameter(ParameterSetName = CommonParameterSetNames.Default)]
    [Parameter(ParameterSetName = CommonParameterSetNames.ImageObject)]
    [ValidateNotNullOrEmpty]
    public string[]? NetworkAlias { get; set; }

    /// <summary>
    /// The container's static IPv4 address on the first -Network, like
    /// `wslc container create --ip`.
    /// </summary>
    [Parameter(ParameterSetName = CommonParameterSetNames.Default)]
    [Parameter(ParameterSetName = CommonParameterSetNames.ImageObject)]
    [ValidateNotNullOrEmpty]
    public string? IPv4Address { get; set; }

    /// <summary>
    /// The container's static IPv6 address on the first -Network.
    /// </summary>
    [Parameter(ParameterSetName = CommonParameterSetNames.Default)]
    [Parameter(ParameterSetName = CommonParameterSetNames.ImageObject)]
    [ValidateNotNullOrEmpty]
    public string? IPv6Address { get; set; }

    /// <summary>
    /// The container's hostname, like `wslc container create --hostname`.
    /// </summary>
    [Parameter(ParameterSetName = CommonParameterSetNames.Default)]
    [Parameter(ParameterSetName = CommonParameterSetNames.ImageObject)]
    [ValidateNotNullOrEmpty]
    public string? Hostname { get; set; }

    /// <summary>
    /// The container's NIS domain name, like `wslc container create --domainname`.
    /// </summary>
    [Parameter(ParameterSetName = CommonParameterSetNames.Default)]
    [Parameter(ParameterSetName = CommonParameterSetNames.ImageObject)]
    [ValidateNotNullOrEmpty]
    public string? Domainname { get; set; }

    /// <summary>
    /// Give the container GPU access, like `wslc container create --gpus`.
    /// </summary>
    [Parameter(ParameterSetName = CommonParameterSetNames.Default)]
    [Parameter(ParameterSetName = CommonParameterSetNames.ImageObject)]
    public SwitchParameter EnableGpu { get; set; }

    /// <summary>
    /// The working directory of the container's init process, like
    /// `wslc container create --workdir`.
    /// </summary>
    [Parameter(ParameterSetName = CommonParameterSetNames.Default)]
    [Parameter(ParameterSetName = CommonParameterSetNames.ImageObject)]
    [ValidateNotNullOrEmpty]
    public string? WorkingDirectory { get; set; }

    /// <summary>
    /// Linux capabilities to add, like `wslc container create --cap-add`.
    /// </summary>
    [Parameter(ParameterSetName = CommonParameterSetNames.Default)]
    [Parameter(ParameterSetName = CommonParameterSetNames.ImageObject)]
    [ValidateNotNullOrEmpty]
    public string[]? CapAdd { get; set; }

    /// <summary>
    /// Linux capabilities to drop, like `wslc container create --cap-drop`.
    /// </summary>
    [Parameter(ParameterSetName = CommonParameterSetNames.Default)]
    [Parameter(ParameterSetName = CommonParameterSetNames.ImageObject)]
    [ValidateNotNullOrEmpty]
    public string[]? CapDrop { get; set; }

    /// <summary>
    /// Keep the standard input of the container's init process open, like
    /// `wslc container create --interactive`. Without it the process reads end of file
    /// straight away.
    /// </summary>
    [Parameter(ParameterSetName = CommonParameterSetNames.Default)]
    [Parameter(ParameterSetName = CommonParameterSetNames.ImageObject)]
    [Alias("Interactive")]
    public SwitchParameter Input { get; set; }

    #endregion

    /// <summary>
    /// Builds the WSLC container settings from the common creation parameters.
    /// </summary>
    protected ContainerSettings BuildContainerSettings(string imageName)
    {
        var settings = new ContainerSettings(imageName);
        SetNetworking(settings);

        if (CapAdd is { Length: > 0 })
        {
            settings.CapabilityAdditions = CapAdd;
        }

        if (CapDrop is { Length: > 0 })
        {
            settings.CapabilityDrops = CapDrop;
        }

        if (!string.IsNullOrEmpty(Name))
        {
            settings.Name = Name;
        }

        if (!string.IsNullOrEmpty(Hostname))
        {
            settings.HostName = Hostname;
        }

        if (!string.IsNullOrEmpty(Domainname))
        {
            settings.DomainName = Domainname;
        }

        if (EnableGpu)
        {
            settings.EnableGpu = true;
        }

        var initProcess = new ProcessSettings
        {
            OutputMode = ProcessOutputMode.Event,
            EnableStandardInput = Input
        };

        if (Command is { Length: > 0 })
        {
            initProcess.CommandLine = Command;
        }

        if (!string.IsNullOrEmpty(WorkingDirectory))
        {
            initProcess.WorkingDirectory = WorkingDirectory;
        }

        if (Environment is { Length: > 0 })
        {
            var variables = new Dictionary<string, string>();
            foreach (var entry in Environment)
            {
                var separator = entry.IndexOf('=');
                if (separator <= 0)
                {
                    throw new ArgumentException($"Invalid environment variable '{entry}'. Expected NAME=VALUE.");
                }

                variables[entry[..separator]] = entry[(separator + 1)..];
            }

            initProcess.EnvironmentVariables = variables;
        }

        settings.InitProcess = initProcess;

        if (Publish is { Length: > 0 })
        {
            settings.PortMappings = Publish.Select(ParsePortMapping).ToList();
        }

        if (Volume is { Length: > 0 })
        {
            var volumes = new List<ContainerVolume>();
            var namedVolumes = new List<ContainerNamedVolume>();
            foreach (var volume in Volume)
            {
                ParseVolume(volume, volumes, namedVolumes);
            }

            if (volumes.Count > 0)
            {
                settings.Volumes = volumes;
            }

            if (namedVolumes.Count > 0)
            {
                settings.NamedVolumes = namedVolumes;
            }
        }

        return settings;
    }

    /// <summary>
    /// Creates a container, pulling its image first if the session does not have it.
    /// </summary>
    protected async Task<Container> CreateContainerAsync(string imageName, ContainerSettings settings)
    {
        try
        {
            return WslcSession.CreateContainer(settings);
        }
        catch (Exception e) when (e.HResult == (int)Error.ImageNotFound)
        {
            // Creating never pulls a missing image. Mirror `docker create`/`docker run`, and
            // the Docker module, by pulling it, then retrying the create once.
            WriteVerbose($"Unable to find image '{imageName}' locally; pulling from registry.");
            await PullImageAsync(imageName);
            return WslcSession.CreateContainer(settings);
        }
    }

    /// <summary>
    /// Applies either -Network or -NetworkingMode; the SDK rejects a container with both.
    /// </summary>
    private void SetNetworking(ContainerSettings settings)
    {
        if (Network is not { Length: > 0 })
        {
            if (NetworkAlias is not null || IPv4Address is not null || IPv6Address is not null)
            {
                throw new PSArgumentException("-NetworkAlias, -IPv4Address and -IPv6Address require -Network.");
            }

            settings.NetworkingMode = NetworkingMode;
            return;
        }

        if (MyInvocation.BoundParameters.ContainsKey(nameof(NetworkingMode)))
        {
            throw new PSArgumentException("-Network and -NetworkingMode cannot be combined.");
        }

        settings.Networks = Network
            .Select((name, index) => index == 0
                ? ParameterResolvers.CreateContainerNetwork(name, NetworkAlias, IPv4Address, IPv6Address)
                : new ContainerNetwork(name))
            .ToList();
    }

    private static ContainerPortMapping ParsePortMapping(string mapping)
    {
        var protocol = PortProtocol.TCP;
        var spec = mapping;

        var protocolSeparator = spec.IndexOf('/');
        if (protocolSeparator >= 0)
        {
            protocol = spec[(protocolSeparator + 1)..].ToUpperInvariant() switch
            {
                "TCP" => PortProtocol.TCP,
                "UDP" => PortProtocol.UDP,
                _ => throw new ArgumentException($"Invalid protocol in port mapping '{mapping}'.")
            };
            spec = spec[..protocolSeparator];
        }

        var parts = spec.Split(':');
        switch (parts.Length)
        {
            case 1:
                return new ContainerPortMapping(ushort.Parse(parts[0]), ushort.Parse(parts[0]), protocol);
            case 2:
                return new ContainerPortMapping(ushort.Parse(parts[0]), ushort.Parse(parts[1]), protocol);
            case 3:
                // address:windowsPort:containerPort — bind to a specific host address.
                return new ContainerPortMapping(ushort.Parse(parts[1]), ushort.Parse(parts[2]), protocol)
                {
                    WindowsAddress = new HostName(parts[0])
                };
            default:
                throw new ArgumentException(
                    $"Invalid port mapping '{mapping}'. Expected [address:]windowsPort:containerPort[/tcp|/udp].");
        }
    }

    private static void ParseVolume(string volume, List<ContainerVolume> volumes, List<ContainerNamedVolume> namedVolumes)
    {
        var readOnly = false;
        var spec = volume;

        if (spec.EndsWith(":ro", StringComparison.OrdinalIgnoreCase))
        {
            readOnly = true;
            spec = spec[..^3];
        }

        // The Windows path may itself contain a drive-letter colon (e.g. C:\data),
        // so split on the last separator.
        var separator = spec.LastIndexOf(':');
        if (separator <= 0 || separator == spec.Length - 1)
        {
            throw new ArgumentException($"Invalid volume '{volume}'. Expected windowsPath:containerPath[:ro] or name:containerPath[:ro].");
        }

        var source = spec[..separator];
        var containerPath = spec[(separator + 1)..];

        // Like docker: a source without path separators or a drive designator is a
        // named volume, anything path-like is a Windows bind mount.
        if (source.Contains('\\') || source.Contains('/') || (source.Length >= 2 && source[1] == ':') || source.StartsWith('.'))
        {
            volumes.Add(new ContainerVolume(source, containerPath, readOnly));
        }
        else
        {
            namedVolumes.Add(new ContainerNamedVolume(source, containerPath, readOnly));
        }
    }
}

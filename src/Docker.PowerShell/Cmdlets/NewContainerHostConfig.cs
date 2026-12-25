using System.Management.Automation;
using Docker.DotNet.Models;
using System.Threading.Tasks;
using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Docker.PowerShell.Cmdlets;

/// <summary>
/// Builds the host side of a container's configuration, for passing to the
/// -HostConfiguration parameter of the cmdlets that create containers. It only assembles
/// an object; nothing is sent to the daemon.
/// </summary>
[Cmdlet(VerbsCommon.New, "ContainerHostConfig",
        DefaultParameterSetName = CommonParameterSetNames.Default)]
[OutputType(typeof(HostConfig))]
public class NewContainerHostConfig : DkrCmdlet
{
    #region Parameters

    /// <summary>
    /// The volume and bind mounts, in the docker CLI's <c>source:destination[:options]</c> form.
    /// </summary>
    [Parameter(Position = 0)]
    public string[] Binds { get; set; }

    /// <summary>
    /// The network to attach the container to.
    /// </summary>
    [Parameter]
    public string NetworkMode { get; set; }

    /// <summary>
    /// Publishes every exposed port to a port the host picks.
    /// </summary>
    [Parameter]
    public SwitchParameter PublishAllPorts { get; set; }

    /// <summary>
    /// Gives the container extended privileges on the host.
    /// </summary>
    [Parameter]
    public SwitchParameter Privileged { get; set; }

    // Dns/DnsSearch are not present on this HostConfig version; omit to keep compatibility

    /// <summary>
    /// Linux capabilities to add to the container.
    /// </summary>
    [Parameter]
    public string[] CapAdd { get; set; }

    /// <summary>
    /// Linux capabilities to drop from the container.
    /// </summary>
    [Parameter]
    public string[] CapDrop { get; set; }

    /// <summary>
    /// Extra entries for the container's hosts file, as <c>hostname:ip</c>.
    /// </summary>
    [Parameter]
    public string[] ExtraHosts { get; set; }

    /// <summary>
    /// Containers whose volumes this container should mount.
    /// </summary>
    [Parameter]
    public string[] VolumesFrom { get; set; }

    /// <summary>
    /// When to restart the container: no, always, unless-stopped, or on-failure.
    /// </summary>
    [Parameter]
    [ValidateSet("no", "always", "unless-stopped", "on-failure")]
    public string RestartPolicyName { get; set; }

    /// <summary>
    /// How many times to retry under the on-failure restart policy.
    /// </summary>
    [Parameter]
    public int RestartPolicyMaximumRetryCount { get; set; }

    /// <summary>
    /// How many CPUs the container may use, such as 1.5.
    /// </summary>
    [Parameter]
    public double Cpus { get; set; }

    /// <summary>
    /// The memory limit, with an optional unit suffix such as "512m" or "2g".
    /// </summary>
    [Parameter]
    public string Memory { get; set; }

    /// <summary>
    /// The combined memory and swap limit, in the same form as -Memory, or -1 for unlimited swap.
    /// </summary>
    [Parameter]
    public string MemorySwap { get; set; }

    /// <summary>
    /// Removes the container as soon as it exits.
    /// </summary>
    [Parameter]
    public SwitchParameter AutoRemove { get; set; }

    /// <summary>
    /// Host devices to expose, as <c>host[:container[:permissions]]</c>. The permissions
    /// default to <c>rwm</c>, as in the docker CLI.
    /// </summary>
    [Parameter]
    public string[] Devices { get; set; }

    #endregion

    #region Overrides

    /// <summary>
    /// Rejects values that cannot be used. These errors end the statement, so that a container
    /// is not created without the limit or policy that was asked for.
    /// </summary>
    protected override void BeginProcessing()
    {
        if (RestartPolicyMaximumRetryCount != 0 &&
            !string.Equals(RestartPolicyName, "on-failure", StringComparison.OrdinalIgnoreCase))
        {
            throw new PSArgumentException("-RestartPolicyMaximumRetryCount can only be used with -RestartPolicyName on-failure.");
        }

        if (Cpus < 0)
        {
            throw new PSArgumentException("-Cpus cannot be negative.");
        }

        nanoCpus = Convert.ToInt64(Cpus * 1e9);
        memoryBytes = string.IsNullOrEmpty(Memory) ? 0 : ParseByteSize(Memory, nameof(Memory));
        memorySwapBytes = string.IsNullOrEmpty(MemorySwap) ? 0
            : MemorySwap.Trim() == "-1" ? -1
            : ParseByteSize(MemorySwap, nameof(MemorySwap));
    }

    /// <summary>
    /// Assembles the host configuration and writes it.
    /// </summary>
    protected override Task ProcessRecordAsync()
    {
        RestartPolicy restartPolicy = null;
        if (!string.IsNullOrEmpty(RestartPolicyName))
        {
            var kind = RestartPolicyName.ToLowerInvariant() switch
            {
                "always" => RestartPolicyKind.Always,
                "unless-stopped" => RestartPolicyKind.UnlessStopped,
                "on-failure" => RestartPolicyKind.OnFailure,
                _ => RestartPolicyKind.No
            };
            restartPolicy = new RestartPolicy { Name = kind, MaximumRetryCount = RestartPolicyMaximumRetryCount };
        }

        var hostConfig = new HostConfig()
        {
            Binds = Binds,
            NetworkMode = NetworkMode,
            PublishAllPorts = PublishAllPorts,
            Privileged = Privileged,
            CapAdd = CapAdd,
            CapDrop = CapDrop,
            ExtraHosts = ExtraHosts,
            VolumesFrom = VolumesFrom,
            RestartPolicy = restartPolicy,
            AutoRemove = AutoRemove,
            NanoCPUs = nanoCpus,
            Memory = memoryBytes,
            MemorySwap = memorySwapBytes
        };

        if (Devices?.Length > 0)
        {
            hostConfig.Devices = new System.Collections.Generic.List<DeviceMapping>();
            foreach (var device in Devices)
            {
                // Either "/dev/snd" or "/dev/snd:/dev/snd:rwm".
                var parts = device.Split(':');
                hostConfig.Devices.Add(new DeviceMapping
                {
                    PathOnHost = parts[0],
                    PathInContainer = parts.Length > 1 ? parts[1] : parts[0],
                    CgroupPermissions = parts.Length > 2 ? parts[2] : "rwm"
                });
            }
        }

        WriteObject(hostConfig);

        return Task.CompletedTask;
    }

    /// <summary>
    /// Parses a size such as "1048576", "512m" or "1.5GB" into bytes.
    /// </summary>
    private static long ParseByteSize(string input, string parameterName)
    {
        var match = Regex.Match(input.Trim(), @"^([0-9]+(?:\.[0-9]+)?)\s*([kmgt]?)b?$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (!match.Success)
        {
            throw new PSArgumentException(
                $"\"{input}\" is not a valid size for -{parameterName}. Use a number with an optional unit, such as 512m or 2g.");
        }

        long multiplier = match.Groups[2].Value.ToLowerInvariant() switch
        {
            "k" => 1L << 10,
            "m" => 1L << 20,
            "g" => 1L << 30,
            "t" => 1L << 40,
            _ => 1
        };
        return Convert.ToInt64(double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) * multiplier);
    }

    #endregion

    #region Private members

    private long nanoCpus;

    private long memoryBytes;

    private long memorySwapBytes;

    #endregion
}

using System;
using System.Management.Automation;
using System.Threading.Tasks;
using Microsoft.WSL.Containers;
using Windows.Networking;

namespace WSLC.PowerShell.Cmdlets;

/// <summary>
/// Creates a bridge network, as `wslc network create` does.
/// </summary>
[Cmdlet(VerbsCommon.New, "ContainerNet",
        SupportsShouldProcess = true,
        DefaultParameterSetName = CommonParameterSetNames.Default)]
[OutputType(typeof(NetworkInfo))]
public class NewContainerNet : WslcCmdlet
{
    #region Parameters

    /// <summary>
    /// The name to give the network.
    /// </summary>
    [Parameter(Position = 0, Mandatory = true)]
    [ValidateNotNullOrEmpty]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Keeps the network isolated from the outside, with no external routing.
    /// </summary>
    [Parameter]
    public SwitchParameter Internal { get; set; }

    /// <summary>
    /// Enables IPv6 addressing on the network, next to IPv4. Needs an IPv6 -Subnet, since
    /// a session has no default one.
    /// </summary>
    [Parameter]
    public SwitchParameter EnableIPv6 { get; set; }

    /// <summary>
    /// The subnet in CIDR form, like "172.30.0.0/16". The session chooses an IPv4 one when
    /// omitted.
    /// </summary>
    [Parameter]
    [ValidateNotNullOrEmpty]
    public string? Subnet { get; set; }

    /// <summary>
    /// The gateway address, which must lie in -Subnet.
    /// </summary>
    [Parameter]
    [ValidateNotNullOrEmpty]
    public string? Gateway { get; set; }

    #endregion

    #region Overrides

    /// <summary>
    /// Creates the network and writes it.
    /// </summary>
    protected override Task ProcessRecordAsync()
    {
        // IPv4 cannot be turned off: the SDK rejects EnableIPv6 on its own.
        var flags = NetworkFlags.EnableIPv4;
        if (Internal)
        {
            flags |= NetworkFlags.Internal;
        }

        if (EnableIPv6)
        {
            flags |= NetworkFlags.EnableIPv6;
        }

        var settings = new NetworkSettings(Name) { Flags = flags };

        if (Subnet is not null)
        {
            var parts = Subnet.Split('/');
            if (parts.Length != 2 || !byte.TryParse(parts[1], out var prefixLength))
            {
                throw new ArgumentException($"Invalid subnet '{Subnet}'. Expected address/prefixLength, like 172.30.0.0/16.");
            }

            settings.Subnet = new HostName(parts[0]);
            settings.SubnetPrefixLength = prefixLength;
        }

        if (Gateway is not null)
        {
            settings.Gateway = new HostName(Gateway);
        }

        if (ShouldProcess(Name, "Create network"))
        {
            WriteObject(WslcSession.CreateNetwork(settings));
        }

        return Task.CompletedTask;
    }

    #endregion
}

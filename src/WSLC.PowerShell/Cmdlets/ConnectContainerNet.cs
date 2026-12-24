using System.Management.Automation;
using System.Threading.Tasks;
using WSLC.PowerShell.Support;

namespace WSLC.PowerShell.Cmdlets;

/// <summary>
/// Connects a container to a network, as `wslc network connect` does.
/// </summary>
[Cmdlet(VerbsCommunications.Connect, "ContainerNet",
        SupportsShouldProcess = true,
        DefaultParameterSetName = CommonParameterSetNames.Default)]
public class ConnectContainerNet : SingleContainerOperationCmdlet
{
    #region Parameters

    /// <summary>
    /// The network to connect to: a name, id, id prefix or network object.
    /// </summary>
    [Parameter(Position = 1, Mandatory = true)]
    [ValidateNotNullOrEmpty]
    [NetworkNameTransformation]
    [ArgumentCompleter(typeof(NetworkArgumentCompleter))]
    public string Network { get; set; } = string.Empty;

    /// <summary>
    /// Extra DNS names for the container on this network. User-defined networks only.
    /// </summary>
    [Parameter]
    [ValidateNotNullOrEmpty]
    public string[]? NetworkAlias { get; set; }

    /// <summary>
    /// The container's static IPv4 address on this network. User-defined networks only.
    /// </summary>
    [Parameter]
    [ValidateNotNullOrEmpty]
    public string? IPv4Address { get; set; }

    /// <summary>
    /// The container's static IPv6 address on this network, which must have IPv6 enabled.
    /// </summary>
    [Parameter]
    [ValidateNotNullOrEmpty]
    public string? IPv6Address { get; set; }

    #endregion

    #region Overrides

    protected override Task ProcessRecordAsync()
    {
        var network = ParameterResolvers.CreateContainerNetwork(Network, NetworkAlias, IPv4Address, IPv6Address);
        var container = ParameterResolvers.GetContainer(Container, ContainerIdOrName, () => WslcSession);
        if (ShouldProcess(ContainerIdOrName ?? Formatter.ContainerName(container), $"Connect to network \"{Network}\""))
        {
            container.ConnectNetwork(network);
        }

        return Task.CompletedTask;
    }

    #endregion
}

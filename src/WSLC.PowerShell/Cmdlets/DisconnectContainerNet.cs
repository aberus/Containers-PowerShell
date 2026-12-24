using System.Management.Automation;
using System.Threading.Tasks;
using WSLC.PowerShell.Support;

namespace WSLC.PowerShell.Cmdlets;

/// <summary>
/// Disconnects a container from a network, as `wslc network disconnect` does.
/// </summary>
[Cmdlet(VerbsCommunications.Disconnect, "ContainerNet",
        SupportsShouldProcess = true,
        DefaultParameterSetName = CommonParameterSetNames.Default)]
public class DisconnectContainerNet : SingleContainerOperationCmdlet
{
    #region Parameters

    /// <summary>
    /// The network to disconnect from: a name, id, id prefix or network object.
    /// </summary>
    [Parameter(Position = 1, Mandatory = true)]
    [ValidateNotNullOrEmpty]
    [NetworkNameTransformation]
    [ArgumentCompleter(typeof(NetworkArgumentCompleter))]
    public string Network { get; set; } = string.Empty;

    #endregion

    #region Overrides

    protected override Task ProcessRecordAsync()
    {
        var container = ParameterResolvers.GetContainer(Container, ContainerIdOrName, () => WslcSession);
        if (ShouldProcess(ContainerIdOrName ?? Formatter.ContainerName(container), $"Disconnect from network \"{Network}\""))
        {
            container.DisconnectNetwork(Network);
        }

        return Task.CompletedTask;
    }

    #endregion
}

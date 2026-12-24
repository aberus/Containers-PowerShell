using System;
using System.Management.Automation;
using System.Threading.Tasks;
using Microsoft.WSL.Containers;
using WSLC.PowerShell.Support;

namespace WSLC.PowerShell.Cmdlets;

/// <summary>
/// Removes networks, as `wslc network remove` does.
/// </summary>
[Cmdlet(VerbsCommon.Remove, "ContainerNet",
        SupportsShouldProcess = true,
        DefaultParameterSetName = CommonParameterSetNames.Default)]
public class RemoveContainerNet : WslcCmdlet
{
    #region Parameters

    /// <summary>
    /// The ids, id prefixes or names of the networks to remove.
    /// </summary>
    [Parameter(ParameterSetName = CommonParameterSetNames.Default,
        ValueFromPipeline = true,
               Position = 0,
               Mandatory = true)]
    [ValidateNotNullOrEmpty]
    [ArgumentCompleter(typeof(NetworkArgumentCompleter))]
    public string[]? Id { get; set; }

    /// <summary>
    /// The network objects to remove.
    /// </summary>
    [Parameter(ParameterSetName = CommonParameterSetNames.NetworkObject,
        ValueFromPipeline = true,
               Position = 0,
               Mandatory = true)]
    [ValidateNotNullOrEmpty]
    public NetworkInfo[]? Network { get; set; }

    /// <summary>
    /// Treats a network that is already gone as success, like `docker network rm --force`.
    /// A network with containers connected is still not removed.
    /// </summary>
    [Parameter]
    public SwitchParameter Force { get; set; }

    #endregion

    #region Overrides

    /// <summary>
    /// Removes each network the caller confirms.
    /// </summary>
    protected override Task ProcessRecordAsync()
    {
        foreach (var id in ParameterResolvers.GetNetworkIds(Network, Id))
        {
            if (!ShouldProcess(id, "Remove network"))
            {
                continue;
            }

            try
            {
                WslcSession.DeleteNetwork(id);
            }
            catch (Exception e) when (Force && e.HResult == (int)Error.NetworkNotFound)
            {
                WriteVerbose($"No such network: {id}");
            }
        }

        return Task.CompletedTask;
    }

    #endregion
}

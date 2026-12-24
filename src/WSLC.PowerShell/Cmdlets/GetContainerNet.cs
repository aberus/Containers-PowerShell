using System;
using System.Linq;
using System.Management.Automation;
using System.Threading.Tasks;
using Microsoft.WSL.Containers;

namespace WSLC.PowerShell.Cmdlets;

/// <summary>
/// Lists networks, or gets the ones named.
/// </summary>
[Cmdlet(VerbsCommon.Get, "ContainerNet",
        DefaultParameterSetName = CommonParameterSetNames.NetworkName)]
[OutputType(typeof(NetworkInfo))]
public class GetContainerNet : WslcCmdlet
{
    #region Parameters

    /// <summary>
    /// The ids, or id prefixes, of the networks to get.
    /// </summary>
    [Parameter(ParameterSetName = CommonParameterSetNames.Default,
        ValueFromPipeline = true,
               Position = 0)]
    [ValidateNotNullOrEmpty]
    [ArgumentCompleter(typeof(NetworkArgumentCompleter))]
    public string[]? Id { get; set; }

    /// <summary>
    /// The names of the networks to get.
    /// </summary>
    [Parameter(ParameterSetName = CommonParameterSetNames.NetworkName,
        ValueFromPipeline = true,
               Position = 0)]
    [ValidateNotNullOrEmpty]
    [ArgumentCompleter(typeof(NetworkArgumentCompleter))]
    public string[]? Name { get; set; }

    #endregion

    #region Overrides

    /// <summary>
    /// Writes the networks matching the parameters, or every network when none were given.
    /// </summary>
    protected override Task ProcessRecordAsync()
    {
        foreach (var network in WslcSession.GetNetworks())
        {
            if ((Id is null || Id.Any(id => network.Id.StartsWith(id, StringComparison.OrdinalIgnoreCase))) &&
                (Name is null || Name.Contains(network.Name, StringComparer.OrdinalIgnoreCase)))
            {
                WriteObject(network);
            }
        }

        return Task.CompletedTask;
    }

    #endregion
}

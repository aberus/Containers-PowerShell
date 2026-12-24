using System.Management.Automation;
using System.Threading.Tasks;
using Microsoft.WSL.Containers;
using WSLC.PowerShell.Support;

namespace WSLC.PowerShell.Cmdlets;

[Cmdlet(VerbsCommon.Get, "Container",
        DefaultParameterSetName = CommonParameterSetNames.Default)]
[OutputType(typeof(Container))]
public class GetContainer : WslcCmdlet
{
    [Parameter(ParameterSetName = CommonParameterSetNames.Default,
        ValueFromPipeline = true,
               Position = 0)]
    [ValidateNotNullOrEmpty]
    [ArgumentCompleter(typeof(ContainerArgumentCompleter))]
    [Alias("Name", "Id")]
    public string[]? ContainerIdOrName { get; set; }

    #region Overrides
    /// <summary>
    /// Outputs container objects for each container matching the provided parameters.
    /// </summary>
    protected override Task ProcessRecordAsync()
    {
        if (ContainerIdOrName != null)
        {
            foreach (var id in ContainerIdOrName)
            {
                WriteObject(WslcRuntime.GetContainer(id, () => WslcSession));
            }
        }
        else
        {
            // Only filter by session when one was explicitly specified; otherwise list the
            // containers of every session registered in this process plus the default one. A
            // session name is used as given rather than resolved through WslcSession, so that
            // naming one that is not registered here warns instead of failing.
            var sessionName = Session is not null ? WslcRuntime.GetSessionName(WslcSession) : SessionName;

            // Containers outlive the process that created them, but the SDK cannot
            // enumerate them, so they are listed from the service and opened.
            WriteObject(WslcRuntime.GetContainers(sessionName, WriteWarning), enumerateCollection: true);
        }

        return Task.CompletedTask;
    }

    #endregion
}

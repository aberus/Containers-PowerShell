using System.Management.Automation;
using System.Threading.Tasks;
using Microsoft.WSL.Containers;
using WSLC.PowerShell.Support;

namespace WSLC.PowerShell.Cmdlets;

[Cmdlet(VerbsLifecycle.Start, "Container",
        SupportsShouldProcess = true,
        DefaultParameterSetName = CommonParameterSetNames.Default)]
[OutputType(typeof(Container), typeof(ContainerJob))]
public class StartContainer : MultiContainerOperationCmdlet
{
    #region Parameters

    /// <summary>
    /// If specified, the resulting output from STDOUT and STDERR will be written to the
    /// console and the cmdlet waits until the container's init process exits.
    /// </summary>
    [Parameter]
    public SwitchParameter Attach { get; set; }

    /// <summary>
    /// With -Attach, copy the PowerShell process's standard input (not pipeline input) to
    /// the container's init process,
    /// like `wslc container start --attach --interactive`. The container must have been
    /// created with -Input.
    /// </summary>
    [Parameter]
    [Alias("Interactive")]
    public SwitchParameter Input { get; set; }

    /// <summary>
    /// If specified, the resulting container object will be output after it has finished
    /// starting.
    /// </summary>
    [Parameter]
    public SwitchParameter PassThru { get; set; }

    /// <summary>
    /// If specified, the container runs as a PowerShell job, which is output instead of the
    /// container. The job holds the container's output and ends when it exits.
    /// </summary>
    [Parameter]
    public SwitchParameter AsJob { get; set; }

    /// <summary>
    /// A name for the job, instead of the container's. Implies -AsJob.
    /// </summary>
    [Parameter]
    [ValidateNotNullOrEmpty]
    public string? JobName { get; set; }

    #endregion

    #region Overrides

    protected override void BeginProcessing()
    {
        AsJob |= JobName is not null;
        if (AsJob && (Attach || Input || PassThru))
        {
            throw new PSArgumentException("-AsJob cannot be combined with -Attach, -Input or -PassThru.");
        }
    }

    protected override async Task ProcessRecordAsync()
    {
        foreach (var (description, resolve) in ParameterResolvers.GetContainerTargets(Container, ContainerIdOrName, () => WslcSession))
        {
            if (!ShouldProcess(description, "Start container"))
            {
                continue;
            }

            var container = resolve();
            if (AsJob)
            {
                WriteJob(container, JobName);
                continue;
            }

            var exitCode = 0;
            if (Attach)
            {
                exitCode = await ProcessOperations.AttachToHostAsync(
                    container.InitProcess,
                    Host.UI,
                    () => WslcRuntime.StartContainer(container),
                    CmdletCancellationToken,
                    forwardInput: Input);
            }
            else
            {
                WslcRuntime.StartContainer(container);
            }

            if (PassThru)
            {
                WriteObject(container);
            }

            WriteExitCodeError(exitCode);
        }
    }

    #endregion
}

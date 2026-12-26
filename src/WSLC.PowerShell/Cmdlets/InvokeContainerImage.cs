using System.Management.Automation;
using System.Threading.Tasks;
using Microsoft.WSL.Containers;
using WSLC.PowerShell.Support;

namespace WSLC.PowerShell.Cmdlets;

[Cmdlet(VerbsLifecycle.Invoke, "ContainerImage",
        SupportsShouldProcess = true,
        DefaultParameterSetName = CommonParameterSetNames.Default)]
[Alias("Run-ContainerImage", "Run-Container")]
[OutputType(typeof(Container), typeof(ContainerJob))]
public class InvokeContainerImage : CreateContainerCmdlet
{
    #region Parameters

    /// <summary>
    /// If specified, the resulting container will get deleted after it has finished
    /// running.
    /// </summary>
    [Parameter]
    public SwitchParameter RemoveAutomatically { get; set; }

    /// <summary>
    /// If specified, the resulting container object will be output after it has finished
    /// running.
    /// </summary>
    [Parameter]
    public SwitchParameter PassThru { get; set; }

    /// <summary>
    /// If specified, the container will run in detached mode without streaming its
    /// output to the console.
    /// </summary>
    [Parameter]
    public SwitchParameter Detach { get; set; }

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

    private Container? createdContainer;

    #region Overrides

    protected override void BeginProcessing()
    {
        AsJob |= JobName is not null;
        if (AsJob && (Detach || Input || PassThru))
        {
            throw new PSArgumentException("-AsJob cannot be combined with -Detach, -Input or -PassThru.");
        }
    }

    /// <summary>
    /// Creates a new container from the image, starts it, and optionally streams its
    /// output until the init process exits.
    /// </summary>
    protected override async Task ProcessRecordAsync()
    {
        foreach (var imageName in ParameterResolvers.GetImageNames(Image, ImageIdOrName))
        {
            if (!ShouldProcess(imageName, "Create and start a container from image"))
            {
                continue;
            }

            var settings = BuildContainerSettings(imageName);
            settings.EnableAutoRemove = RemoveAutomatically;

            var container = await CreateContainerAsync(imageName, settings);
            createdContainer = container;

            WslcRuntime.AnnotateNewContainer(
                WslcRuntime.GetSessionName(WslcSession),
                Name,
                container);

            if (AsJob)
            {
                WriteJob(container, JobName);
                continue;
            }

            var exitCode = 0;
            if (Detach)
            {
                container.Start();
            }
            else
            {
                exitCode = await ProcessOperations.AttachToHostAsync(
                    container.InitProcess,
                    Host.UI,
                    container.Start,
                    CmdletCancellationToken,
                    forwardInput: Input);
            }

            if (PassThru)
            {
                WriteObject(container);
            }

            WriteExitCodeError(exitCode);
        }
    }

    protected override Task StopProcessingAsync()
    {
        createdContainer?.Stop(Signal.SIGTERM, System.TimeSpan.FromSeconds(10));
        return Task.CompletedTask;
    }

    #endregion
}

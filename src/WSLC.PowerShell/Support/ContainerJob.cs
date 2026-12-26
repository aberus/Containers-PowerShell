using System;
using System.Management.Automation;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.WSL.Containers;
using AsyncCompletedEventArgs = System.ComponentModel.AsyncCompletedEventArgs;

namespace WSLC.PowerShell.Support;

/// <summary>
/// A PowerShell job that starts a container and lasts until its init process exits. Standard
/// output becomes the job's output and standard error its errors, a line at a time. The job
/// fails only when the exit code is not zero, whatever was written to standard error.
/// </summary>
public sealed class ContainerJob : Job2
{
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(10);

    private readonly CancellationTokenSource cancelSignal = new();
    private readonly Container container;
    private Task? run;
    private volatile bool stopping;
    private bool disposed;

    private ContainerJob(string command, string name, Container container)
        : base(command, name)
    {
        this.container = container;
        PSJobTypeName = nameof(ContainerJob);
    }

    public override string StatusMessage => JobStateInfo.Reason?.Message ?? string.Empty;

    public override bool HasMoreData => Output.Count > 0 || Error.Count > 0;

    public override string Location => "localhost";

    /// <summary>
    /// Starts a container that is not running yet as a job. Errors in starting it are thrown.
    /// </summary>
    internal static ContainerJob Start(Session session, string containerId, string name, string command)
    {
        // The SDK's container and process objects only work in the apartment that made them,
        // and the job outlives the cmdlet on pool threads, so it opens the container there.
        return Task.Run(async () =>
        {
            var job = new ContainerJob(command, name, session.OpenContainer(containerId, ProcessOutputMode.Event));
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            job.run = job.RunAsync(started);
            try
            {
                await started.Task.ConfigureAwait(false);
            }
            catch
            {
                job.container.Dispose();
                throw;
            }

            return job;
        }).GetAwaiter().GetResult();
    }

    public override void StopJob()
    {
        Task.Run(Stop).GetAwaiter().GetResult();
    }

    public override void StopJob(bool force, string reason)
    {
        StopJob();
    }

    /// <summary>
    /// Stops the container in the background, so that Stop-Job stops several jobs at once.
    /// </summary>
    public override void StopJobAsync()
    {
        Task.Run(() =>
        {
            Exception? error = null;
            try
            {
                Stop();
            }
            catch (Exception e)
            {
                error = e;
            }

            OnStopJobCompleted(new AsyncCompletedEventArgs(error, false, null));
        });
    }

    public override void StopJobAsync(bool force, string reason)
    {
        StopJobAsync();
    }

    /// <summary>
    /// Stops the container if it still runs and lets go of it. The container itself remains.
    /// </summary>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !disposed)
        {
            disposed = true;
            Task.Run(() =>
            {
                Stop();
                container.Dispose();
            }).GetAwaiter().GetResult();
            cancelSignal.Dispose();
        }

        base.Dispose(disposing);
    }

    private void Stop()
    {
        if (IsFinishedState(JobStateInfo.State))
        {
            return;
        }

        stopping = true;
        try
        {
            container.Stop(Signal.SIGTERM, StopTimeout);
        }
        catch (Exception) when (run!.Wait(TimeSpan.FromSeconds(1)))
        {
            // It exited by itself in the meantime.
        }

        // The rest of the output follows the exit; give up on it if it never comes.
        if (!run!.Wait(StopTimeout))
        {
            cancelSignal.Cancel();
            run.Wait();
        }
    }

    private async Task RunAsync(TaskCompletionSource started)
    {
        var output = new Utf8LineReader(line => Output.Add(PSObject.AsPSObject(line)));
        var error = new Utf8LineReader(line => Error.Add(new ErrorRecord(
            new RemoteException(line), "NativeCommandError", ErrorCategory.NotSpecified, Name)));

        Exception? failure = null;
        try
        {
            var exitCode = await ProcessOperations.AttachAndWaitAsync(
                container.InitProcess,
                output.Add,
                error.Add,
                () =>
                {
                    WslcRuntime.StartContainer(container);
                    SetJobState(JobState.Running);
                    started.SetResult();
                },
                cancelSignal.Token).ConfigureAwait(false);

            if (exitCode != 0)
            {
                failure = new ContainerProcessExitException(exitCode);
            }
        }
        catch (Exception e)
        {
            if (started.TrySetException(e))
            {
                return;
            }

            failure = e;
        }

        output.Complete();
        error.Complete();
        Output.Complete();
        Error.Complete();
        if (stopping)
        {
            SetJobState(JobState.Stopped);
        }
        else
        {
            // Receive-Job reports the reason as an error.
            SetJobStateWithReason(this, failure is null ? JobState.Completed : JobState.Failed, failure);
        }
    }

    /// <summary>
    /// Job2.SetJobState(JobState, Exception), which the PowerShell Standard library that this
    /// project compiles against leaves out. Every PowerShell the module supports has it.
    /// </summary>
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SetJobState")]
    private static extern void SetJobStateWithReason(Job2 job, JobState state, Exception? reason);

    private static bool IsFinishedState(JobState state)
    {
        return state is JobState.Completed or JobState.Failed or JobState.Stopped;
    }

    #region Not supported

    // Job2 requires these, but the job is running once it exists, and the SDK cannot pause a
    // container.
    public override void StartJob() => throw NotSupported();

    public override void StartJobAsync() => throw NotSupported();

    public override void SuspendJob() => throw NotSupported();

    public override void SuspendJob(bool force, string reason) => throw NotSupported();

    public override void SuspendJobAsync() => throw NotSupported();

    public override void SuspendJobAsync(bool force, string reason) => throw NotSupported();

    public override void ResumeJob() => throw NotSupported();

    public override void ResumeJobAsync() => throw NotSupported();

    public override void UnblockJob() => throw NotSupported();

    public override void UnblockJobAsync() => throw NotSupported();

    private static PSNotSupportedException NotSupported()
    {
        return new PSNotSupportedException("Container jobs can only be stopped, not started, suspended or resumed.");
    }

    #endregion
}

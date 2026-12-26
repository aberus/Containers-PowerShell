using System;
using System.IO;
using System.Management.Automation.Host;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Microsoft.WSL.Containers;

namespace WSLC.PowerShell.Support;

internal static class ProcessOperations
{
    // How long to keep draining output after the process has exited. The SDK raises Exited
    // and the output events on different threads, so the last chunks can land after Exited;
    // each stream ends with an empty chunk, and this only bounds the wait for one that never
    // comes (a background child still holding the stream open, say).
    private static readonly TimeSpan OutputDrainTimeout = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Waits for a WSLC process to exit, honoring the cmdlet cancellation token.
    /// </summary>
    public static async Task<int> WaitForExitAsync(Process process, CancellationToken cancellationToken)
    {
        var exited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ProcessExitHandler onExited = _ => exited.TrySetResult();
        process.Exited += onExited;
        try
        {
            if (!HasExited(process))
            {
                // Resumes on the pipeline thread: the process object belongs to its apartment,
                // and reading ExitCode from a pool thread fails with RPC_E_WRONG_THREAD.
                using (cancellationToken.Register(() => exited.TrySetCanceled(cancellationToken)))
                {
                    await exited.Task;
                }
            }

            // The Exited callback's argument is not the exit code (the service passes -1),
            // so it is read from the process once it has exited.
            return process.ExitCode;
        }
        finally
        {
            process.Exited -= onExited;
        }
    }

    /// <summary>
    /// Subscribes to a WSLC process's output events, optionally starts it, and waits for it
    /// to exit, passing its output to <paramref name="onOutput"/> and <paramref name="onError"/>
    /// on the calling thread. With <paramref name="forwardInput"/>, the host's standard input
    /// is copied to the process, which must then have been created with EnableStandardInput.
    /// The process must have been created with ProcessOutputMode.Event.
    /// </summary>
    public static async Task<int> AttachAndWaitAsync(
        Process process,
        Action<byte[]> onOutput,
        Action<byte[]> onError,
        Action? start,
        CancellationToken cancellationToken,
        bool forwardInput = false)
    {
        // The callbacks are queued and replayed here rather than run on the SDK's threads,
        // so they run on the pipeline thread and in the order they arrived.
        var chunks = Channel.CreateUnbounded<(bool IsError, byte[] Data)>(
            new UnboundedChannelOptions { SingleReader = true });
        var outputClosed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var errorClosed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var exited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        ProcessOutputHandler onOutputReceived = data => Enqueue(false, data, outputClosed);
        ProcessOutputHandler onErrorReceived = data => Enqueue(true, data, errorClosed);
        ProcessExitHandler onExited = _ => exited.TrySetResult();

        void Enqueue(bool isError, byte[] data, TaskCompletionSource closed)
        {
            // An empty chunk marks the end of the stream.
            if (data.Length == 0)
            {
                closed.TrySetResult();
            }
            else
            {
                chunks.Writer.TryWrite((isError, data));
            }
        }

        process.OutputReceived += onOutputReceived;
        process.ErrorReceived += onErrorReceived;
        process.Exited += onExited;
        InputForwarder? input = null;
        try
        {
            start?.Invoke();

            if (forwardInput)
            {
                input = InputForwarder.Start(process);
            }

            if (HasExited(process))
            {
                exited.TrySetResult();
            }

            _ = CompleteAfterExitAsync();

            await foreach (var (isError, data) in chunks.Reader.ReadAllAsync(cancellationToken))
            {
                (isError ? onError : onOutput)(data);
            }

            return process.ExitCode;
        }
        finally
        {
            input?.Dispose();
            process.OutputReceived -= onOutputReceived;
            process.ErrorReceived -= onErrorReceived;
            process.Exited -= onExited;
        }

        async Task CompleteAfterExitAsync()
        {
            await exited.Task.ConfigureAwait(false);
            await Task.WhenAny(
                Task.WhenAll(outputClosed.Task, errorClosed.Task),
                Task.Delay(OutputDrainTimeout)).ConfigureAwait(false);
            chunks.Writer.TryComplete();
        }
    }

    /// <summary>
    /// As <see cref="AttachAndWaitAsync"/>, writing the output to the PowerShell host.
    /// </summary>
    public static Task<int> AttachToHostAsync(
        Process process,
        PSHostUserInterface host,
        Action start,
        CancellationToken cancellationToken,
        bool forwardInput = false)
    {
        // A character can be split over two chunks, so each stream keeps its own decoder.
        var output = Encoding.UTF8.GetDecoder();
        var error = Encoding.UTF8.GetDecoder();
        return AttachAndWaitAsync(
            process,
            data => host.Write(output.Decode(data)),
            data => host.Write(error.Decode(data)),
            start,
            cancellationToken,
            forwardInput);
    }

    private static bool HasExited(Process process)
    {
        return process.State is ProcessState.Exited or ProcessState.Signalled;
    }

    /// <summary>
    /// Copies the host's standard input to a process on a dedicated thread, closing the
    /// process's input at end of file.
    /// </summary>
    private sealed class InputForwarder : IDisposable
    {
        private readonly Stream destination;
        private readonly Thread thread;
        private volatile bool stopping;
        private IntPtr threadHandle;

        private InputForwarder(Stream destination)
        {
            this.destination = destination;
            thread = new Thread(Run) { IsBackground = true, Name = "WSLC stdin" };
        }

        public static InputForwarder Start(Process process)
        {
            var forwarder = new InputForwarder(ProcessStreams.OpenInput(process));
            forwarder.thread.Start();
            return forwarder;
        }

        private void Run()
        {
            // The read blocks in the console (or pipe) until input arrives, so Dispose cancels
            // it through this handle; otherwise the thread would outlive the cmdlet and swallow
            // the next line typed at the prompt.
            Volatile.Write(ref threadHandle, NativeMethods.OpenThread(NativeMethods.THREAD_TERMINATE, false, NativeMethods.GetCurrentThreadId()));
            try
            {
                using var source = Console.OpenStandardInput();
                var buffer = new byte[4096];
                int read;
                while (!stopping && (read = source.Read(buffer, 0, buffer.Length)) > 0)
                {
                    destination.Write(buffer, 0, read);
                    destination.Flush();
                }
            }
            catch (Exception) when (stopping)
            {
                // Cancelled by Dispose.
            }
            catch (IOException)
            {
                // The process exited and closed its end.
            }
            finally
            {
                // Closing the stream is what the process sees as end of file.
                try
                {
                    destination.Dispose();
                }
                catch (Exception)
                {
                }
            }
        }

        public void Dispose()
        {
            stopping = true;

            // A cancel that lands between reads does nothing and the next read blocks, so it is
            // repeated until the thread is gone, within a bound: it is a background thread.
            for (var attempt = 0; attempt < 20 && !thread.Join(50); attempt++)
            {
                var handle = Volatile.Read(ref threadHandle);
                if (handle != IntPtr.Zero)
                {
                    NativeMethods.CancelSynchronousIo(handle);
                }
            }

            // Left open if the thread is somehow still reading, since cancelling needs it.
            if (!thread.IsAlive && threadHandle != IntPtr.Zero)
            {
                NativeMethods.CloseHandle(threadHandle);
                threadHandle = IntPtr.Zero;
            }
        }
    }

    private static class NativeMethods
    {
        public const uint THREAD_TERMINATE = 0x0001;

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        public static extern uint GetCurrentThreadId();

        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr OpenThread(uint desiredAccess, bool inheritHandle, uint threadId);

        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CancelSynchronousIo(IntPtr thread);

        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr handle);
    }
}

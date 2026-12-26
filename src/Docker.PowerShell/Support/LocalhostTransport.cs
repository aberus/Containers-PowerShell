using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Docker.DotNet.Handler.Abstractions;
using Docker.DotNet.LegacyHttp;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Client;

namespace Docker.PowerShell.Support;

/// <summary>
/// Docker.DotNet's TCP transport, but connecting to all addresses of the host at once and using
/// the first that answers. For localhost, Docker.DotNet tries the IPv6 address first, and Windows
/// takes two seconds to report that a daemon does not listen there, on every connection.
/// </summary>
internal sealed class LocalhostTransport : IDockerHandlerFactory<LegacyHttpTransportOptions>
{
    private static readonly IDockerHandlerFactory<LegacyHttpTransportOptions> Default = DockerHandlerFactory.Instance;

    private LocalhostTransport()
    {
    }

    public static LocalhostTransport Instance { get; } = new LocalhostTransport();

    public ResolvedTransport CreateHandler(ResolvedClientOptions clientOptions, ILogger logger)
    {
        return CreateHandler(new LegacyHttpTransportOptions(), clientOptions, logger);
    }

    public ResolvedTransport CreateHandler(LegacyHttpTransportOptions transportOptions, ResolvedClientOptions clientOptions, ILogger logger)
    {
        // The default one also works out the address to use, which depends on TLS.
        var transport = Default.CreateHandler(transportOptions, clientOptions, logger);
        transport.Handler.Dispose();

        var handler = new ManagedHandler(ConnectAsync, logger);
        transportOptions.ConfigureHandler(handler);
        return new ResolvedTransport(handler, transport.EffectiveEndpoint);
    }

    public Task<WriteClosableStream> HijackStreamAsync(HttpContent content)
    {
        return Default.HijackStreamAsync(content);
    }

    private static async Task<Socket> ConnectAsync(string host, int port, CancellationToken cancellationToken)
    {
        var addresses = await Dns.GetHostAddressesAsync(host).ConfigureAwait(false);
        var attempts = addresses.Select(address => ConnectAsync(address, port)).ToList();
        var failures = new List<Exception>();
        using var cancelled = new CancellationTokenSource();
        using var registration = cancellationToken.Register(cancelled.Cancel);
        var cancellation = Task.Delay(Timeout.Infinite, cancelled.Token);
        try
        {
            while (attempts.Count > 0)
            {
                var finished = await Task.WhenAny(attempts.Cast<Task>().Append(cancellation)).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();

                var attempt = (Task<Socket>)finished;
                attempts.Remove(attempt);
                if (attempt.Status == TaskStatus.RanToCompletion)
                {
                    return attempt.Result;
                }

                failures.Add(attempt.Exception.GetBaseException());
            }
        }
        finally
        {
            cancelled.Cancel();

            // Close the connections that turn out not to be needed.
            foreach (var attempt in attempts)
            {
                _ = attempt.ContinueWith(
                    late =>
                    {
                        if (late.Status == TaskStatus.RanToCompletion)
                        {
                            late.Result.Dispose();
                        }
                        else
                        {
                            _ = late.Exception;
                        }
                    },
                    TaskScheduler.Default);
            }
        }

        throw new AggregateException($"Could not connect to {host}:{port}.", failures);
    }

    private static async Task<Socket> ConnectAsync(IPAddress address, int port)
    {
        var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            await socket.ConnectAsync(address, port).ConfigureAwait(false);
            return socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}

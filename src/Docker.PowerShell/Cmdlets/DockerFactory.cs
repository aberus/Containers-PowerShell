using System;
using System.Collections;
using System.IO;
using Docker.DotNet;
using Docker.DotNet.Handler.Abstractions;
using Docker.DotNet.LegacyHttp;
using Docker.PowerShell.Support;

namespace Docker.PowerShell.Cmdlets;

/// <summary>
/// Builds Docker clients from the connection parameters the cmdlets share.
/// </summary>
public static class DockerFactory
{
    /// <summary>
    /// Creates a Docker client. Connection precedence follows the Docker CLI:
    /// <list type="number">
    /// <item>the <paramref name="dockerHost"/> parameter;</item>
    /// <item>the <paramref name="context"/> parameter;</item>
    /// <item>the <c>DOCKER_HOST</c> environment variable;</item>
    /// <item>the <c>DOCKER_CONTEXT</c> environment variable;</item>
    /// <item>otherwise the active context, then the OS-specific
    /// default endpoint (npipe on Windows, unix socket on Linux/macOS).</item>
    /// </list>
    /// An <c>ssh://</c> endpoint from any of those sources is served by
    /// <c>Docker.DotNet.Ssh</c>, which tunnels through the local ssh client.
    /// <paramref name="certificateLocation"/> turns on TLS for any of them. Without it, and as
    /// in the docker CLI, <c>DOCKER_TLS_VERIFY</c> does so for a host that is given by address,
    /// with the certificates in <c>DOCKER_CERT_PATH</c>. Docker.DotNet does not load the
    /// certificates that a docker context can hold.
    /// </summary>
    public static DockerClient CreateClient(string dockerHost, string context, string certificateLocation)
    {
        // The environment only applies when neither parameter was given, so that -Context wins
        // over DOCKER_HOST.
        if (string.IsNullOrWhiteSpace(dockerHost) && string.IsNullOrWhiteSpace(context))
        {
            dockerHost = Environment.GetEnvironmentVariable("DOCKER_HOST");
            context = Environment.GetEnvironmentVariable("DOCKER_CONTEXT");
        }

        // An explicit host must win over any context and the default socket.
        var isGivenByAddress = !string.IsNullOrWhiteSpace(dockerHost);
        var endpoint = isGivenByAddress ? new Uri(dockerHost)
            : !string.IsNullOrWhiteSpace(context) ? DockerConfig.Instance.GetEndpoint(context)
            : DockerConfig.Instance.GetEndpoint();
        var isNetwork = IsNetworkScheme(endpoint.Scheme);

        IAuthProvider credentials = null;
        if (!string.IsNullOrWhiteSpace(certificateLocation))
        {
            credentials = TlsCredentials.FromDirectory(certificateLocation);
        }
        else if (isNetwork)
        {
            credentials = isGivenByAddress ? GetEnvironmentCredentials() : null;

            // Docker.DotNet would use plain HTTP for this address otherwise.
            if (credentials == null && endpoint.Scheme == Uri.UriSchemeHttps)
            {
                credentials = TlsCredentials.ServerOnly();
            }
        }

        // https://docs.docker.com/reference/api/engine/
        var builder = new DockerClientBuilder()
            .WithEndpoint(endpoint)
            .WithAuthProvider(AsyncUploadHandler.AddTo(credentials));
        if (isNetwork && endpoint.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
        {
            builder = builder.WithTransportOptions(LocalhostTransport.Instance, new LegacyHttpTransportOptions());
        }

        return builder.Build();
    }

    /// <summary>
    /// The credentials that DOCKER_TLS_VERIFY asks for, or null when it is not set. Like the
    /// docker CLI, any value counts, and the certificates default to those in its
    /// configuration folder.
    /// </summary>
    private static IAuthProvider GetEnvironmentCredentials()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DOCKER_TLS_VERIFY")))
        {
            return null;
        }

        var directory = Environment.GetEnvironmentVariable("DOCKER_CERT_PATH");
        if (string.IsNullOrWhiteSpace(directory))
        {
            directory = Environment.GetEnvironmentVariable("DOCKER_CONFIG");
        }

        if (string.IsNullOrWhiteSpace(directory))
        {
            directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".docker");
        }

        return TlsCredentials.FromDirectory(directory);
    }

    private static bool IsNetworkScheme(string scheme)
    {
        return scheme == "tcp" || scheme == Uri.UriSchemeHttp || scheme == Uri.UriSchemeHttps;
    }

    /// <summary>
    /// Creates a client from the parameters bound so far on the command line, for argument
    /// completers that must reach the daemon while the user is still typing.
    /// </summary>
    public static DockerClient CreateClient(IDictionary fakeBoundParameters)
    {
        var hostAddress = fakeBoundParameters["HostAddress"] as string;
        var context = fakeBoundParameters["Context"] as string;
        var certificateLocation = fakeBoundParameters["CertificateLocation"] as string;
        return CreateClient(hostAddress, context, certificateLocation);
    }
}

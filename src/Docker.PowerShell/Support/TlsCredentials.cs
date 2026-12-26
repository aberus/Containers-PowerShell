using System;
using System.IO;
using System.Net.Security;
using Docker.DotNet.Handler.Abstractions;
using Docker.DotNet.X509;

namespace Docker.PowerShell.Support;

/// <summary>
/// Sets up TLS for connections to a docker daemon.
/// </summary>
internal static class TlsCredentials
{
    private const string CertificateFile = "cert.pem";
    private const string KeyFile = "key.pem";
    private const string AuthorityFile = "ca.pem";

    /// <summary>
    /// TLS without a client certificate. The daemon's certificate has to be trusted by the
    /// operating system.
    /// </summary>
    public static IAuthProvider ServerOnly()
    {
        return new CertificateCredentials(null);
    }

    /// <summary>
    /// TLS with the files that the docker CLI looks for in <c>DOCKER_CERT_PATH</c>. With a
    /// ca.pem the daemon's certificate has to be issued by it, else by an authority that the
    /// operating system trusts.
    /// </summary>
    public static IAuthProvider FromDirectory(string directory)
    {
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"The certificate folder '{directory}' does not exist.");
        }

        foreach (var file in new[] { CertificateFile, KeyFile })
        {
            if (!File.Exists(Path.Combine(directory, file)))
            {
                throw new FileNotFoundException($"The certificate folder '{directory}' does not contain {file}.");
            }
        }

        var credentials = new CertificateCredentials(DockerTlsCertificates.LoadCertificateFromPemFiles(
            Path.Combine(directory, CertificateFile),
            Path.Combine(directory, KeyFile)));

        var authorityPath = Path.Combine(directory, AuthorityFile);
        if (File.Exists(authorityPath))
        {
            var isIssuedByAuthority = DockerTlsCertificates.CreateCertificateAuthorityValidationCallback(
                DockerTlsCertificates.LoadCertificateAuthorityFromPemFile(authorityPath));

            // Docker.DotNet only checks who issued the certificate. Without checking the name
            // too, anyone with a certificate of that authority could pose as the daemon.
            credentials.ServerCertificateValidationCallback = (sender, certificate, chain, errors) =>
                (errors & ~SslPolicyErrors.RemoteCertificateChainErrors) == SslPolicyErrors.None &&
                isIssuedByAuthority(sender, certificate, chain, errors);
        }

        return credentials;
    }
}

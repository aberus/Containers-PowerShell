using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Docker.DotNet.Handler.Abstractions;

namespace Docker.PowerShell.Support;

/// <summary>
/// Makes uploads of unknown length, such as a tar archive built on the fly, work in Windows
/// PowerShell. .NET Framework's StreamContent ends up calling the synchronous Stream.Write,
/// which the chunked stream of Docker.DotNet does not support.
/// </summary>
internal sealed class AsyncUploadHandler : DelegatingHandler
{
    private AsyncUploadHandler(HttpMessageHandler innerHandler)
        : base(innerHandler)
    {
    }

    /// <summary>
    /// Adds the handler to a client. Docker.DotNet only lets an authentication provider wrap
    /// its transport, so this wraps the one to use, which may be null for no authentication.
    /// Returns that provider itself on runtimes that do not need the handler.
    /// </summary>
    public static IAuthProvider AddTo(IAuthProvider provider)
    {
        return RuntimeInformation.FrameworkDescription.StartsWith(".NET Framework", StringComparison.Ordinal)
            ? new HandlerProvider(provider ?? NoopAuthProvider.Instance)
            : provider;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Content is StreamContent content && content.Headers.ContentLength == null)
        {
            request.Content = new AsyncStreamContent(content);
        }

        return base.SendAsync(request, cancellationToken);
    }

    private sealed class HandlerProvider : IAuthProvider
    {
        private readonly IAuthProvider _provider;

        public HandlerProvider(IAuthProvider provider)
        {
            _provider = provider;
        }

        public bool TlsEnabled => _provider.TlsEnabled;

        public HttpMessageHandler ConfigureHandler(HttpMessageHandler handler)
        {
            return new AsyncUploadHandler(_provider.ConfigureHandler(handler));
        }
    }

    /// <summary>
    /// Sends the stream of another content using asynchronous writes only.
    /// </summary>
    private sealed class AsyncStreamContent : HttpContent
    {
        private readonly HttpContent _content;

        public AsyncStreamContent(HttpContent content)
        {
            _content = content;
            foreach (var header in content.Headers)
            {
                Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        }

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext context)
        {
            var source = await _content.ReadAsStreamAsync().ConfigureAwait(false);
            await source.CopyToAsync(stream).ConfigureAwait(false);
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _content.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}

namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>The one way the plugin makes its web client: an answer larger than the limit is refused, and a slow service is given up on.</summary>
public static class ServiceHttp
{
    /// <summary>The biggest answer read from a service. A real answer is a few hundred kilobytes at most.</summary>
    public const long MaxResponseBytes = 10 * 1024 * 1024;

    public static HttpClient Create(HttpMessageHandler? handler = null)
        => new(handler ?? new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
        {
            Timeout = TimeSpan.FromSeconds(30),
            MaxResponseContentBufferSize = MaxResponseBytes,
        };
}

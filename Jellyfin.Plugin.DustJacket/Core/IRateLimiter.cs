namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>Holds a caller back until it may make its next request to an outside service.</summary>
public interface IRateLimiter
{
    Task WaitAsync(CancellationToken cancellationToken);
}

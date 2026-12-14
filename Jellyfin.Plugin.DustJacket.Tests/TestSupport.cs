using System.Net;
using System.Text;
using Jellyfin.Plugin.DustJacket.Core;

namespace Jellyfin.Plugin.DustJacket.Tests;

internal static class Fixtures
{
    public static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));
}

internal sealed class NoLimit : IRateLimiter
{
    public Task WaitAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>A clock whose delays take no real time: a delay just moves the clock forward and is recorded.</summary>
internal sealed class FakeClock
{
    public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public List<TimeSpan> Delays { get; } = new();

    public Task Delay(TimeSpan span, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Delays.Add(span);
        Now += span;
        return Task.CompletedTask;
    }
}

/// <summary>An HTTP handler that answers from a queue of canned replies and remembers each request.</summary>
internal sealed class FakeHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpResponseMessage>> _replies = new();

    public List<HttpRequestMessage> Requests { get; } = new();

    public FakeHandler Reply(HttpStatusCode status, string body, Action<HttpResponseMessage>? configure = null)
    {
        _replies.Enqueue(() =>
        {
            var response = new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            configure?.Invoke(response);
            return response;
        });
        return this;
    }

    public FakeHandler Throw(Exception exception)
    {
        _replies.Enqueue(() => throw exception);
        return this;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Requests.Add(request);
        if (_replies.Count == 0)
        {
            throw new InvalidOperationException("The test queued no reply for request " + (Requests.Count));
        }

        return Task.FromResult(_replies.Dequeue()());
    }
}

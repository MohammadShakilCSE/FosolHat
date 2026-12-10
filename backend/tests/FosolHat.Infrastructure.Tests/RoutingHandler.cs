using System.Net;

namespace FosolHat.Infrastructure.Tests;

/// <summary>A fake provider: answers each request with what the test's function returns, and remembers the requests.</summary>
public sealed class RoutingHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, string, string> _answer;

    public RoutingHandler(Func<HttpRequestMessage, string, string> answer)
    {
        _answer = answer;
    }

    /// <summary>Every request so far: the path and the body.</summary>
    public List<(HttpRequestMessage Request, string Body)> Requests { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content == null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add((request, body));
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(_answer(request, body)) };
    }
}

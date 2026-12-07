using System.Net;
using System.Net.Http;

namespace DarkLight.Tests;

/// <summary>Answers by exact URL; anything unknown is a 404.</summary>
internal sealed class FakeHttpHandler : HttpMessageHandler
{
    private readonly Dictionary<string, Func<HttpResponseMessage>> _routes = [];

    public List<HttpRequestMessage> Requests { get; } = [];

    public void Respond(string url, HttpStatusCode status, string content) =>
        _routes[url] = () => new HttpResponseMessage(status) { Content = new StringContent(content) };

    public void Respond(string url, byte[] content) =>
        _routes[url] = () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) };

    public void Throw(string url, Exception exception) => _routes[url] = () => throw exception;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);

        return _routes.TryGetValue(request.RequestUri!.ToString(), out Func<HttpResponseMessage>? respond)
            ? Task.FromResult(respond())
            : Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}

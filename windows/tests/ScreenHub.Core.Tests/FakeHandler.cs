using System.Net;

namespace ScreenHub.Core.Tests;

internal sealed class FakeHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;
    public List<(HttpMethod Method, string Url)> Requests { get; } = new();

    public FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) => _respond = respond;

    public static FakeHandler Status(HttpStatusCode code) => new(_ => new HttpResponseMessage(code));

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add((request.Method, request.RequestUri!.AbsoluteUri));
        return Task.FromResult(_respond(request));
    }
}

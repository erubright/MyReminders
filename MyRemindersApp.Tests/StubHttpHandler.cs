using System.Net;
using System.Net.Http.Json;

namespace MyRemindersApp.Tests;

/// <summary>
/// Stands in for MyRemindersDb: records the request it receives and answers
/// with a fixed status code and optional JSON body.
/// </summary>
public class StubHttpHandler(HttpStatusCode status, object? body = null) : HttpMessageHandler
{
    public HttpRequestMessage? Request { get; private set; }
    public string? RequestBody { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Request = request;
        RequestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);

        var response = new HttpResponseMessage(status);
        if (body is not null) response.Content = JsonContent.Create(body);
        return response;
    }
}
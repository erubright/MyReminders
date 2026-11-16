using System.Net;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using MyRemindersApp.Actuator;

namespace MyRemindersApp.Tests;

public class RemindersApiHealthCheckTests
{
    private static Task<HealthCheckResult> Check(HttpMessageHandler handler)
    {
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://db/") };
        return new RemindersApiHealthCheck(http).CheckHealthAsync(new HealthCheckContext());
    }

    [Fact]
    public async Task WhenDbIsReady_IsHealthy_AndCallsReadinessEndpoint()
    {
        var handler = new StubHttpHandler(HttpStatusCode.OK);

        var result = await Check(handler);

        Assert.Equal(HealthStatus.Healthy, result.Status);
        Assert.Equal("http://db/actuator/health/readiness", handler.Request!.RequestUri!.ToString());
    }

    [Fact]
    public async Task WhenDbIsNotReady_IsUnhealthy()
    {
        var result = await Check(new StubHttpHandler(HttpStatusCode.ServiceUnavailable));

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.Contains("503", result.Description);
    }

    [Fact]
    public async Task WhenDbIsUnreachable_IsUnhealthy()
    {
        var result = await Check(new FailingHttpHandler());

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.IsType<HttpRequestException>(result.Exception);
    }

    /// <summary>Behaves like a connection refused.</summary>
    private class FailingHttpHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            throw new HttpRequestException("Connection refused");
    }
}

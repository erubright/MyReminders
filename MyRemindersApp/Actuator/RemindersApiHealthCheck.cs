using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MyRemindersApp.Actuator;

/// <summary>
/// Ready only when MyRemindersDb says it is ready: the web app has nothing to serve without it.
/// </summary>
public class RemindersApiHealthCheck(HttpClient http) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await http.GetAsync("actuator/health/readiness", cancellationToken);
            return response.IsSuccessStatusCode
                ? HealthCheckResult.Healthy("MyRemindersDb is ready")
                : HealthCheckResult.Unhealthy($"MyRemindersDb readiness returned {(int)response.StatusCode}");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("MyRemindersDb is unreachable", ex);
        }
    }
}

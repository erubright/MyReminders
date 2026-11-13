using Microsoft.EntityFrameworkCore;
using MyRemindersDb.Scaffolded;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MyRemindersDb.Actuator;

public class RemindersTableHealthCheck(ScaffoldedContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var count = await db.Reminders.CountAsync(cancellationToken);
            return HealthCheckResult.Healthy($"{count} reminders");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Query failed", ex);
        }
    }
}

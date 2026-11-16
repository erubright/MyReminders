using System.Reflection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MyRemindersApp.Actuator;

/// <summary>
/// Spring Boot Actuator compatible endpoints: /actuator/health, /health/liveness,
/// /health/readiness and /info, matching the shapes ex-simple-db exposes.
/// </summary>
public static class ActuatorExtensions
{
    private static readonly string AssemblyVersion =
        Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion ?? "unknown";

    public static IServiceCollection AddActuator(this IServiceCollection services, string remindersApiUrl)
    {
        services.AddHttpClient<RemindersApiHealthCheck>(client =>
        {
            client.BaseAddress = new Uri(remindersApiUrl);
            client.Timeout = TimeSpan.FromSeconds(3);
        });

        services.AddHealthChecks()
            .AddCheck<RemindersApiHealthCheck>("reminders-api", tags: ["ready"]);
        return services;
    }
    
    public static IEndpointRouteBuilder MapActuator(this IEndpointRouteBuilder endpoints)
    {
        var actuator = endpoints.MapGroup("/actuator");

        actuator.MapHealthChecks("/health", new HealthCheckOptions
        {
            ResponseWriter = WriteHealthJson
        });

        // Probes stay anonymous: a liveness probe that 401s restarts every pod.
        actuator.MapHealthChecks("/health/liveness", new HealthCheckOptions
        {
            Predicate = _ => false,
            ResponseWriter = WriteHealthStatusJson
        }).AllowAnonymous();

        actuator.MapHealthChecks("/health/readiness", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("ready"),
            ResponseWriter = WriteHealthStatusJson
        }).AllowAnonymous();

        actuator.MapGet("/info", (IConfiguration config, IHostEnvironment env) => new
        {
            app = new
            {
                name = config["Info:App:Name"],
                version = config["Info:App:Version"] ?? AssemblyVersion,
                description = config["Info:App:Description"]
            },
            environment = env.EnvironmentName
        });

        return endpoints;
    }

    private static string ToSpringStatus(HealthStatus status) => status switch
    {
        HealthStatus.Healthy or HealthStatus.Degraded => "UP",
        _ => "DOWN"
    };

    private static Task WriteHealthStatusJson(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";
        return context.Response.WriteAsJsonAsync(new
        {
            status = ToSpringStatus(report.Status)
        });
    }

    private static Task WriteHealthJson(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";
        return context.Response.WriteAsJsonAsync(new
        {
            status = ToSpringStatus(report.Status),
            components = report.Entries.ToDictionary(
                e => e.Key,
                e => new
                {
                    status = ToSpringStatus(e.Value.Status),
                    details = new { description = e.Value.Description }
                })
        });
    }
}

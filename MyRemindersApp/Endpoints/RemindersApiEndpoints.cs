using MyRemindersApp.Clients;
using MyRemindersApp.Dtos;

namespace MyRemindersApp.Endpoints;

/// <summary>The browser's API: /api/reminders, forwarded to MyRemindersDb.</summary>
public static class RemindersApiEndpoints
{
    public static IEndpointRouteBuilder MapRemindersApi(this IEndpointRouteBuilder endpoints)
    {
        var reminders = endpoints.MapGroup("/api/reminders");
        reminders.MapGet("", GetReminders);
        reminders.MapGet("/{id:long}", GetReminderById);
        reminders.MapPost("", CreateReminder);
        reminders.MapPut("/{id:long}", UpdateReminder);
        reminders.MapDelete("/{id:long}", DeleteReminder);
        return endpoints;
    }

    internal static async Task<IResult> GetReminders([AsParameters] ReminderQuery q, IRemindersApi api, CancellationToken ct) =>
        Results.Ok(await api.ListAsync(q, ct));

    internal static async Task<IResult> GetReminderById(long id, IRemindersApi api, CancellationToken ct) =>
        await api.GetAsync(id, ct) is { } r ? Results.Ok(r) : Results.NotFound();

    internal static async Task<IResult> CreateReminder(ReminderRequest request, IRemindersApi api, CancellationToken ct)
    {
        try
        {
            var r = await api.CreateAsync(request, ct);
            return Results.Created($"/api/reminders/{r.Id}", r);
        }
        catch (ReminderValidationException ex)
        {
            return Results.ValidationProblem(ex.Errors);
        }
    }

    internal static async Task<IResult> UpdateReminder(long id, ReminderRequest request, IRemindersApi api, CancellationToken ct)
    {
        try
        {
            return await api.UpdateAsync(id, request, ct) is { } r ? Results.Ok(r) : Results.NotFound();
        }
        catch (ReminderValidationException ex)
        {
            return Results.ValidationProblem(ex.Errors);
        }
    }

    internal static async Task<IResult> DeleteReminder(long id, IRemindersApi api, CancellationToken ct) =>
        await api.DeleteAsync(id, ct) ? Results.NoContent() : Results.NotFound();
}

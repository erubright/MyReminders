using MyRemindersDb.Dtos;
using MyRemindersDb.Services;

namespace MyRemindersDb.Endpoints;

/// <summary>
/// Reminder CRUD
/// </summary>
public static class ReminderEndpoints
{
    public static IEndpointRouteBuilder MapReminderEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var reminders = endpoints.MapGroup("/reminders");
        reminders.MapGet("", GetReminders);
        reminders.MapGet("/{id:long}", GetReminderById);
        reminders.MapPost("", CreateReminder);
        reminders.MapPut("/{id:long}", UpdateReminder);
        reminders.MapDelete("/{id:long}", DeleteReminder);
        return endpoints;
    }

    internal static async Task<IResult> GetReminders([AsParameters] ReminderQuery q, IReminderService svc, CancellationToken ct) =>
        Results.Ok(await svc.ListAsync(q, ct));
            
    internal static async Task<IResult> GetReminderById(long id, IReminderService svc, CancellationToken ct) =>
        await svc.GetAsync(id, ct) is { } r ? Results.Ok(r) : Results.NotFound();

    internal static async Task<IResult> CreateReminder(ReminderRequest request, IReminderService svc, CancellationToken ct)
    {
        var r = await svc.CreateAsync(request, ct);
        return Results.Created($"/reminders/{r.Id}", r);        
    }
    
    internal static async Task<IResult> UpdateReminder(long id, ReminderRequest updated, IReminderService svc, CancellationToken ct) =>
        await svc.UpdateAsync(id, updated, ct) is { } r ? Results.Ok(r) : Results.NotFound();

    internal static async Task<IResult> DeleteReminder(long id, IReminderService svc, CancellationToken ct) =>
        await svc.DeleteAsync(id, ct) ? Results.NoContent() : Results.NotFound();
}

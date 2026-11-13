using MyRemindersDb.Dtos;
using MyRemindersDb.Scaffolded;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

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

    private static async Task<IResult> GetReminders([AsParameters] ReminderQuery q, ScaffoldedContext db)
    {
        var query = db.Reminders.AsQueryable();

        if (!string.IsNullOrWhiteSpace(q.Title)) query = query.Where(r => EF.Functions.ILike(r.Title, $"%{q.Title}%"));
        if (q.Completed is not null) query = query.Where(r => r.Completed == q.Completed);
        if (q.DueBefore is { } before)
        {
            var cutoff = before.UtcDateTime;
            query = query.Where(r => r.DueAt < cutoff);
        }
        if (q.DueAfter is { } after)
        {
            var cutoff = after.UtcDateTime;
            query = query.Where(r => r.DueAt >= cutoff);
        }

        var limit = Math.Clamp(q.Limit ?? 50, 1, 200);
        var offset = Math.Max(q.Offset ?? 0, 0);

        return Results.Ok(await query
            .OrderBy(r => r.DueAt)
            .ThenBy(r => r.Id)
            .Skip(offset)
            .Take(limit)
            .Select(AsResponse)
            .ToListAsync());    
    }
            
    private static async Task<IResult> GetReminderById(long id, ScaffoldedContext db) =>
        await db.Reminders.FindAsync(id) is Reminder reminder
            ? Results.Ok(ToResponse(reminder))
            : Results.NotFound();

    private static async Task<IResult> CreateReminder(ReminderRequest request, ScaffoldedContext db)
    {
        var reminder = new Reminder
        {
            Title = request.Title,
            Description = request.Description,
            DueAt = request.DueAt?.UtcDateTime,
            Completed = request.Completed,
        };        
        db.Reminders.Add(reminder);
        await db.SaveChangesAsync();
        return Results.Created($"/reminders/{reminder.Id}", ToResponse(reminder));
    }

    private static async Task<IResult> UpdateReminder(long id, ReminderRequest updated, ScaffoldedContext db)
    {
        var reminder = await db.Reminders.FindAsync(id);
        if (reminder is null) return Results.NotFound();
        reminder.Title = updated.Title;
        reminder.Description = updated.Description;
        reminder.DueAt = updated.DueAt?.UtcDateTime;
        reminder.Completed = updated.Completed;
        await db.SaveChangesAsync();
        return Results.Ok(ToResponse(reminder));
    }

    private static async Task<IResult> DeleteReminder(long id, ScaffoldedContext db)
    {
        var reminder = await db.Reminders.FindAsync(id);
        if (reminder is null) return Results.NotFound();
        db.Reminders.Remove(reminder);
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    private static ReminderResponse ToResponse(Reminder r) =>
        new(r.Id, r.Title, r.Description, r.DueAt, r.Completed, r.CreatedAt, r.UpdatedAt);

    private static readonly Expression<Func<Reminder, ReminderResponse>> AsResponse =
        r => new ReminderResponse(r.Id, r.Title, r.Description, r.DueAt, r.Completed, r.CreatedAt, r.UpdatedAt);
}

using MyRemindersDb.Dtos;
using MyRemindersDb.Scaffolded;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace MyRemindersDb.Endpoints;

/// <summary>
/// Reminder CRUD plus search routes
/// </summary>
public static class ReminderEndpoints
{
    public static IEndpointRouteBuilder MapReminderEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var reminders = endpoints.MapGroup("/reminders");

        reminders.MapGet("", GetAllReminders);
        reminders.MapGet("/{id:long}", GetReminderById);
        reminders.MapPost("", CreateReminder);
        reminders.MapPut("/{id:long}", UpdateReminder);
        reminders.MapDelete("/{id:long}", DeleteReminder);
        reminders.MapGet("/search/findByTitle", FindByTitle);
        // reminders.MapGet("/search/findByLastNameIgnoreCaseAndFirstNameIgnoreCase", FindByFullNameIgnoreCase);

        return endpoints;
    }

    private static async Task<IResult> GetAllReminders(ScaffoldedContext db) =>
        Results.Ok(await db.Reminders
            .OrderBy(r => r.DueAt == null)
            .ThenByDescending(r => r.DueAt)
            .ThenBy(r => r.Id)
            .Select(AsResponse)
            .ToListAsync());
            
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

    private static async Task<IResult> FindByTitle(string title, ScaffoldedContext db) =>
        Results.Ok(await db.Reminders
            .Where(r => EF.Functions.ILike(r.Title, $"%{title}%"))
            .Select(AsResponse)
            .ToListAsync());

    private static ReminderResponse ToResponse(Reminder r) =>
        new(r.Id, r.Title, r.Description, r.DueAt, r.Completed, r.CreatedAt, r.UpdatedAt);

    private static readonly Expression<Func<Reminder, ReminderResponse>> AsResponse =
        r => new ReminderResponse(r.Id, r.Title, r.Description, r.DueAt, r.Completed, r.CreatedAt, r.UpdatedAt);
}

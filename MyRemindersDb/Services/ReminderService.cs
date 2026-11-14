using MyRemindersDb.Dtos;
using MyRemindersDb.Scaffolded;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace MyRemindersDb.Services;

public class ReminderService(ScaffoldedContext db) : IReminderService
{
    public async Task<ReminderResponse?> GetAsync(long id, CancellationToken ct = default) =>
        await db.Reminders.FindAsync([id], ct) is Reminder reminder
            ? ToResponse(reminder)
            : null;
    
    public async Task<ReminderResponse> CreateAsync(ReminderRequest request, CancellationToken ct = default)
    {
        var reminder = new Reminder
        {
            Title = request.Title,
            Description = request.Description,
            DueAt = request.DueAt?.UtcDateTime,
            Completed = request.Completed,
        };        
        db.Reminders.Add(reminder);
        await db.SaveChangesAsync(ct);
        return ToResponse(reminder);
    }

    public async Task<ReminderResponse?> UpdateAsync(long id, ReminderRequest updated, CancellationToken ct = default)
    {
        var reminder = await db.Reminders.FindAsync([id], ct);
        if (reminder is null) return null;
        reminder.Title = updated.Title;
        reminder.Description = updated.Description;
        reminder.DueAt = updated.DueAt?.UtcDateTime;
        reminder.Completed = updated.Completed;
        await db.SaveChangesAsync(ct);
        return ToResponse(reminder);
    }

    public async Task<bool> DeleteAsync(long id, CancellationToken ct = default)
    {
        var reminder = await db.Reminders.FindAsync([id], ct);
        if (reminder is null) return false;
        db.Reminders.Remove(reminder);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<ReminderResponse>> ListAsync(ReminderQuery q, CancellationToken ct = default)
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

        return await query
            .OrderBy(r => r.DueAt)
            .ThenBy(r => r.Id)
            .Skip(q.EffectiveOffset)
            .Take(q.EffectiveLimit)
            .Select(AsResponse)
            .ToListAsync(ct);
    }

    private static ReminderResponse ToResponse(Reminder r) =>
        new(r.Id, r.Title, r.Description, r.DueAt, r.Completed, r.CreatedAt, r.UpdatedAt);

    private static readonly Expression<Func<Reminder, ReminderResponse>> AsResponse =
        r => new ReminderResponse(r.Id, r.Title, r.Description, r.DueAt, r.Completed, r.CreatedAt, r.UpdatedAt);

}

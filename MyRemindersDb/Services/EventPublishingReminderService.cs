using MyRemindersDb.Dtos;
using MyRemindersDb.Events;

namespace MyRemindersDb.Services;

/// <summary>
/// Decorator: forwards every call to the real service and publishes an event
/// after each successful change. Reads pass straight through.
/// </summary>
public class EventPublishingReminderService(IReminderService inner, IReminderEventPublisher events)
    : IReminderService
{
    public Task<ReminderResponse?> GetAsync(long id, CancellationToken ct = default) =>
        inner.GetAsync(id, ct);

    public Task<IReadOnlyList<ReminderResponse>> ListAsync(ReminderQuery q, CancellationToken ct = default) =>
        inner.ListAsync(q, ct);

    public async Task<ReminderResponse> CreateAsync(ReminderRequest request, CancellationToken ct = default)
    {
        var created = await inner.CreateAsync(request, ct);
        await events.PublishCreatedAsync(created);
        return created;
    }

    public async Task<ReminderResponse?> UpdateAsync(long id, ReminderRequest updated, CancellationToken ct = default)
    {
        var reminder = await inner.UpdateAsync(id, updated, ct);
        if (reminder is not null) await events.PublishUpdatedAsync(reminder);
        return reminder;
    }

    public async Task<bool> DeleteAsync(long id, CancellationToken ct = default)
    {
        var deleted = await inner.DeleteAsync(id, ct);
        if (deleted) await events.PublishDeletedAsync(id);
        return deleted;
    }
}
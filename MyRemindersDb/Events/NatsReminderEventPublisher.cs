using MyRemindersDb.Dtos;
using NATS.Client.Core;

namespace MyRemindersDb.Events;

public class NatsReminderEventPublisher(INatsConnection nats, ILogger<NatsReminderEventPublisher> logger) 
    : IReminderEventPublisher
{
    public const string SubjectPrefix = "reminders.events";

    public Task PublishCreatedAsync(ReminderResponse reminder) =>
        PublishAsync("created", reminder);

    public Task PublishDeletedAsync(long id) =>
        PublishAsync("deleted", new ReminderDeletedEvent(id));

    public Task PublishUpdatedAsync(ReminderResponse reminder) =>
        PublishAsync("updated", reminder);

    private async Task PublishAsync<T>(string eventType, T data)
    {
        var subject = $"{SubjectPrefix}.{eventType}";
        try
        {
            await nats.PublishAsync(subject, data);
        }
        catch (Exception ex)
        {
            // The database change is already committed; a lost event must not fail the request.
            logger.LogWarning(ex, "Failed to publish {Subject}", subject);
        }
    }
}

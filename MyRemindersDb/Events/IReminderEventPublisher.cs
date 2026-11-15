using MyRemindersDb.Dtos;

namespace MyRemindersDb.Events;

/// <summary>Announces committed reminder changes to anyone listening.</summary>
public interface IReminderEventPublisher
{
    Task PublishCreatedAsync(ReminderResponse reminder);

    Task PublishUpdatedAsync(ReminderResponse reminder);

    Task PublishDeletedAsync(long id);
}
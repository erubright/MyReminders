using MyRemindersDb.Dtos;

namespace MyRemindersDb.Services;

public interface IReminderService
{
    Task<ReminderResponse?> GetAsync(long id, CancellationToken ct = default);

    Task<ReminderResponse> CreateAsync(ReminderRequest request, CancellationToken ct = default);

    Task<ReminderResponse?> UpdateAsync(long id, ReminderRequest updated, CancellationToken ct = default);

    Task<bool> DeleteAsync(long id, CancellationToken ct = default);

    Task<IReadOnlyList<ReminderResponse>> ListAsync(ReminderQuery q, CancellationToken ct = default);

}

using MyRemindersApp.Dtos;

namespace MyRemindersApp.Clients;

/// <summary>The reminder operations the web UI needs, independent of how they reach MyRemindersDb.</summary>
public interface IRemindersApi
{
    Task<IReadOnlyList<ReminderResponse>> ListAsync(ReminderQuery query, CancellationToken ct = default);

    Task<ReminderResponse?> GetAsync(long id, CancellationToken ct = default);

    /// <exception cref="ReminderValidationException">The request failed validation.</exception>
    Task<ReminderResponse> CreateAsync(ReminderRequest request, CancellationToken ct = default);

    /// <exception cref="ReminderValidationException">The request failed validation.</exception>
    Task<ReminderResponse?> UpdateAsync(long id, ReminderRequest request, CancellationToken ct = default);

    Task<bool> DeleteAsync(long id, CancellationToken ct = default);
}
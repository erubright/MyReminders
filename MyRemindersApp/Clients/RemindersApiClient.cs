using System.Net;
using Microsoft.AspNetCore.WebUtilities;
using MyRemindersApp.Dtos;

namespace MyRemindersApp.Clients;

/// <summary>Typed HttpClient for the MyRemindersDb REST API.</summary>
public class RemindersApiClient(HttpClient http) : IRemindersApi
{
    public async Task<ReminderResponse> CreateAsync(ReminderRequest request, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync("reminders", request, ct);
        await ThrowIfValidationFailed(response, ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ReminderResponse>(ct))!;
    }

    public async Task<bool> DeleteAsync(long id, CancellationToken ct = default)
    {
        using var response = await http.DeleteAsync($"reminders/{id}", ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return false;
        response.EnsureSuccessStatusCode();
        return true;
    }

    public async Task<ReminderResponse?> GetAsync(long id, CancellationToken ct = default)
    {
        using var response = await http.GetAsync($"reminders/{id}", ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ReminderResponse>(ct);
    }

    public async Task<IReadOnlyList<ReminderResponse>> ListAsync(ReminderQuery query, CancellationToken ct = default) =>
        await http.GetFromJsonAsync<List<ReminderResponse>>(ListUrl(query), ct) ?? [];

    public async Task<ReminderResponse?> UpdateAsync(long id, ReminderRequest request, CancellationToken ct = default)
    {
        using var response = await http.PutAsJsonAsync($"reminders/{id}", request, ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;    
        await ThrowIfValidationFailed(response, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ReminderResponse>(ct);
    }

    /// <summary>"reminders?title=milk&amp;completed=false" — unset filters are left out.</summary>
    internal static string ListUrl(ReminderQuery q) =>
        QueryHelpers.AddQueryString("reminders", new Dictionary<string, string?>
        {
            ["title"] = q.Title,
            ["completed"] = q.Completed?.ToString().ToLowerInvariant(),
            ["dueBefore"] = q.DueBefore?.ToString("O"),
            ["dueAfter"] = q.DueAfter?.ToString("O"),
            ["limit"] = q.Limit?.ToString(),
            ["offset"] = q.Offset?.ToString(),
        });

    private static async Task ThrowIfValidationFailed(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.StatusCode != HttpStatusCode.BadRequest) return;
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(ct);
        throw new ReminderValidationException(problem?.Errors ?? new Dictionary<string, string[]>());
    }
}

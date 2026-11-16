namespace MyRemindersApp.Clients;

/// <summary>MyRemindersDb rejected a request; <see cref="Errors"/> holds the per-field messages.</summary>
public class ReminderValidationException(IDictionary<string, string[]> errors)
    : Exception("The reminder failed validation.")
{
    public IDictionary<string, string[]> Errors { get; } = errors;
}
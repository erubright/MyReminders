namespace MyRemindersDb.Dtos;

public record ReminderQuery(
    string? Title,
    bool? Completed,
    DateTimeOffset? DueBefore,
    DateTimeOffset? DueAfter,
    int? Limit,
    int? Offset);
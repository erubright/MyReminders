namespace MyRemindersDb.Dtos;

public record ReminderResponse(long Id, string Title, string? Description, DateTime? DueAt, bool Completed, DateTime CreatedAt, DateTime UpdatedAt);

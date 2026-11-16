namespace MyRemindersApp.Dtos;

public record ReminderRequest(
    string Title, 
    string? Description, 
    DateTimeOffset? DueAt, 
    bool Completed
);

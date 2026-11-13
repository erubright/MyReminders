using System.ComponentModel.DataAnnotations;

namespace MyRemindersDb.Dtos;

public record ReminderRequest(
    [property: Required, StringLength(200)] string Title, 
    string? Description, 
    DateTimeOffset? DueAt, 
    bool Completed
);

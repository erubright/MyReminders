using System.Text.Json.Serialization;
using MyRemindersDb.Dtos;

namespace MyRemindersDb.Nats;

public record UpdateReminderMessage([property: JsonRequired] long Id, [property: JsonRequired] ReminderRequest Reminder);

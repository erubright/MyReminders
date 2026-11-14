using System.Text.Json.Serialization;

namespace MyRemindersDb.Nats;

public record class ReminderIdMessage([property: JsonRequired] long Id);

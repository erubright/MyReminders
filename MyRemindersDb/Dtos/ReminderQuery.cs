namespace MyRemindersDb.Dtos;

public record ReminderQuery(
    string? Title,
    bool? Completed,
    DateTimeOffset? DueBefore,
    DateTimeOffset? DueAfter,
    int? Limit,
    int? Offset)
{
    public const int DefaultLimit = 50;
    public const int MaxLimit = 200;

    /// <summary>Limit to apply: <see cref="DefaultLimit"/> when omitted, clamped to 1..<see cref="MaxLimit"/>.</summary>
    public int EffectiveLimit => Math.Clamp(Limit ?? DefaultLimit, 1, MaxLimit);

    /// <summary>Offset to apply: 0 when omitted, never negative.</summary>
    public int EffectiveOffset => Math.Max(Offset ?? 0, 0);
}

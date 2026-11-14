using MyRemindersDb.Dtos;

namespace MyRemindersDb.Tests;

public class ReminderQueryTests
{
    private static ReminderQuery Paging(int? limit = null, int? offset = null) =>
        new(Title: null, Completed: null, DueBefore: null, DueAfter: null, Limit: limit, Offset: offset);

    [Theory]
    [InlineData(null, ReminderQuery.DefaultLimit)]       // omitted -> default
    [InlineData(0, 1)]                                   // below minimum -> 1
    [InlineData(-5, 1)]                                  // negative -> 1
    [InlineData(25, 25)]                                 // in range -> unchanged
    [InlineData(ReminderQuery.MaxLimit, ReminderQuery.MaxLimit)]
    [InlineData(999, ReminderQuery.MaxLimit)]            // above maximum -> capped
    public void EffectiveLimit_AppliesDefaultAndBounds(int? limit, int expected) =>
        Assert.Equal(expected, Paging(limit: limit).EffectiveLimit);

    [Theory]
    [InlineData(null, 0)]                                // omitted -> 0
    [InlineData(-10, 0)]                                 // negative -> 0
    [InlineData(0, 0)]
    [InlineData(40, 40)]                                 // no upper bound
    public void EffectiveOffset_DefaultsToZeroAndIsNeverNegative(int? offset, int expected) =>
        Assert.Equal(expected, Paging(offset: offset).EffectiveOffset);
}

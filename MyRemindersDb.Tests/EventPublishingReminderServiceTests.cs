using MyRemindersDb.Dtos;
using MyRemindersDb.Events;
using MyRemindersDb.Services;
using NSubstitute;

namespace MyRemindersDb.Tests;

public class EventPublishingReminderServiceTests
{
    private readonly IReminderService _inner = Substitute.For<IReminderService>();
    private readonly IReminderEventPublisher _events = Substitute.For<IReminderEventPublisher>();
    private readonly EventPublishingReminderService _svc;

    private static readonly DateTime Now = DateTime.UtcNow;
    private static readonly ReminderRequest Request = new("Buy milk", null, null, false);
    private static readonly ReminderResponse Reminder = new(1, "Buy milk", null, null, false, Now, Now);

    public EventPublishingReminderServiceTests() =>
        _svc = new EventPublishingReminderService(_inner, _events);

    [Fact]
    public async Task CreateAsync_PublishesCreatedWithNewReminder()
    {
        _inner.CreateAsync(Request, Arg.Any<CancellationToken>()).Returns(Reminder);

        var result = await _svc.CreateAsync(Request);

        Assert.Same(Reminder, result);
        await _events.Received(1).PublishCreatedAsync(Reminder);
    }

    [Fact]
    public async Task UpdateAsync_WhenFound_PublishesUpdated()
    {
        _inner.UpdateAsync(1, Request, Arg.Any<CancellationToken>()).Returns(Reminder);

        var result = await _svc.UpdateAsync(1, Request);

        Assert.Same(Reminder, result);
        await _events.Received(1).PublishUpdatedAsync(Reminder);
    }

    [Fact]
    public async Task UpdateAsync_WhenMissing_PublishesNothing()
    {
        _inner.UpdateAsync(99, Request, Arg.Any<CancellationToken>()).Returns((ReminderResponse?)null);

        var result = await _svc.UpdateAsync(99, Request);

        Assert.Null(result);
        await _events.DidNotReceiveWithAnyArgs().PublishUpdatedAsync(default!);
    }

    [Fact]
    public async Task DeleteAsync_WhenFound_PublishesDeletedWithId()
    {
        _inner.DeleteAsync(1, Arg.Any<CancellationToken>()).Returns(true);

        Assert.True(await _svc.DeleteAsync(1));
        await _events.Received(1).PublishDeletedAsync(1);
    }

    [Fact]
    public async Task DeleteAsync_WhenMissing_PublishesNothing()
    {
        _inner.DeleteAsync(99, Arg.Any<CancellationToken>()).Returns(false);

        Assert.False(await _svc.DeleteAsync(99));
        await _events.DidNotReceiveWithAnyArgs().PublishDeletedAsync(default);
    }

    [Fact]
    public async Task Reads_PassThroughWithoutPublishing()
    {
        var query = new ReminderQuery(null, null, null, null, null, null);
        _inner.GetAsync(1, Arg.Any<CancellationToken>()).Returns(Reminder);
        _inner.ListAsync(query, Arg.Any<CancellationToken>()).Returns([Reminder]);

        Assert.Same(Reminder, await _svc.GetAsync(1));
        Assert.Single(await _svc.ListAsync(query));
        Assert.Empty(_events.ReceivedCalls());
    }
}
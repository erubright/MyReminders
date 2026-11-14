using Microsoft.AspNetCore.Http.HttpResults;
using MyRemindersDb.Dtos;
using MyRemindersDb.Endpoints;
using MyRemindersDb.Services;
using NSubstitute;

namespace MyRemindersDb.Tests;

public class ReminderEndpointsTests
{
    private readonly IReminderService _svc = Substitute.For<IReminderService>();

    [Fact]
    public async Task GetReminders_ReturnsOkWithServiceResults()
    {
        var now = DateTime.UtcNow;
        IReadOnlyList<ReminderResponse> reminders =
        [
            new(1, "Buy milk", null, now, false, now, now),
            new(2, "Pay rent", null, now.AddDays(1), true, now, now),
        ];
        var query = new ReminderQuery("milk", false, null, null, 10, 0);
        _svc.ListAsync(query, Arg.Any<CancellationToken>()).Returns(reminders);

        var result = await ReminderEndpoints.GetReminders(query, _svc, CancellationToken.None);

        var ok = Assert.IsType<Ok<IReadOnlyList<ReminderResponse>>>(result);
        Assert.Same(reminders, ok.Value);
        await _svc.Received(1).ListAsync(query, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetReminders_WhenNoMatches_ReturnsOkWithEmptyList()
    {
        var query = new ReminderQuery("nothing-matches", null, null, null, null, null);
        _svc.ListAsync(query, Arg.Any<CancellationToken>()).Returns([]);

        var result = await ReminderEndpoints.GetReminders(query, _svc, CancellationToken.None);

        var ok = Assert.IsType<Ok<IReadOnlyList<ReminderResponse>>>(result);
        Assert.Empty(ok.Value!);
    }

    [Fact]
    public async Task GetReminderById_WhenFound_ReturnsOkWithReminder()
    {
        var now = DateTime.UtcNow;
        var dto = new ReminderResponse(1, "Buy milk", null, null, false, now, now);
        _svc.GetAsync(1, Arg.Any<CancellationToken>()).Returns(dto);

        var result = await ReminderEndpoints.GetReminderById(1, _svc, CancellationToken.None);

        var ok = Assert.IsType<Ok<ReminderResponse>>(result);
        Assert.Equal(dto, ok.Value);
    }

    [Fact]
    public async Task GetReminderById_WhenMissing_ReturnsNotFound()
    {
        _svc.GetAsync(99, Arg.Any<CancellationToken>()).Returns((ReminderResponse?)null);

        var result = await ReminderEndpoints.GetReminderById(99, _svc, CancellationToken.None);

        Assert.IsType<NotFound>(result);
    }

    [Fact]
    public async Task CreateReminder_ReturnsCreatedWithReminder()
    {
        var now = DateTime.UtcNow;
        var dto = new ReminderResponse(1, "reminder_1", "Description for reminder_1", now, false, now, now);
        var request = new ReminderRequest("reminder_1", "Description for reminder_1", now, false);
        _svc.CreateAsync(request, Arg.Any<CancellationToken>()).Returns(dto);

        var result = await ReminderEndpoints.CreateReminder(request, _svc, CancellationToken.None);
        var created = Assert.IsType<Created<ReminderResponse>>(result);
        Assert.Equal(dto, created.Value);
        Assert.Equal("/reminders/1", created.Location);
    }

    [Fact]
    public async Task UpdateReminder_WhenFound_ReturnsOkWithUpdatedReminder()
    {
        var now = DateTime.UtcNow;
        var dto = new ReminderResponse(1, "reminder_1", "Description for reminder_1", now, false, now, now);
        var request = new ReminderRequest("reminder_1", "Description for reminder_1", now, false);
        _svc.UpdateAsync(1, request, Arg.Any<CancellationToken>()).Returns(dto);

        var result = await ReminderEndpoints.UpdateReminder(1, request, _svc, CancellationToken.None);

        var ok = Assert.IsType<Ok<ReminderResponse>>(result);
        Assert.Equal(dto, ok.Value);
    }

    [Fact]
    public async Task UpdateReminder_WhenMissing_ReturnsNotFound()
    {
        var request = new ReminderRequest("reminder_1", "Description for reminder_1", null, false);
        _svc.UpdateAsync(99, request, Arg.Any<CancellationToken>()).Returns((ReminderResponse?)null);

        var result = await ReminderEndpoints.UpdateReminder(99, request, _svc, CancellationToken.None);

        Assert.IsType<NotFound>(result);
    }

    [Fact]
    public async Task DeleteReminder_WhenFound_ReturnsNoContent()
    {
        _svc.DeleteAsync(1, Arg.Any<CancellationToken>()).Returns(true);

        var result = await ReminderEndpoints.DeleteReminder(1, _svc, CancellationToken.None);

        Assert.IsType<NoContent>(result);
    }

    [Fact]
    public async Task DeleteReminder_WhenMissing_ReturnsNotFound()
    {
        _svc.DeleteAsync(99, Arg.Any<CancellationToken>()).Returns(false);

        var result = await ReminderEndpoints.DeleteReminder(99, _svc, CancellationToken.None);

        Assert.IsType<NotFound>(result);
    }
}

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using MyRemindersApp.Clients;
using MyRemindersApp.Dtos;
using MyRemindersApp.Endpoints;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace MyRemindersApp.Tests;

public class RemindersApiEndpointsTests
{
    private readonly IRemindersApi _api = Substitute.For<IRemindersApi>();

    private static readonly DateTime Now = DateTime.UtcNow;
    private static readonly ReminderResponse Reminder = new(1, "Buy milk", null, null, false, Now, Now);
    private static readonly ReminderRequest Request = new("Buy milk", null, null, false);

    private static ReminderValidationException TitleRequired() =>
        new(new Dictionary<string, string[]> { ["Title"] = ["The Title field is required."] });

    [Fact]
    public async Task GetReminders_ReturnsOkWithList()
    {
        var query = new ReminderQuery("milk", null, null, null, null, null);
        IReadOnlyList<ReminderResponse> reminders = [Reminder];
        _api.ListAsync(query, Arg.Any<CancellationToken>()).Returns(reminders);

        var result = await RemindersApiEndpoints.GetReminders(query, _api, CancellationToken.None);

        var ok = Assert.IsType<Ok<IReadOnlyList<ReminderResponse>>>(result);
        Assert.Same(reminders, ok.Value);
    }

    [Fact]
    public async Task GetReminderById_WhenFound_ReturnsOk()
    {
        _api.GetAsync(1, Arg.Any<CancellationToken>()).Returns(Reminder);

        var result = await RemindersApiEndpoints.GetReminderById(1, _api, CancellationToken.None);

        Assert.Equal(Reminder, Assert.IsType<Ok<ReminderResponse>>(result).Value);
    }

    [Fact]
    public async Task GetReminderById_WhenMissing_ReturnsNotFound()
    {
        _api.GetAsync(99, Arg.Any<CancellationToken>()).Returns((ReminderResponse?)null);

        var result = await RemindersApiEndpoints.GetReminderById(99, _api, CancellationToken.None);

        Assert.IsType<NotFound>(result);
    }

    [Fact]
    public async Task CreateReminder_ReturnsCreatedAtAppUrl()
    {
        _api.CreateAsync(Request, Arg.Any<CancellationToken>()).Returns(Reminder);

        var result = await RemindersApiEndpoints.CreateReminder(Request, _api, CancellationToken.None);

        var created = Assert.IsType<Created<ReminderResponse>>(result);
        Assert.Equal("/api/reminders/1", created.Location);
        Assert.Equal(Reminder, created.Value);
    }

    [Fact]
    public async Task CreateReminder_WhenInvalid_ReturnsValidationProblem()
    {
        _api.CreateAsync(Request, Arg.Any<CancellationToken>()).Throws(TitleRequired());

        var result = await RemindersApiEndpoints.CreateReminder(Request, _api, CancellationToken.None);

        AssertTitleRequired(result);
    }

    [Fact]
    public async Task UpdateReminder_WhenFound_ReturnsOk()
    {
        _api.UpdateAsync(1, Request, Arg.Any<CancellationToken>()).Returns(Reminder);

        var result = await RemindersApiEndpoints.UpdateReminder(1, Request, _api, CancellationToken.None);

        Assert.Equal(Reminder, Assert.IsType<Ok<ReminderResponse>>(result).Value);
    }

    [Fact]
    public async Task UpdateReminder_WhenMissing_ReturnsNotFound()
    {
        _api.UpdateAsync(99, Request, Arg.Any<CancellationToken>()).Returns((ReminderResponse?)null);

        var result = await RemindersApiEndpoints.UpdateReminder(99, Request, _api, CancellationToken.None);

        Assert.IsType<NotFound>(result);
    }

    [Fact]
    public async Task UpdateReminder_WhenInvalid_ReturnsValidationProblem()
    {
        _api.UpdateAsync(1, Request, Arg.Any<CancellationToken>()).Throws(TitleRequired());

        var result = await RemindersApiEndpoints.UpdateReminder(1, Request, _api, CancellationToken.None);

        AssertTitleRequired(result);
    }

    [Theory]
    [InlineData(true, typeof(NoContent))]
    [InlineData(false, typeof(NotFound))]
    public async Task DeleteReminder_MapsResult(bool deleted, Type expected)
    {
        _api.DeleteAsync(1, Arg.Any<CancellationToken>()).Returns(deleted);

        var result = await RemindersApiEndpoints.DeleteReminder(1, _api, CancellationToken.None);

        Assert.IsType(expected, result);
    }

    private static void AssertTitleRequired(IResult result)
    {
        var problem = Assert.IsType<ProblemHttpResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
        var details = Assert.IsType<HttpValidationProblemDetails>(problem.ProblemDetails);
        Assert.Equal(["The Title field is required."], details.Errors["Title"]);
    }
}
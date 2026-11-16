using System.Net;
using Microsoft.AspNetCore.Http;
using MyRemindersApp.Clients;
using MyRemindersApp.Dtos;

namespace MyRemindersApp.Tests;

public class RemindersApiClientTests
{
    private static readonly DateTime Now = DateTime.UtcNow;
    private static readonly ReminderResponse Reminder = new(1, "Buy milk", null, null, false, Now, Now);
    private static readonly ReminderRequest Request = new("Buy milk", null, null, false);

    private static readonly HttpValidationProblemDetails TitleRequired =
        new(new Dictionary<string, string[]> { ["Title"] = ["The Title field is required."] });

    private static (RemindersApiClient Client, StubHttpHandler Handler) Create(HttpStatusCode status, object? body = null)
    {
        var handler = new StubHttpHandler(status, body);
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://db/") };
        return (new RemindersApiClient(http), handler);
    }

    [Fact]
    public async Task ListAsync_SendsGetWithFiltersAndReturnsReminders()
    {
        var (client, handler) = Create(HttpStatusCode.OK, new[] { Reminder });

        var result = await client.ListAsync(new ReminderQuery("milk", false, null, null, 10, null));

        Assert.Equal(HttpMethod.Get, handler.Request!.Method);
        Assert.Equal("http://db/reminders?title=milk&completed=false&limit=10", handler.Request.RequestUri!.ToString());
        Assert.Equal(Reminder, Assert.Single(result));
    }

    [Fact]
    public void ListUrl_WithNoFilters_HasNoQueryString() =>
        Assert.Equal("reminders", RemindersApiClient.ListUrl(new ReminderQuery(null, null, null, null, null, null)));

    [Fact]
    public void ListUrl_EncodesDates()
    {
        var due = new DateTimeOffset(2026, 11, 20, 17, 0, 0, TimeSpan.Zero);

        var url = RemindersApiClient.ListUrl(new ReminderQuery(null, null, due, null, null, null));

        Assert.Equal("reminders?dueBefore=2026-11-20T17%3A00%3A00.0000000%2B00%3A00", url);
    }

    [Fact]
    public async Task GetAsync_WhenFound_ReturnsReminder()
    {
        var (client, handler) = Create(HttpStatusCode.OK, Reminder);

        Assert.Equal(Reminder, await client.GetAsync(1));
        Assert.Equal("http://db/reminders/1", handler.Request!.RequestUri!.ToString());
    }

    [Fact]
    public async Task GetAsync_WhenNotFound_ReturnsNull()
    {
        var (client, _) = Create(HttpStatusCode.NotFound);

        Assert.Null(await client.GetAsync(99));
    }

    [Fact]
    public async Task CreateAsync_PostsCamelCaseJson()
    {
        var (client, handler) = Create(HttpStatusCode.Created, Reminder);

        var result = await client.CreateAsync(Request);

        Assert.Equal(Reminder, result);
        Assert.Equal(HttpMethod.Post, handler.Request!.Method);
        Assert.Equal("http://db/reminders", handler.Request.RequestUri!.ToString());
        Assert.Contains("\"title\":\"Buy milk\"", handler.RequestBody);
    }

    [Fact]
    public async Task CreateAsync_WhenBadRequest_ThrowsWithFieldErrors()
    {
        var (client, _) = Create(HttpStatusCode.BadRequest, TitleRequired);

        var ex = await Assert.ThrowsAsync<ReminderValidationException>(() => client.CreateAsync(Request));

        Assert.Equal(["The Title field is required."], ex.Errors["Title"]);
    }

    [Fact]
    public async Task UpdateAsync_SendsPutToReminderUrl()
    {
        var (client, handler) = Create(HttpStatusCode.OK, Reminder);

        Assert.Equal(Reminder, await client.UpdateAsync(1, Request));
        Assert.Equal(HttpMethod.Put, handler.Request!.Method);
        Assert.Equal("http://db/reminders/1", handler.Request.RequestUri!.ToString());
    }

    [Fact]
    public async Task UpdateAsync_WhenNotFound_ReturnsNull()
    {
        var (client, _) = Create(HttpStatusCode.NotFound);

        Assert.Null(await client.UpdateAsync(99, Request));
    }

    [Fact]
    public async Task UpdateAsync_WhenBadRequest_ThrowsWithFieldErrors()
    {
        var (client, _) = Create(HttpStatusCode.BadRequest, TitleRequired);

        var ex = await Assert.ThrowsAsync<ReminderValidationException>(() => client.UpdateAsync(1, Request));

        Assert.True(ex.Errors.ContainsKey("Title"));
    }

    [Fact]
    public async Task DeleteAsync_SendsDeleteAndReturnsTrue()
    {
        var (client, handler) = Create(HttpStatusCode.NoContent);

        Assert.True(await client.DeleteAsync(1));
        Assert.Equal(HttpMethod.Delete, handler.Request!.Method);
        Assert.Equal("http://db/reminders/1", handler.Request.RequestUri!.ToString());
    }

    [Fact]
    public async Task DeleteAsync_WhenNotFound_ReturnsFalse()
    {
        var (client, _) = Create(HttpStatusCode.NotFound);

        Assert.False(await client.DeleteAsync(99));
    }

    [Fact]
    public async Task UnexpectedStatus_Throws()
    {
        var (client, _) = Create(HttpStatusCode.InternalServerError);

        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync(1));
    }
}
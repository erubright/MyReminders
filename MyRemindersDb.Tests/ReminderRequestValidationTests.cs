using System.ComponentModel.DataAnnotations;
using MyRemindersDb.Dtos;

namespace MyRemindersDb.Tests;

public class ReminderRequestValidationTests
{
    private static List<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void ValidRequest_HasNoErrors()
    {
        var request = new ReminderRequest(Title: "reminder_1", Description: null, DueAt: null, Completed: false);

        Assert.Empty(Validate(request));
    }

    [Fact]
    public void NullTitle_FailsRequired()
    {
        var request = new ReminderRequest(Title: null!, Description: null, DueAt: null, Completed: false);

        var error = Assert.Single(Validate(request));
        Assert.Contains(nameof(ReminderRequest.Title), error.MemberNames);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyOrWhitespaceTitle_FailsRequired(string title)
    {
        var request = new ReminderRequest(Title: title, Description: null, DueAt: null, Completed: false);

        Assert.Single(Validate(request));
    }

    [Fact]
    public void TitleOver200Chars_FailsStringLength()
    {
        var request = new ReminderRequest(Title: new string('x', 201), Description: null, DueAt: null, Completed: false);

        var error = Assert.Single(Validate(request));
        Assert.Contains(nameof(ReminderRequest.Title), error.MemberNames);
    }

    [Fact]
    public void TitleExactly200Chars_IsValid()
    {
        var request = new ReminderRequest(Title: new string('x', 200), Description: null, DueAt: null, Completed: false);

        Assert.Empty(Validate(request));
    }
}
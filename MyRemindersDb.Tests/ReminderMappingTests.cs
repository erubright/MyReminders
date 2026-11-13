using MyRemindersDb.Scaffolded;
using Microsoft.EntityFrameworkCore;


namespace MyRemindersDb.Tests;

public class ReminderMappingTests
{
    [Fact]
    public void Entity_ShouldMapToRemindersTable()
    {
        var options = new DbContextOptionsBuilder<ScaffoldedContext>()
            .UseNpgsql("Host=unused;Database=unused")
            .Options;

        using var db = new ScaffoldedContext(options);

        var entityType = db.Model.FindEntityType(typeof(Reminder));

        Assert.NotNull(entityType);
        Assert.Equal("reminders", entityType.GetTableName());
    }
}

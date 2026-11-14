using System.ComponentModel.DataAnnotations;
using MyRemindersDb.Dtos;
using MyRemindersDb.Services;
using NATS.Client.Core;
using NATS.Client.Services;
using NATS.Net;

namespace MyRemindersDb.Nats;

public class RemindersNatsService(
    INatsConnection nats,
    IServiceScopeFactory scopeFactory,
    ILogger<RemindersNatsService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var server = await nats.CreateServicesContext()
            .AddServiceAsync(new NatsSvcConfig("reminders", "1.0.0") { Description = "Reminder CRUD over NATS request/reply" }, stoppingToken);
        var group = await server.AddGroupAsync("reminders.svc", cancellationToken: stoppingToken);

        await group.AddEndpointAsync<ReminderQuery>(HandleList, name: "list", cancellationToken: stoppingToken);
        await group.AddEndpointAsync<ReminderIdMessage>(HandleGet, name: "get", cancellationToken: stoppingToken);
        await group.AddEndpointAsync<ReminderIdMessage>(HandleDelete, name: "delete", cancellationToken: stoppingToken);
        await group.AddEndpointAsync<ReminderRequest>(HandleCreate, name: "create", cancellationToken: stoppingToken);
        await group.AddEndpointAsync<UpdateReminderMessage>(HandleUpdate, name: "update", cancellationToken: stoppingToken);

        logger.LogInformation("RemindersNatsService has started.");
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    private async ValueTask HandleList(NatsSvcMsg<ReminderQuery> msg)
    {
        if (await RejectIfInvalid(msg, allowEmpty: true)) return;
        var query = msg.Data ?? new ReminderQuery(null, null, null, null, null, null);
        await using var scope = scopeFactory.CreateAsyncScope();
        var svc = scope.ServiceProvider.GetRequiredService<IReminderService>();
        var results = await svc.ListAsync(query);
        await msg.ReplyAsync(results);
    }

    private async ValueTask HandleGet(NatsSvcMsg<ReminderIdMessage> msg)
    {
        if (await RejectIfInvalid(msg)) return;
        var data = msg.Data!;
        await using var scope = scopeFactory.CreateAsyncScope();
        var svc = scope.ServiceProvider.GetRequiredService<IReminderService>();
        var reminder = await svc.GetAsync(data.Id);
        if (reminder is null)
        {
            await msg.ReplyErrorAsync(404, $"Reminder {data.Id} not found");
        }
        else
        {
            await msg.ReplyAsync(reminder);
        }
    }

    private async ValueTask HandleDelete(NatsSvcMsg<ReminderIdMessage> msg)
    {
        if (await RejectIfInvalid(msg)) return;
        var data = msg.Data!;
        await using var scope = scopeFactory.CreateAsyncScope();
        var svc = scope.ServiceProvider.GetRequiredService<IReminderService>();
        var deleted = await svc.DeleteAsync(data.Id);
        if (!deleted)
        {
            await msg.ReplyErrorAsync(404, $"Reminder {data.Id} not found");
        }
        else
        {
            await msg.ReplyAsync();
        }
    }

    private async ValueTask HandleCreate(NatsSvcMsg<ReminderRequest> msg)
    {
        if (await RejectIfInvalid(msg)) return;
        var data = msg.Data!;
        if (!TryValidate(data, out var errors))
        {
            await msg.ReplyErrorAsync(400, "Validation failed", errors);            
            return;
        } 
        await using var scope = scopeFactory.CreateAsyncScope();
        var svc = scope.ServiceProvider.GetRequiredService<IReminderService>();
        var reminder = await svc.CreateAsync(data);
        await msg.ReplyAsync(reminder);
    }

    private async ValueTask HandleUpdate(NatsSvcMsg<UpdateReminderMessage> msg)
    {
        if (await RejectIfInvalid(msg)) return;
        var data = msg.Data!;
        
        if (data.Reminder is null)
        {
            await msg.ReplyErrorAsync(400, "Reminder is required");            
            return;
        }
        if (!TryValidate(data.Reminder, out var errors))
        {
            await msg.ReplyErrorAsync(400, "Validation failed", errors);            
            return;
        }
         
        await using var scope = scopeFactory.CreateAsyncScope();
        var svc = scope.ServiceProvider.GetRequiredService<IReminderService>();
        var reminder = await svc.UpdateAsync(data.Id, data.Reminder);
        if (reminder is null)
        {
            await msg.ReplyErrorAsync(404, $"Reminder {data.Id} not found");
        }
        else
        {
            await msg.ReplyAsync(reminder);
        }
    }

    private async ValueTask<bool> RejectIfInvalid<T>(NatsSvcMsg<T> msg, bool allowEmpty = false)
    {
        if (msg.Exception is not null)
        {
            logger.LogWarning(msg.Exception, "Invalid {Subject} request", msg.Subject);
            await msg.ReplyErrorAsync(400, $"Invalid request body: {msg.Exception.InnerException?.Message}");
            return true;
        }

        if (msg.Data is null && !allowEmpty)
        {
            logger.LogWarning("Empty {Subject} request", msg.Subject);
            await msg.ReplyErrorAsync(400, "Invalid request: Request body is required");
            return true;
        }

        return false;
    }
    
    public static bool TryValidate(object model, out Dictionary<string, string[]> errors)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        errors = results
            .SelectMany(r => r.MemberNames.DefaultIfEmpty(""),
                (r, member) => (Member: member, Message: r.ErrorMessage ?? "Invalid value"))
            .GroupBy(x => x.Member)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Message).ToArray());
        return errors.Count == 0;
    }

}

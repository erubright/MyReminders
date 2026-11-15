using Microsoft.EntityFrameworkCore;
using MyRemindersDb.Actuator;
using MyRemindersDb.Scaffolded;
using MyRemindersDb.Endpoints;
using MyRemindersDb.Services;
using MyRemindersDb.Nats;
using MyRemindersDb.Events;
using NATS.Extensions.Microsoft.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("RemindersDb")
    ?? throw new InvalidOperationException("Connection string 'RemindersDb' not found.");
var natsUrl = builder.Configuration["Nats:Url"]
    ?? throw new InvalidOperationException("Config 'Nats:Url' not found.");

builder.Services.AddDbContext<ScaffoldedContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddValidation();
builder.Services.AddActuator();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddSingleton<IReminderEventPublisher, NatsReminderEventPublisher>();
builder.Services.AddScoped<ReminderService>();
builder.Services.AddScoped<IReminderService>(sp => new EventPublishingReminderService(
    sp.GetRequiredService<ReminderService>(),
    sp.GetRequiredService<IReminderEventPublisher>()));

builder.Services.AddNatsClient(nats => nats.ConfigureOptions(opts => opts.Configure(o =>
    o.Opts = o.Opts with { Url = natsUrl, Name = "MyRemindersDb", SerializerRegistry = new WebJsonRegistry() })));
builder.Services.AddHostedService<RemindersNatsService>();

var app = builder.Build();
// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
app.MapActuator();
app.MapReminderEndpoints();
app.Run();

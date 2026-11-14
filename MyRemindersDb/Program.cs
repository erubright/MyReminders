using Microsoft.EntityFrameworkCore;
using MyRemindersDb.Actuator;
using MyRemindersDb.Scaffolded;
using MyRemindersDb.Endpoints;
using MyRemindersDb.Services;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("RemindersDb")
    ?? throw new InvalidOperationException("Connection string 'RemindersDb' not found.");

builder.Services.AddDbContext<ScaffoldedContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddValidation();
builder.Services.AddActuator();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddScoped<IReminderService, ReminderService>();

var app = builder.Build();
// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
app.MapActuator();
app.MapReminderEndpoints();
app.Run();

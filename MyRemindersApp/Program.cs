using MyRemindersApp.Clients;
using MyRemindersApp.Endpoints;
using MyRemindersApp.Actuator;

var builder = WebApplication.CreateBuilder(args);
var remindersApiUrl = builder.Configuration["RemindersApi:BaseUrl"]
    ?? throw new InvalidOperationException("Config 'RemindersApi:BaseUrl' not found.");

builder.Services.AddHttpClient<IRemindersApi, RemindersApiClient>(client =>
    client.BaseAddress = new Uri(remindersApiUrl));
builder.Services.AddActuator(remindersApiUrl);

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapActuator();
app.MapRemindersApi();

app.Run();

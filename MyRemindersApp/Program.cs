using MyRemindersApp.Clients;
using MyRemindersApp.Endpoints;

var builder = WebApplication.CreateBuilder(args);
var remindersApiUrl = builder.Configuration["RemindersApi:BaseUrl"]
    ?? throw new InvalidOperationException("Config 'RemindersApi:BaseUrl' not found.");

builder.Services.AddHttpClient<IRemindersApi, RemindersApiClient>(client =>
    client.BaseAddress = new Uri(remindersApiUrl));

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapRemindersApi();

app.Run();

using MyRemindersDb.Actuator;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddActuator();
builder.Services.AddOpenApi();


var app = builder.Build();
// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
app.MapActuator();
app.Run();

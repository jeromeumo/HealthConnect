using PatientAdministration.Services;
using PatientAdministration.Data;
using PatientAdministration.Services;
var builder = WebApplication.CreateBuilder(args);


// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddSingleton<SqlConnectionFactory>();
builder.Services.AddSingleton<SqlRegistrationRepository>();
builder.Services.AddSingleton<SqlDeliveryRepository>();
builder.Services.AddSingleton<Hl7MessageService>();
builder.Services.AddSingleton<PatientService>();
builder.Services.AddSingleton<MllpClient>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();

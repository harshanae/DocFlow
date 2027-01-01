using DocFlow.API.Auth;
using DocFlow.Domain.Abstractions;
using DocFlow.Infrastructure.Messaging;
using DocFlow.Infrastructure.Outbox;
using DocFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.AddServiceDefaults();

builder.Services.AddDocFlowAuth(builder.Configuration, builder.Environment);
builder.Services.AddDbContext<DocFlowDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("docflow-db")));

builder.EnrichNpgsqlDbContext<DocFlowDbContext>();
builder.AddAzureBlobServiceClient("blobs");
builder.AddRabbitMQClient("rabbitmq");
builder.Services.AddSingleton<IMessageBus, RabbitMqMessageBus>();
builder.Services.AddHostedService<OutboxRelay>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<DocFlowDbContext>();
    await db.Database.EnsureCreatedAsync();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseMiddleware<TenantResolutionMiddleware>();
app.UseAuthorization();

app.MapControllers();

app.MapDefaultEndpoints();

app.Run();

public partial class Program { }

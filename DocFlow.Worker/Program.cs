using DocFlow.Domain.Abstractions;
using DocFlow.Infrastructure.Extraction;
using DocFlow.Infrastructure.Persistence;
using DocFlow_Worker;
using DocFlow_Worker.Tenant;
using Microsoft.EntityFrameworkCore;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<Worker>();

builder.Services.AddScoped<WorkerTenantContext>();
builder.Services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<WorkerTenantContext>());

builder.Services.AddDbContext<DocFlowDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("docflow-db")));

builder.EnrichNpgsqlDbContext<DocFlowDbContext>();
builder.AddAzureBlobServiceClient("blobs");
builder.AddRabbitMQClient("rabbitmq");

builder.Services.AddScoped<IExtractor, MockExtractor>();

builder.AddServiceDefaults();

var host = builder.Build();
host.Run();

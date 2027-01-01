using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Testcontainers.Azurite;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace DocFlow.IntegrationTests;

/// <summary>
/// Shared Testcontainers fixture booting real PostgreSQL, RabbitMQ, and Azurite
/// containers once per test collection, wired into WebApplicationFactory&lt;Program&gt;.
/// </summary>
public sealed class DocFlowTestFixture : IAsyncLifetime
{
    public PostgreSqlContainer Postgres { get; } = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("docflow-db")
        .WithUsername("postgres")
        .WithPassword("postgres")
        .Build();

    public RabbitMqContainer RabbitMq { get; } = new RabbitMqBuilder("rabbitmq:4.4-management")
        .Build();

    public AzuriteContainer Azurite { get; } = new AzuriteBuilder("mcr.microsoft.com/azure-storage/azurite:3.37.0")
        .Build();

    public TestJwtFactory JwtFactory { get; } = new();

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(
            Postgres.StartAsync(),
            RabbitMq.StartAsync(),
            Azurite.StartAsync());

        Factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");

                // override what aspire provides with the above configured test container config
                builder.UseSetting("ConnectionStrings:docflow-db", Postgres.GetConnectionString());
                builder.UseSetting("ConnectionStrings:rabbitmq", RabbitMq.GetConnectionString());
                builder.UseSetting("ConnectionStrings:blobs", Azurite.GetConnectionString());
                builder.UseSetting("Auth:Authority", TestJwtFactory.Issuer);

                builder.ConfigureTestServices(services =>
                {
                    services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
                    {
                        options.Authority = null;
                        options.RequireHttpsMetadata = false;
                        options.TokenValidationParameters.ValidIssuer = TestJwtFactory.Issuer;
                        options.TokenValidationParameters.IssuerSigningKey = JwtFactory.SigningKey;
                    });
                });
            });

        // Trigger host startup so EnsureCreatedAsync runs before tests query DB directly.
        _ = Factory.CreateClient();
    }

    public HttpClient CreateAuthorizedClient(
        string? tenantId = "tenant-a",
        string scopes = "documents:read documents:write",
        string[]? roles = null,
        string audience = TestJwtFactory.DefaultAudience,
        bool expired = false)
    {
        var client = Factory.CreateClient();
        var token = JwtFactory.CreateToken(tenantId, scopes, roles, audience, expired);
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public async Task DisposeAsync()
    {
        await Factory.DisposeAsync();
        JwtFactory.Dispose();
        await Task.WhenAll(
            Postgres.DisposeAsync().AsTask(),
            RabbitMq.DisposeAsync().AsTask(),
            Azurite.DisposeAsync().AsTask());
    }
}

[CollectionDefinition(Name)]
public sealed class DocFlowTestCollection : ICollectionFixture<DocFlowTestFixture>
{
    public const string Name = "DocFlow";
}

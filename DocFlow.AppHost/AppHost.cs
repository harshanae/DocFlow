var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres")
    .WithDataVolume()
    .WithPgAdmin();

var db = postgres.AddDatabase("docflow-db");

var rabbitmq = builder.AddRabbitMQ("rabbitmq")
    .WithDataVolume()
    .WithManagementPlugin();

var storage = builder.AddAzureStorage("storage")
    .RunAsEmulator(azurite =>
    {
        azurite.WithDataVolume();
    });

var blobs = storage.AddBlobs("blobs");

var keycloak = builder.AddDockerfile("keycloak", "../keycloak")
    .WithHttpEndpoint(port: 8080, targetPort: 8080, name: "http")
    .WithHttpEndpoint(targetPort: 9000, name: "management")
    .WithHttpHealthCheck("/health/ready", endpointName: "management")
    .WithEnvironment("KC_BOOTSTRAP_ADMIN_USERNAME", "admin")
    .WithEnvironment("KC_BOOTSTRAP_ADMIN_PASSWORD", "admin")
    .WithEnvironment("KC_HTTP_ENABLED", "true")
    .WithEnvironment("KC_HOSTNAME_STRICT", "false")
    .WithVolume("keycloak-data", "/opt/keycloak/data");

builder.AddDotnetProject("docflow-api", "../DocFlow.API/DocFlow.API.csproj")
    .WithReference(db)
    .WithReference(rabbitmq)
    .WithReference(blobs)
    .WaitFor(db)
    .WaitFor(rabbitmq)
    .WaitFor(blobs);
    
builder.AddDotnetProject("docflow-worker", "../DocFlow.Worker/DocFlow.Worker.csproj")
    .WithReference(db)
    .WithReference(rabbitmq)
    .WithReference(blobs)
    .WaitFor(db)
    .WaitFor(rabbitmq)
    .WaitFor(blobs);

builder.Build().Run();

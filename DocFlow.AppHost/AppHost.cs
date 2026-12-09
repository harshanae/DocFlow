var builder = DistributedApplication.CreateBuilder(args);

var env = LoadEnvFile(Path.Combine(builder.AppHostDirectory, "..", ".env"));
string EnvOrDefault(string key, string fallback) =>
    env.TryGetValue(key, out var val) && !string.IsNullOrWhiteSpace(val) ? val : fallback;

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
    .WithEnvironment("KC_BOOTSTRAP_ADMIN_USERNAME", EnvOrDefault("KC_BOOTSTRAP_ADMIN_USERNAME", "admin"))
    .WithEnvironment("KC_BOOTSTRAP_ADMIN_PASSWORD", EnvOrDefault("KC_BOOTSTRAP_ADMIN_PASSWORD", "admin"))
    .WithEnvironment("KC_HTTP_ENABLED", "true")
    .WithEnvironment("KC_HOSTNAME_STRICT", "false")
    .WithEnvironment("DOCFLOW_M2M_A_SECRET", EnvOrDefault("DOCFLOW_M2M_A_SECRET", "dev-only-m2m-a-secret"))
    .WithEnvironment("DOCFLOW_M2M_B_SECRET", EnvOrDefault("DOCFLOW_M2M_B_SECRET", "dev-only-m2m-b-secret"))
    .WithEnvironment("DOCFLOW_DEV_USER_PASSWORD", EnvOrDefault("DOCFLOW_DEV_USER_PASSWORD", "Password123!"))
    .WithBindMount("../keycloak/realm-export.json", "/opt/keycloak/data/import/realm-export.json", isReadOnly: true)
    .WithArgs("start-dev", "--import-realm")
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

static Dictionary<string, string> LoadEnvFile(string path)
{
    var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    if (!File.Exists(path)) return result;

    foreach (var rawLine in File.ReadAllLines(path))
    {
        var line = rawLine.Trim();
        if (string.IsNullOrEmpty(line) || line.StartsWith('#')) continue;

        var idx = line.IndexOf('=');
        if (idx <= 0) continue;

        var key = line[..idx].Trim();
        var value = line[(idx + 1)..].Trim().Trim('"');
        result[key] = value;
    }

    return result;
}

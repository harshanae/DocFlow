var builder = DistributedApplication.CreateBuilder(args);

var keycloak = builder.AddDockerfile("keycloak", "../keycloak")
    .WithHttpEndpoint(port: 8080, targetPort: 8080, name: "http")
    .WithHttpEndpoint(targetPort: 9000, name: "management")
    .WithHttpHealthCheck("/health/ready", endpointName: "management")
    .WithEnvironment("KC_BOOTSTRAP_ADMIN_USERNAME", "admin")
    .WithEnvironment("KC_BOOTSTRAP_ADMIN_PASSWORD", "admin")
    .WithEnvironment("KC_HTTP_ENABLED", "true")
    .WithEnvironment("KC_HOSTNAME_STRICT", "false")
    .WithVolume("keycloak-data", "/opt/keycloak/data");

builder.AddProject<Projects.DocFlow,Worker>("docflow,worker");

builder.Build().Run();

using System.Collections;
using Aspire.Hosting.Docker.Resources.ServiceNodes;
using Aspire.Hosting.Dotnet;
// using Aspire.Hosting.Docker;

IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder(args);

// Storage path inside the Docker containers. Only used when publishing.
const string containerStorageRoot = "/var/lib/pirateforge";


// string webPort = Environment.GetEnvironmentVariable("Parameters__web_port") ?? "8080";
// string apiPort = Environment.GetEnvironmentVariable("Parameters__api_port") ?? "8080";
// string configuredStorageRoot = Environment.GetEnvironmentVariable("Parameters__storage_root") ?? Path.GetFullPath(
//     Path.Combine(builder.AppHostDirectory, "..", ".pirateforge"));
// string allowedHosts = Environment.GetEnvironmentVariable("Parameters__allowed_hosts") ?? "*";
// string bootstrapAdminEmail = Environment.GetEnvironmentVariable("Parameters__bootstrap_admin_email") ?? "";
// string bootstrapAdminDisplayName = Environment.GetEnvironmentVariable("Parameters__bootstrap_admin_display_name") ?? "";
// string bootstrapAdminPassword = Environment.GetEnvironmentVariable("Parameters__bootstrap_admin_password") ?? "";


string webPort = builder.Configuration["PirateForge__web_port"] ?? "8080";
string apiPort = builder.Configuration["PirateForge__api_port"] ?? "8080";
string configuredStorageRoot = builder.Configuration["PirateForge__storage_root"] ?? Path.GetFullPath(
    Path.Combine(builder.AppHostDirectory, "..", ".pirateforge"));
string allowedHosts = builder.Configuration["PirateForge__allowed_hosts"] ?? "*";
string bootstrapAdminEmail = builder.Configuration["PirateForge__BootstrapAdmin__Email"] ?? "";
string bootstrapAdminDisplayName = builder.Configuration["PirateForge__BootstrapAdmin__DisplayName"] ?? "";
string bootstrapAdminPassword = builder.Configuration["PirateForge__BootstrapAdmin__Password"] ?? "";

IResourceBuilder<DotnetProjectResource> migrationWorker = builder.AddDotnetProject("migrationworker", "../PirateForgeGitServer.Worker")
    .WithEnvironment("PirateForge__Bootstrap_Admin_Email", bootstrapAdminEmail)
    .WithEnvironment("PirateForge__Bootstrap_Admin_Display_Name", bootstrapAdminDisplayName)
    .WithEnvironment("PirateForge__Storage__RootPath", configuredStorageRoot);
    // .WithEndpointsInEnvironment(endpoint => endpoint.UriScheme == "http");

IResourceBuilder<DotnetProjectResource> apiService = builder.AddDotnetProject("apiservice", "../PirateForgeGitServer.ApiService")
    .WithEnvironment("PirateForge__Storage__RootPath", configuredStorageRoot)
    .WithEnvironment("PirateForge__Api_Port", apiPort)
    .WithEnvironment("PirateForge__Allowed_Hosts", allowedHosts)
    .WithEnvironment("PirateForge__Bootstrap_Admin_Email", bootstrapAdminEmail)
    .WithEnvironment("PirateForge__Bootstrap_Admin_Display_Name", bootstrapAdminDisplayName)
    // .WithEndpointsInEnvironment(endpoint => endpoint.UriScheme == "http")
    .WithHttpHealthCheck("/health", endpointName: "http")
    .WaitFor(migrationWorker);

IResourceBuilder<DotnetProjectResource> webFrontend = builder.AddDotnetProject("webfrontend", "../PirateForgeGitServer.Web")
    .WithEnvironment("PirateForge__Web_Port", webPort)
    .WithExternalHttpEndpoints()
    // .WithEndpointsInEnvironment(endpoint => endpoint.UriScheme == "http")
    .WithHttpHealthCheck("/health", endpointName: "http")
    .WithReference(apiService)
    .WaitFor(apiService);

// Docker Compose deployment. This block only runs for `aspire publish` and
// `aspire deploy`; `dotnet run` / `aspire start` skip it, so local
// development is unchanged. See docs/deployment.md for the parameters.
if (builder.ExecutionContext.IsPublishMode)
{
    IResourceBuilder<ParameterResource> deploymentStoragePath = builder.AddParameter("storage-path");
    IResourceBuilder<ParameterResource> webPortParameter = builder.AddParameter("web-port");
    IResourceBuilder<ParameterResource> gitPort = builder.AddParameter("git-port");
    IResourceBuilder<ParameterResource> allowedHostsParameter = builder.AddParameter("allowed-hosts");
    IResourceBuilder<ParameterResource> bootstrapAdminEmailParameter =
        builder.AddParameter("bootstrap-admin-email");
    IResourceBuilder<ParameterResource> bootstrapAdminPasswordParameter =
        builder.AddParameter("bootstrap-admin-password", secret: true);
    IResourceBuilder<ParameterResource> bootstrapAdminDisplayNameParameter =
        builder.AddParameter("bootstrap-admin-display-name");

    builder.AddDockerComposeEnvironment("docker-compose")
        .WithDashboard(false);

    // The Worker runs the database migrations, so it needs the same storage
    // volume as the API.
    migrationWorker
        .PublishAsDockerComposeService((resource, service) =>
        {
            service.Restart = "unless-stopped";
            service.Volumes.Add(
                new Volume
                {
                    Name = "pirateforge-storage",
                    Type = "bind",
                    Source = deploymentStoragePath.AsEnvironmentPlaceholder(resource),
                    Target = containerStorageRoot,
                });
        });

    apiService
        .WithEnvironment("PirateForge__BootstrapAdmin__Email", bootstrapAdminEmailParameter)
        .WithEnvironment("PirateForge__BootstrapAdmin__Password", bootstrapAdminPasswordParameter)
        .WithEnvironment("PirateForge__BootstrapAdmin__DisplayName", bootstrapAdminDisplayNameParameter)
        .PublishAsDockerFile(container =>
            container.WithDockerfile(
                "..",
                "PirateForgeGitServer.ApiService/Dockerfile"))
        .PublishAsDockerComposeService((resource, service) =>
        {
            service.Restart = "unless-stopped";
            service.Environment["ASPNETCORE_FORWARDEDHEADERS_ENABLED"] = "true";
            service.Environment["AllowedHosts"] =
                $"apiservice;{allowedHostsParameter.AsEnvironmentPlaceholder(resource)}";
            service.Ports.Add(
                $"127.0.0.1:{gitPort.AsEnvironmentPlaceholder(resource)}:8080");
            service.Volumes.Add(
                new Volume
                {
                    Name = "pirateforge-storage",
                    Type = "bind",
                    Source = deploymentStoragePath.AsEnvironmentPlaceholder(resource),
                    Target = containerStorageRoot,
                });
        });

    webFrontend
        .WithEnvironment("PirateForge__Storage__RootPath", containerStorageRoot)
        .PublishAsDockerComposeService((resource, service) =>
        {
            service.Restart = "unless-stopped";
            service.Environment["ASPNETCORE_FORWARDEDHEADERS_ENABLED"] = "true";
            service.Environment["HTTP_PORTS"] = "8080";
            service.Environment["AllowedHosts"] =
                allowedHostsParameter.AsEnvironmentPlaceholder(resource);
            service.Environment.Remove("APISERVICE_HTTPS");
            service.Ports.Clear();
            service.Ports.Add(
                $"127.0.0.1:{webPortParameter.AsEnvironmentPlaceholder(resource)}:8080");
            service.Volumes.Add(
                new Volume
                {
                    Name = "pirateforge-web-keys",
                    Type = "bind",
                    Source =
                        $"{deploymentStoragePath.AsEnvironmentPlaceholder(resource)}/data-protection-keys/web",
                    Target = $"{containerStorageRoot}/data-protection-keys/web",
                });
        });
}

builder.Build().Run();

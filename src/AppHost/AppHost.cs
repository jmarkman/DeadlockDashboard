var builder = DistributedApplication.CreateBuilder(args);

// Azurite container; local stand-in for the Function App's storage account (ADR-0003).
var storage = builder.AddAzureStorage("storage")
    .RunAsEmulator(azurite => azurite.WithLifetime(ContainerLifetime.Persistent));

// SQL Server container; local stand-in for Azure SQL serverless (ADR-0004).
var database = builder.AddSqlServer("sql")
    .WithDataVolume()
    .WithLifetime(ContainerLifetime.Persistent)
    .AddDatabase("deadlockdb");

var api = builder.AddAzureFunctionsProject("api", "../Api/DeadlockDashboard.Api.csproj")
    .WithHostStorage(storage)
    .WithReference(database)
    .WithExternalHttpEndpoints();

// Angular dev server; its proxy forwards /api to the Functions host (see src/Web/proxy.conf.js).
builder.AddViteApp("web", "../Web", runScriptName: "start")
    .WithReference(api)
    .WaitFor(api)
    .WithExternalHttpEndpoints();

builder.Build().Run();


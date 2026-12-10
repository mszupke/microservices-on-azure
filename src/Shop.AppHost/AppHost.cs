using Azure.Provisioning.PostgreSql;

var builder = DistributedApplication.CreateBuilder(args);

// One database for the whole shop: the defining trait of our monolith.
var shopDb = builder
    .AddAzurePostgresFlexibleServer("postgres")
    .RunAsContainer()
    .ConfigureInfrastructure(infra =>
    {
        var server = infra.GetProvisionableResources().OfType<PostgreSqlFlexibleServer>().Single();
        server.AvailabilityZone.ClearValue();
    })
    .AddDatabase("shopdb");

builder.AddDotnetProject("shop", "../Shop.Api/Shop.Api.csproj")
    .WithExternalHttpEndpoints()
    .WithReference(shopDb)
    .WaitFor(shopDb);

builder.Build().Run();

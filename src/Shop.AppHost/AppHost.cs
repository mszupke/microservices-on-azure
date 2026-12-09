var builder = DistributedApplication.CreateBuilder(args);

// One database for the whole shop: the defining trait of our monolith.
var shopDb = builder.AddPostgres("postgres").AddDatabase("shopdb");

builder.AddDotnetProject("shop", "../Shop.Api/Shop.Api.csproj")
    .WithReference(shopDb)
    .WaitFor(shopDb);

builder.Build().Run();

using Microsoft.EntityFrameworkCore;
using Shop.Api;
using Shop.Api.Customers;
using Shop.Api.Inventory;
using Shop.Api.Orders;
using Shop.Api.Payments;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddAzureNpgsqlDbContext<ShopDb>("shopdb");
builder.Services.AddScoped<CustomerService>();
builder.Services.AddScoped<InventoryService>();
builder.Services.AddScoped<PaymentService>();

var app = builder.Build();
app.MapDefaultEndpoints();
await Seed(app);

app.MapGet("/customers", (ShopDb db) => db.Customers.ToListAsync());
app.MapGet("/stock", (ShopDb db) => db.Stock.OrderBy(s => s.Sku).ToListAsync());
app.MapGet("/payments", (ShopDb db) => db.Payments.ToListAsync());
app.MapGet("/orders", (ShopDb db) => db.Orders.ToListAsync());
app.MapPost("/orders", PlaceOrder.Handle);

app.Run();

// ponytail: EnsureCreated + seed on startup; switch to EF migrations once a schema has to evolve without losing data.
static async Task Seed(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ShopDb>();
    await db.Database.EnsureCreatedAsync();
    if (await db.Customers.AnyAsync()) return;
    db.Customers.AddRange(new Customer { Name = "Alice" }, new Customer { Name = "Bob" });
    db.Stock.AddRange(
        new StockItem { Sku = "KB-01", Name = "Keyboard", Price = 49.99m, Quantity = 10 },
        new StockItem { Sku = "MON-27", Name = "Monitor 27\"", Price = 299m, Quantity = 3 },
        new StockItem { Sku = "LAP-15", Name = "Laptop 15\"", Price = 1299m, Quantity = 2 });
    await db.SaveChangesAsync();
}

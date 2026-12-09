using Microsoft.EntityFrameworkCore;
using Shop.Api.Customers;
using Shop.Api.Inventory;
using Shop.Api.Orders;
using Shop.Api.Payments;

namespace Shop.Api;

// Every module's tables live in this one DbContext and one database.
// That shared database is what lets PlaceOrder use a single transaction, and what we'll pull apart later.
public class ShopDb(DbContextOptions<ShopDb> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<StockItem> Stock => Set<StockItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder model) => model.Entity<StockItem>().HasKey(s => s.Sku);
}

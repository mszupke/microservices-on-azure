using Microsoft.EntityFrameworkCore;

namespace Shop.Api.Customers;

public class Customer
{
    public int Id { get; set; }
    public required string Name { get; set; }
}

public class CustomerService(ShopDb db)
{
    public Task<bool> Exists(int customerId) => db.Customers.AnyAsync(c => c.Id == customerId);
}

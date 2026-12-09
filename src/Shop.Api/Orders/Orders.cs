using Microsoft.EntityFrameworkCore;
using Shop.Api.Customers;
using Shop.Api.Inventory;
using Shop.Api.Payments;

namespace Shop.Api.Orders;

public class Order
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public required string Sku { get; set; }
    public int Quantity { get; set; }
    public decimal Total { get; set; }
    public int PaymentId { get; set; }
    public DateTime At { get; set; }
}

public record PlaceOrderRequest(int CustomerId, string Sku, int Quantity);

public static class PlaceOrder
{
    public static async Task<IResult> Handle(
        PlaceOrderRequest request,
        ShopDb db,
        CustomerService customers,
        InventoryService inventory,
        PaymentService payments)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            try
            {
                if (!await customers.Exists(request.CustomerId))
                {
                    await db.Database.RollbackTransactionAsync();
                    return Results.NotFound($"Customer {request.CustomerId} not found");
                }

                var unitPrice = await inventory.Reserve(request.Sku, request.Quantity);
                var paymentId = await payments.Charge(request.CustomerId, unitPrice * request.Quantity);

                var order = new Order
                {
                    CustomerId = request.CustomerId,
                    Sku = request.Sku,
                    Quantity = request.Quantity,
                    Total = unitPrice *  request.Quantity,
                    PaymentId = paymentId,
                    At = DateTime.UtcNow
                };
                db.Orders.Add(order);

                await db.SaveChangesAsync();
                await db.Database.CommitTransactionAsync();

                return Results.Created($"/orders/{order.Id}", order);
            }
            catch (OutOfStockException e)
            {
                await db.Database.RollbackTransactionAsync();
                return Results.Conflict(e.Message);
            }
            catch (PaymentDeclinedException e)
            {
                await db.Database.RollbackTransactionAsync();
                return Results.Problem(statusCode: StatusCodes.Status402PaymentRequired, detail: e.Message);
            }
            catch
            {
                // await db.Database.RollbackTransactionAsync();
                throw;
            }
        });
    }
}

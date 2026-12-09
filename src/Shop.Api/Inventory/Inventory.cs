namespace Shop.Api.Inventory;

public class StockItem
{
    public required string Sku { get; set; }
    public required string Name { get; set; }
    public decimal Price { get; set; }
    public int Quantity { get; set; }
}

public class OutOfStockException(string sku) : Exception($"Not enough stock for {sku}");

public class InventoryService(ShopDb db)
{
    /// Takes `quantity` units out of stock, saves, and returns the unit price.
    public async Task<decimal> Reserve(string sku, int quantity)
    {
        var item = await db.Stock.FindAsync(sku);
        if (item is null || item.Quantity < quantity) throw new OutOfStockException(sku);
        item.Quantity -= quantity;
        await db.SaveChangesAsync();
        return item.Price;
    }
}

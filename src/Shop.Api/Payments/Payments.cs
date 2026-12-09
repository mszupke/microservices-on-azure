namespace Shop.Api.Payments;

public class Payment
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public decimal Amount { get; set; }
    public DateTime At { get; set; }
}

public class PaymentDeclinedException(decimal amount) : Exception($"Payment of {amount} declined");

public class PaymentService(ShopDb db)
{
    // ponytail: fake gateway that declines anything over 500, so we can trigger a failure on demand.
    // A real payment provider arrives with the Payments service.
    public const decimal CardLimit = 500m;

    /// Records a payment and returns its id; throws PaymentDeclinedException above the card limit.
    public async Task<int> Charge(int customerId, decimal amount)
    {
        if (amount > CardLimit) throw new PaymentDeclinedException(amount);
        var payment = new Payment { CustomerId = customerId, Amount = amount, At = DateTime.UtcNow };
        db.Payments.Add(payment);
        await db.SaveChangesAsync();
        return payment.Id;
    }
}

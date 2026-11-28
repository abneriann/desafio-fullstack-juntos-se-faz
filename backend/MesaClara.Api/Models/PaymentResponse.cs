namespace MesaClara.Api.Models;

public sealed record PaymentResponse(
    Guid Id,
    string ProductId,
    int AmountInCents,
    string Status,
    string GatewayPaymentId,
    string PixCode,
    DateTimeOffset CreatedAt,
    string Provider,
    bool StatusSynced)
{
    public static PaymentResponse FromPayment(Payment payment, bool statusSynced = true)
    {
        return new PaymentResponse(
            payment.Id,
            payment.ProductId,
            payment.AmountInCents,
            payment.Status,
            payment.GatewayPaymentId,
            payment.PixCode,
            payment.CreatedAt,
            payment.Provider,
            statusSynced);
    }
}

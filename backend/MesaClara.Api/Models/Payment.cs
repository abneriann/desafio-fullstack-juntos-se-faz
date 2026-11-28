namespace MesaClara.Api.Models;

public sealed record Payment(
    Guid Id,
    Guid RequestId,
    string ProductId,
    int AmountInCents,
    string Status,
    string GatewayPaymentId,
    string PixCode,
    DateTimeOffset CreatedAt,
    string Provider);

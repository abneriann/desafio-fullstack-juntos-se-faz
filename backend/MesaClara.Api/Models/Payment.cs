namespace MesaClara.Api.Models;

public sealed record Payment(
    Guid Id,
    Guid RequestId,
    string ProductId,
    string Scenario,
    int AmountInCents,
    string Status,
    string GatewayPaymentId,
    string PixCode,
    DateTimeOffset CreatedAt);

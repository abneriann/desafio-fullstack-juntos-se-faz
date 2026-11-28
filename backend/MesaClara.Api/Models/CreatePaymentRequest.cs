namespace MesaClara.Api.Models;

public sealed record CreatePaymentRequest(string? ProductId, Guid RequestId);

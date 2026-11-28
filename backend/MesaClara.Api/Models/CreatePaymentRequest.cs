namespace MesaClara.Api.Models;

public sealed record CreatePaymentRequest(string? ProductId, string? Scenario, Guid RequestId);

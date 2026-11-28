namespace MesaClara.Api.Models;

public static class PaymentStatus
{
    public static bool IsValid(string? status)
    {
        return status is "pending" or "approved" or "declined" or "failed";
    }
}

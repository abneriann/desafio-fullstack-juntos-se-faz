using MesaClara.Api.Data;
using MesaClara.Api.Models;

namespace MesaClara.Api.Services;

public sealed class PaymentService(PaymentRepository repository, PayZuGateway gateway)
{
    // Requests with the same ID share a lock, so a double click sends one request to the sandbox.
    private readonly SemaphoreSlim[] _requestLocks = Enumerable.Range(0, 64)
        .Select(_ => new SemaphoreSlim(1, 1))
        .ToArray();

    public async Task<PaymentLookupResult?> FindByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var payment = await repository.FindByIdAsync(id, cancellationToken);
        if (payment is null)
        {
            return null;
        }

        if (payment.Provider != PayZuGateway.Provider)
        {
            return new PaymentLookupResult(payment, StatusSynced: false);
        }

        if (payment.Status != PaymentStatus.Pending)
        {
            return new PaymentLookupResult(payment, StatusSynced: true);
        }

        string status;
        try
        {
            status = await gateway.GetPaymentStatusAsync(payment, cancellationToken);
        }
        catch (GatewayException)
        {
            return new PaymentLookupResult(payment, StatusSynced: false);
        }

        if (status == PaymentStatus.Pending)
        {
            return new PaymentLookupResult(payment, StatusSynced: true);
        }

        // A atualização condicional impede que outra consulta sobrescreva um estado final.
        if (await repository.TrySetStatusAsync(payment, status))
        {
            return new PaymentLookupResult(payment with { Status = status }, StatusSynced: true);
        }

        var latest = await repository.FindByIdAsync(id, CancellationToken.None);
        return new PaymentLookupResult(latest ?? payment, StatusSynced: latest is not null);
    }

    public async Task<PaymentResult> CreateAsync(
        Product product, Guid requestId, CancellationToken cancellationToken)
    {
        var lockIndex = (int)((uint)requestId.GetHashCode() % (uint)_requestLocks.Length);
        var requestLock = _requestLocks[lockIndex];
        await requestLock.WaitAsync(cancellationToken);

        try
        {
            var existing = await repository.FindByRequestIdAsync(requestId, cancellationToken);
            if (existing is not null)
            {
                return Replay(existing, product);
            }

            var simulatedPayment = await gateway.CreatePaymentAsync(
                product.PriceInCents, requestId, cancellationToken);
            var payment = new Payment(
                Guid.NewGuid(),
                requestId,
                product.Id,
                product.PriceInCents,
                simulatedPayment.Status,
                simulatedPayment.Id,
                simulatedPayment.PixCode,
                DateTimeOffset.UtcNow,
                PayZuGateway.Provider);

            // Once the gateway answers, finish the local write even if the browser disconnected.
            if (await repository.TryInsertAsync(payment))
            {
                return new PaymentResult(payment, Created: true);
            }

            // SQLite resolves the duplicate if another process used the same database file.
            var concurrentPayment = await repository.FindByRequestIdAsync(requestId, CancellationToken.None)
                ?? throw new InvalidOperationException("O pagamento duplicado não está no banco de dados.");
            return Replay(concurrentPayment, product);
        }
        finally
        {
            requestLock.Release();
        }
    }

    private static PaymentResult Replay(Payment payment, Product product)
    {
        return payment.ProductId == product.Id && payment.Provider == PayZuGateway.Provider
            ? new PaymentResult(payment, Created: false)
            : new PaymentResult(Payment: null, Created: false);
    }
}

public sealed record PaymentResult(Payment? Payment, bool Created);
public sealed record PaymentLookupResult(Payment Payment, bool StatusSynced);

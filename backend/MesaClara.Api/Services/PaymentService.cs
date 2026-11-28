using MesaClara.Api.Data;
using MesaClara.Api.Models;

namespace MesaClara.Api.Services;

public sealed class PaymentService(PaymentRepository repository, JuntosSeFazGateway gateway)
{
    // Requests with the same ID share a lock, so a double click sends one request to the sandbox.
    private readonly SemaphoreSlim[] _requestLocks = Enumerable.Range(0, 64)
        .Select(_ => new SemaphoreSlim(1, 1))
        .ToArray();

    public Task<Payment?> FindByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return repository.FindByIdAsync(id, cancellationToken);
    }

    public async Task<PaymentResult> CreateAsync(
        Product product, string scenario, Guid requestId, CancellationToken cancellationToken)
    {
        var lockIndex = (int)((uint)requestId.GetHashCode() % (uint)_requestLocks.Length);
        var requestLock = _requestLocks[lockIndex];
        await requestLock.WaitAsync(cancellationToken);

        try
        {
            var existing = await repository.FindByRequestIdAsync(requestId, cancellationToken);
            if (existing is not null)
            {
                return Replay(existing, product, scenario);
            }

            var simulatedPayment = await gateway.CreatePaymentAsync(
                product.PriceInCents, scenario, requestId, cancellationToken);
            var payment = new Payment(
                Guid.NewGuid(),
                requestId,
                product.Id,
                scenario,
                product.PriceInCents,
                simulatedPayment.Status,
                simulatedPayment.Id,
                simulatedPayment.PixCode,
                DateTimeOffset.UtcNow);

            // Once the gateway answers, finish the local write even if the browser disconnected.
            if (await repository.TryInsertAsync(payment))
            {
                return new PaymentResult(payment, Created: true);
            }

            // SQLite resolves the duplicate if another process used the same database file.
            var concurrentPayment = await repository.FindByRequestIdAsync(requestId, CancellationToken.None)
                ?? throw new InvalidOperationException("O pagamento duplicado não está no banco de dados.");
            return Replay(concurrentPayment, product, scenario);
        }
        finally
        {
            requestLock.Release();
        }
    }

    private static PaymentResult Replay(Payment payment, Product product, string scenario)
    {
        return payment.ProductId == product.Id && payment.Scenario == scenario
            ? new PaymentResult(payment, Created: false)
            : new PaymentResult(Payment: null, Created: false);
    }
}

public sealed record PaymentResult(Payment? Payment, bool Created);

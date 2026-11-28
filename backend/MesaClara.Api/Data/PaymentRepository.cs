using System.Globalization;
using MesaClara.Api.Models;
using Microsoft.Data.Sqlite;

namespace MesaClara.Api.Data;

public sealed class PaymentRepository
{
    private const string SelectPayment = """
        SELECT id, request_id, product_id, amount_in_cents,
               status, gateway_payment_id, pix_code, created_at, provider
        FROM payments
        """;

    private readonly string _connectionString;

    public PaymentRepository(IConfiguration configuration, IWebHostEnvironment environment)
    {
        var configuredConnection = configuration.GetConnectionString("Payments");
        if (!string.IsNullOrWhiteSpace(configuredConnection))
        {
            _connectionString = configuredConnection;
            return;
        }

        var dataDirectory = Path.Combine(environment.ContentRootPath, ".local-data");
        Directory.CreateDirectory(dataDirectory);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(dataDirectory, "payments.db"),
            DefaultTimeout = 5
        }.ToString();
    }

    public async Task InitializeAsync()
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode = WAL;";
        await command.ExecuteNonQueryAsync();

        await using var transaction = connection.BeginTransaction();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS payments (
                id TEXT NOT NULL PRIMARY KEY,
                request_id TEXT NOT NULL UNIQUE,
                product_id TEXT NOT NULL,
                scenario TEXT NOT NULL CHECK (scenario IN ('pending', 'approved', 'declined', 'failed')),
                amount_in_cents INTEGER NOT NULL CHECK (amount_in_cents > 0),
                status TEXT NOT NULL CHECK (status IN ('pending', 'approved', 'declined', 'failed')),
                gateway_payment_id TEXT NOT NULL,
                pix_code TEXT NOT NULL,
                created_at TEXT NOT NULL,
                provider TEXT NOT NULL DEFAULT 'juntos-se-faz'
            );
            """;
        await command.ExecuteNonQueryAsync();

        // Bancos da versão anterior ainda não identificam o provedor de cada registro.
        command.CommandText = "SELECT COUNT(*) FROM pragma_table_info('payments') WHERE name = 'provider';";
        if ((long)(await command.ExecuteScalarAsync())! == 0)
        {
            command.CommandText = "ALTER TABLE payments ADD COLUMN provider TEXT NOT NULL DEFAULT 'juntos-se-faz';";
            await command.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
    }

    public Task<Payment?> FindByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return FindAsync(SelectPayment + "\nWHERE id = $id;", id, cancellationToken);
    }

    public Task<Payment?> FindByRequestIdAsync(Guid requestId, CancellationToken cancellationToken)
    {
        return FindAsync(SelectPayment + "\nWHERE request_id = $id;", requestId, cancellationToken);
    }

    public async Task<bool> TryInsertAsync(Payment payment)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO payments (
                id, request_id, product_id, scenario, amount_in_cents,
                status, gateway_payment_id, pix_code, created_at, provider
            ) VALUES (
                $id, $request_id, $product_id, 'pending', $amount_in_cents,
                $status, $gateway_payment_id, $pix_code, $created_at, $provider
            ) ON CONFLICT (request_id) DO NOTHING;
            """;
        command.Parameters.AddWithValue("$id", payment.Id.ToString("D"));
        command.Parameters.AddWithValue("$request_id", payment.RequestId.ToString("D"));
        command.Parameters.AddWithValue("$product_id", payment.ProductId);
        command.Parameters.AddWithValue("$amount_in_cents", payment.AmountInCents);
        command.Parameters.AddWithValue("$status", payment.Status);
        command.Parameters.AddWithValue("$gateway_payment_id", payment.GatewayPaymentId);
        command.Parameters.AddWithValue("$pix_code", payment.PixCode);
        command.Parameters.AddWithValue("$created_at", payment.CreatedAt.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$provider", payment.Provider);

        return await command.ExecuteNonQueryAsync() == 1;
    }

    public async Task<bool> TrySetStatusAsync(Payment payment, string status)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE payments SET status = $status
            WHERE id = $id AND provider = $provider AND status = 'pending';
            """;
        command.Parameters.AddWithValue("$id", payment.Id.ToString("D"));
        command.Parameters.AddWithValue("$provider", payment.Provider);
        command.Parameters.AddWithValue("$status", status);

        return await command.ExecuteNonQueryAsync() == 1;
    }

    private async Task<Payment?> FindAsync(string query, Guid id, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = query;
        command.Parameters.AddWithValue("$id", id.ToString("D"));

        await using var row = await command.ExecuteReaderAsync(cancellationToken);
        if (!await row.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new Payment(
            Guid.Parse(row.GetString(0)),
            Guid.Parse(row.GetString(1)),
            row.GetString(2),
            row.GetInt32(3),
            row.GetString(4),
            row.GetString(5),
            row.GetString(6),
            DateTimeOffset.ParseExact(row.GetString(7), "O", CultureInfo.InvariantCulture),
            row.GetString(8));
    }
}

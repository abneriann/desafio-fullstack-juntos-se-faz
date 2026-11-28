using Microsoft.Data.Sqlite;

namespace MesaClara.Api.Tests.Support;

internal sealed class TestDatabase : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("mesaclara-tests-");

    public string FilePath => Path.Combine(directory.FullName, "payments.sqlite");

    public string ConnectionString => new SqliteConnectionStringBuilder
    {
        DataSource = FilePath,
        Pooling = false
    }.ToString();

    public async Task<Guid> InsertLegacyPaymentAsync()
    {
        var paymentId = Guid.NewGuid();
        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        // The schema that existed before the gateway migration.
        command.CommandText = """
            CREATE TABLE payments (
                id TEXT NOT NULL PRIMARY KEY,
                request_id TEXT NOT NULL UNIQUE,
                product_id TEXT NOT NULL,
                scenario TEXT NOT NULL CHECK (scenario IN ('pending', 'approved', 'declined', 'failed')),
                amount_in_cents INTEGER NOT NULL CHECK (amount_in_cents > 0),
                status TEXT NOT NULL CHECK (status IN ('pending', 'approved', 'declined', 'failed')),
                gateway_payment_id TEXT NOT NULL,
                pix_code TEXT NOT NULL,
                created_at TEXT NOT NULL
            );
            INSERT INTO payments VALUES (
                $id, $requestId, 'agenda-clara', 'approved', 1900, 'approved',
                'legacy-payment-id', 'SIMULATED_PIX_NOT_PAYABLE_legacy-payment-id',
                '2026-11-28T12:00:00.0000000+00:00'
            );
            """;
        command.Parameters.AddWithValue("$id", paymentId.ToString("D"));
        command.Parameters.AddWithValue("$requestId", Guid.NewGuid().ToString("D"));
        await command.ExecuteNonQueryAsync();
        return paymentId;
    }

    public void Dispose()
    {
        File.Delete(FilePath);
        File.Delete(FilePath + "-wal");
        File.Delete(FilePath + "-shm");
        File.Delete(FilePath + "-journal");
        directory.Delete();
    }
}

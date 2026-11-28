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

    public void Dispose()
    {
        File.Delete(FilePath);
        File.Delete(FilePath + "-wal");
        File.Delete(FilePath + "-shm");
        File.Delete(FilePath + "-journal");
        directory.Delete();
    }
}

using Npgsql;

namespace AccountsLens.Application.Tests.Support;

public sealed class TestDatabase : IAsyncDisposable
{
    private readonly string _adminConnectionString;
    private readonly string _name = $"accounts_lens_test_{Guid.NewGuid():N}";

    public string ConnectionString { get; }

    private TestDatabase(string adminConnectionString)
    {
        _adminConnectionString = adminConnectionString;
        ConnectionString = new NpgsqlConnectionStringBuilder(adminConnectionString)
        {
            Database = _name,
            Pooling = false
        }.ConnectionString;
    }

    public static async Task<TestDatabase> CreateAsync()
    {
        var database = new TestDatabase(Environment.GetEnvironmentVariable("ACCOUNTS_LENS_TEST_POSTGRES")
            ?? throw new InvalidOperationException("An isolated test PostgreSQL connection is required."));
        await database.ExecuteAdminAsync($"CREATE DATABASE {database._name}");
        return database;
    }

    public async Task<object?> ScalarAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return await command.ExecuteScalarAsync();
    }

    public Task DropAsync() => ExecuteAdminAsync($"DROP DATABASE IF EXISTS {_name} WITH (FORCE)");

    public async ValueTask DisposeAsync() => await DropAsync();

    private async Task ExecuteAdminAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_adminConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}

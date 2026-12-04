using System.Data;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Npgsql.EntityFrameworkCore.PostgreSQL.Migrations.Internal;

namespace AccountsLens.Application.Persistence;

// Keep EF's migration lock across per-migration commits until Npgsql ships the fix for #4162.
#pragma warning disable EF1001
internal sealed class PostgresMigrationHistoryRepository(HistoryRepositoryDependencies dependencies)
    : NpgsqlHistoryRepository(dependencies)
{
    private const string LockKey = "pg_catalog.hashtext('accounts-lens'), pg_catalog.hashtext('ef-migrations')";
    private const string AcquireLockSql = "SELECT pg_catalog.pg_advisory_lock(" + LockKey + ")";
    private const string ReleaseLockSql = "SELECT pg_catalog.pg_advisory_unlock(" + LockKey + ")";

    public override LockReleaseBehavior LockReleaseBehavior => LockReleaseBehavior.Connection;

    public override IMigrationsDatabaseLock AcquireDatabaseLock()
    {
        Dependencies.MigrationsLogger.AcquiringMigrationLock();
        var connection = (NpgsqlConnection)Dependencies.Connection.DbConnection;
        using var command = CreateCommand(connection, AcquireLockSql);
        try
        {
            command.ExecuteNonQuery();
        }
        catch
        {
            // A canceled or failed response may leave a lock on the PostgreSQL session.
            NpgsqlConnection.ClearPool(connection);
            throw;
        }

        return new MigrationLock(this, connection, connection.ProcessID);
    }

    public override async Task<IMigrationsDatabaseLock> AcquireDatabaseLockAsync(
        CancellationToken cancellationToken = default)
    {
        Dependencies.MigrationsLogger.AcquiringMigrationLock();
        var connection = (NpgsqlConnection)Dependencies.Connection.DbConnection;
        await using var command = CreateCommand(connection, AcquireLockSql);
        try
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch
        {
            NpgsqlConnection.ClearPool(connection);
            throw;
        }

        return new MigrationLock(this, connection, connection.ProcessID);
    }

    private NpgsqlCommand CreateCommand(NpgsqlConnection connection, string sql) => new(sql, connection)
    {
        CommandTimeout = Dependencies.Connection.CommandTimeout ?? connection.CommandTimeout
    };

    private void DiscardMigrationSession(NpgsqlConnection connection)
    {
        NpgsqlConnection.ClearPool(connection);
        Dependencies.MigrationsLogger.Logger.LogWarning(
            "Could not release the PostgreSQL migration lock explicitly. EF will close the database session.");
    }

    private sealed class MigrationLock(PostgresMigrationHistoryRepository repository,
        NpgsqlConnection connection, int processId) : IMigrationsDatabaseLock
    {
        private bool _disposed;

        IHistoryRepository IMigrationsDatabaseLock.HistoryRepository => repository;

        public void Dispose()
        {
            if (!CanRelease()) return;

            using var command = repository.CreateCommand(connection, ReleaseLockSql);
            try
            {
                command.ExecuteNonQuery();
            }
            catch (NpgsqlException)
            {
                repository.DiscardMigrationSession(connection);
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (!CanRelease()) return;

            await using var command = repository.CreateCommand(connection, ReleaseLockSql);
            try
            {
                await command.ExecuteNonQueryAsync(CancellationToken.None);
            }
            catch (NpgsqlException)
            {
                repository.DiscardMigrationSession(connection);
            }
        }

        private bool CanRelease()
        {
            if (_disposed) return false;

            _disposed = true;
            return connection.State == ConnectionState.Open && connection.ProcessID == processId;
        }
    }
}
#pragma warning restore EF1001

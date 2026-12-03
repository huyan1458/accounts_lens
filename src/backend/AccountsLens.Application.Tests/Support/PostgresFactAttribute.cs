namespace AccountsLens.Application.Tests.Support;

public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ACCOUNTS_LENS_TEST_POSTGRES")))
        {
            Skip = "Set ACCOUNTS_LENS_TEST_POSTGRES to an isolated PostgreSQL 17+ server to run this integration test.";
        }
    }
}

using AccountsLens.Application.Options;
using AccountsLens.Application.Persistence;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace AccountsLens.Application.HealthChecks;

public sealed class PostgresReadinessHealthCheck(
    IServiceScopeFactory scopeFactory,
    IOptions<HealthChecksOptions> options) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var timeout = TimeSpan.FromSeconds(options.Value.TimeoutSeconds);
        try
        {
            return await ProbeAsync(timeout, cancellationToken).WaitAsync(timeout, cancellationToken);
        }
        catch (TimeoutException)
        {
            return HealthCheckResult.Unhealthy("PostgreSQL readiness check timed out.");
        }
    }

    private async Task<HealthCheckResult> ProbeAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            // Keep ownership of the scope until provider cancellation and disposal finish,
            // even when the HTTP check has already returned at its deadline.
            await using var scope = scopeFactory.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<AccountsLensDbContext>();
            return await database.Database.CanConnectAsync(deadline.Token)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("PostgreSQL is unavailable.");
        }
        catch (OperationCanceledException)
        {
            return HealthCheckResult.Unhealthy("PostgreSQL readiness check timed out.");
        }
        catch (Exception)
        {
            // Observe failures after a timed-out response without disclosing database details.
            return HealthCheckResult.Unhealthy("PostgreSQL is unavailable.");
        }
    }
}
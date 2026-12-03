using AccountsLens.Application.Options;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace AccountsLens.Application.HealthChecks;

public sealed class RedisReadinessHealthCheck(
    IConnectionMultiplexer multiplexer,
    IOptions<HealthChecksOptions> options) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var timeout = TimeSpan.FromSeconds(options.Value.TimeoutSeconds);
        try
        {
            return await ProbeAsync(timeout).WaitAsync(timeout, cancellationToken);
        }
        catch (TimeoutException)
        {
            return HealthCheckResult.Unhealthy("Redis readiness check timed out.");
        }
        catch (OperationCanceledException)
        {
            return HealthCheckResult.Unhealthy("Redis readiness check timed out.");
        }
        catch (Exception)
        {
            // Observe failures without disclosing connection details.
            return HealthCheckResult.Unhealthy("Redis is unavailable.");
        }
    }

    private async Task<HealthCheckResult> ProbeAsync(TimeSpan timeout)
    {
        await multiplexer.GetDatabase().PingAsync().WaitAsync(timeout);
        return multiplexer.IsConnected
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("Redis is unavailable.");
    }
}

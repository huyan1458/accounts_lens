using AccountsLens.Application.HealthChecks;
using AccountsLens.Application.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AccountsLens.Application.Tests;

public class HealthChecksConfigurationTests
{
    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("61")]
    public void InvalidHealthCheckTimeoutsAreRejected(string value)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["HealthChecks:TimeoutSeconds"] = value
        }).Build();
        var services = new ServiceCollection();
        services.AddApplicationHealthChecks(configuration);
        using var provider = services.BuildServiceProvider();
        Assert.Throws<OptionsValidationException>(() =>
            provider.GetRequiredService<IOptions<HealthChecksOptions>>().Value);
    }
}

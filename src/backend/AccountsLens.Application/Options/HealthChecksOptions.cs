using System.ComponentModel.DataAnnotations;

namespace AccountsLens.Application.Options;

public sealed class HealthChecksOptions
{
    public const string SectionName = "HealthChecks";

    [Range(1, 60)]
    public int TimeoutSeconds { get; init; } = 5;
}

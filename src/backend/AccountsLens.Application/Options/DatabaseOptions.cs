using System.ComponentModel.DataAnnotations;

namespace AccountsLens.Application.Options;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    [Range(1, 300)] public int ConnectionTimeoutSeconds { get; init; } = 15;

    [Range(1, 600)] public int CommandTimeoutSeconds { get; init; } = 30;

    [Range(0, 10)] public int MaxRetryCount { get; init; } = 3;

    [Range(1, 60)] public int MaxRetryDelaySeconds { get; init; } = 5;
}
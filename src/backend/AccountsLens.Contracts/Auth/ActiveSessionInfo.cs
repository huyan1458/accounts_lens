namespace AccountsLens.Contracts.Auth;

public sealed record ActiveSessionInfo(Guid Id, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt,
    bool IsCurrent, LoginMethod? Method, string? SourceNetwork, string? Device = null,
    string? Browser = null, DateTimeOffset? LastActiveAt = null);

public sealed record RevokeSessionRequest(Guid Id);

public sealed record RevokeOtherSessionsResponse(int RevokedCount);

namespace AccountsLens.Contracts.Auth;

public enum LoginMethod
{
    Password,
    Passkey
}

public sealed record RecentLogin(DateTimeOffset OccurredAt, LoginMethod? Method, string? SourceNetwork);

public sealed record CurrentUserProfile(Guid Id, string Email, string DisplayName, UserRole Role,
    DateTimeOffset CreatedAt, IReadOnlyList<RecentLogin> RecentLogins);

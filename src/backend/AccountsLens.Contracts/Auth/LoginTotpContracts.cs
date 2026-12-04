namespace AccountsLens.Contracts.Auth;

public sealed record LoginTotpChallenge(Guid ChallengeId);

public sealed record CompleteTotpLoginRequest(Guid ChallengeId, string Code);

public sealed record LoginTotpStatus(bool Enabled);

public sealed record StartTotpSetupRequest(string CurrentPassword);

public sealed record LoginTotpSetup(Guid SetupId, string Secret, string OtpauthUri);

public sealed record EnableLoginTotpRequest(Guid SetupId, string Code);

public sealed record DisableLoginTotpRequest(string CurrentPassword, string Code);

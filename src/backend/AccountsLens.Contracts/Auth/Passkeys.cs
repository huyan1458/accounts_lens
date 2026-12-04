using System.Text.Json;

namespace AccountsLens.Contracts.Auth;

public sealed record PasskeyInfo(Guid Id, string Name, DateTimeOffset CreatedAt, DateTimeOffset? LastUsedAt);
public sealed record RegisterPasskey(string Name, string Password);
public sealed record RenamePasskey(string Name);
public sealed record DeletePasskey(string Password);
public sealed record PasskeyOptions(Guid FlowId, JsonElement PublicKey);
public sealed record FinishPasskey(Guid FlowId, JsonElement Credential);

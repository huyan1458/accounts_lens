using Microsoft.Extensions.DependencyInjection;
using AccountsLens.Application.Auth;
using AccountsLens.Application.Persistence;
using AccountsLens.Application.Services;
using AccountsLens.Application.Tests.Support;
using AccountsLens.Contracts.Auth;

namespace AccountsLens.Application.Tests;

public class AuthPersistenceFailureTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LoginAttemptsRevocationAndPreservesSaveFailure(bool cleanupFails)
    {
        await using var app = await AuthTestHost.CreateAsync();
        await using var scope = app.Services.CreateAsyncScope();
        var sessions = new Sessions { FailRemoval = cleanupFails };
        var service = ActivatorUtilities.CreateInstance<AuthService>(scope.ServiceProvider, sessions);
        var failure = new InvalidOperationException("Event save failed");
        scope.ServiceProvider.GetRequiredService<AccountsLensDbContext>().SavingChanges += (_, _) => throw failure;

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => service.LoginAsync(Credentials));
        Assert.Same(failure, actual);
        Assert.True(sessions.RemovalAttempted);
        Assert.Equal(cleanupFails, sessions.Active);
    }

    [Fact]
    public async Task CancellationAfterCreationStillRevokesSession()
    {
        await using var app = await AuthTestHost.CreateAsync();
        await using var scope = app.Services.CreateAsyncScope();
        using var cancellation = new CancellationTokenSource();
        var sessions = new Sessions { Created = cancellation.Cancel };
        var service = ActivatorUtilities.CreateInstance<AuthService>(scope.ServiceProvider, sessions);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.LoginAsync(Credentials, cancellation.Token));
        Assert.True(sessions.RemovalAttempted);
        Assert.False(sessions.Active);
    }

    [Fact]
    public async Task LogoutSaveFailureLeavesSessionRevoked()
    {
        await using var app = await AuthTestHost.CreateAsync();
        await using var scope = app.Services.CreateAsyncScope();
        var sessions = new Sessions();
        var service = ActivatorUtilities.CreateInstance<AuthService>(scope.ServiceProvider, sessions);
        var login = await service.LoginAsync(Credentials);
        Assert.NotNull(login);
        scope.ServiceProvider.GetRequiredService<AccountsLensDbContext>().SavingChanges +=
            (_, _) => throw new InvalidOperationException("Event save failed");

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.LogoutAsync(login.Session!.SessionId));
        Assert.False(sessions.Active);
    }

    private static LoginRequest Credentials => new(AuthTestHost.Email, AuthTestHost.Password);

    private sealed class Sessions : ISessionStore
    {
        public bool FailRemoval { get; init; }
        public Action? Created { get; init; }
        public bool Active { get; private set; }
        public bool RemovalAttempted { get; private set; }

        public Task<string> CreateAsync(AuthSession session, TimeSpan ttl)
        {
            Active = true;
            Created?.Invoke();
            return Task.FromResult("fixture");
        }

        public Task<bool> RemoveAsync(string sessionId)
        {
            Assert.Equal("fixture", sessionId);
            RemovalAttempted = true;
            if (FailRemoval) throw new InvalidOperationException("Removal failed");
            Active = false;
            return Task.FromResult(true);
        }

        public Task<AuthSession?> GetAndRefreshAsync(string sessionId, TimeSpan ttl, SessionClient? client = null) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<ActiveSessionInfo>> ListActiveAsync(Guid userId, string currentSessionId,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<SessionRevocation> RevokeOtherAsync(Guid userId, string currentSessionId, Guid id,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<int> RevokeOthersAsync(Guid userId, string currentSessionId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}

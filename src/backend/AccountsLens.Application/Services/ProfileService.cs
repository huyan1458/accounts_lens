using AccountsLens.Application.Auth;
using AccountsLens.Contracts;
using AccountsLens.Contracts.Auth;

namespace AccountsLens.Application.Services;

internal sealed record ProfileIdentity(Guid Id, string Email, string DisplayName, UserRole Role,
    DateTimeOffset CreatedAt);

internal interface IProfileRepository
{
    Task<ProfileIdentity?> FindUserAsync(Guid userId, CancellationToken cancellationToken);

    Task<List<RecentLogin>> ListRecentLoginsAsync(Guid userId, int limit, CancellationToken cancellationToken);
}

internal sealed class ProfileService(ICurrentUser currentUser, IProfileRepository repository)
{
    private const int RecentLoginLimit = 10;

    public async Task<CurrentUserProfile?> GetAsync(CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
        {
            return null;
        }

        var user = await repository.FindUserAsync(userId, cancellationToken);
        if (user is null)
        {
            return null;
        }

        var logins = await repository.ListRecentLoginsAsync(userId, RecentLoginLimit, cancellationToken);
        return new CurrentUserProfile(user.Id, user.Email, user.DisplayName, user.Role, user.CreatedAt, logins);
    }
}

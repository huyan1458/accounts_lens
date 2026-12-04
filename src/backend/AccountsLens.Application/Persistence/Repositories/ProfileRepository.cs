using AccountsLens.Application.Events;
using AccountsLens.Application.Persistence.Models;
using AccountsLens.Application.Services;
using AccountsLens.Contracts.Auth;
using Microsoft.EntityFrameworkCore;

namespace AccountsLens.Application.Persistence.Repositories;

internal sealed class ProfileRepository(AccountsLensDbContext db) : IProfileRepository
{
    public Task<ProfileIdentity?> FindUserAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Set<UserEntity>().AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => new ProfileIdentity(user.Id, user.Email, user.DisplayName, user.Role, user.CreatedAt))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<List<RecentLogin>> ListRecentLoginsAsync(Guid userId, int limit, CancellationToken cancellationToken)
    {
        var loginSucceeded = EventNaming.ToScreamingSnakeCase(SecurityEventType.LoginSucceeded);
        var success = EventNaming.ToScreamingSnakeCase(EventResult.Success);
        return db.Set<SecurityEventEntity>().AsNoTracking()
            .Where(entry => entry.ActorUserId == userId && entry.EventType == loginSucceeded && entry.Result == success)
            .OrderByDescending(entry => entry.OccurredAt)
            .ThenByDescending(entry => entry.Id)
            .Take(limit)
            .Select(entry => new RecentLogin(entry.OccurredAt, entry.LoginMethod, entry.SourceNetwork))
            .ToListAsync(cancellationToken);
    }
}

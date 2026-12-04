using AccountsLens.Application.Persistence.Models;
using AccountsLens.Contracts.Auth;
using Microsoft.EntityFrameworkCore;

namespace AccountsLens.Application.Persistence.Repositories;

internal sealed class PasskeyRepository(AccountsLensDbContext db)
{
    private DbSet<Passkey> Keys => db.Set<Passkey>();

    public Task<List<PasskeyInfo>> ListAsync(Guid owner, CancellationToken ct) =>
        Keys.Where(k => k.UserId == owner).OrderByDescending(k => k.CreatedAt)
            .Select(k => new PasskeyInfo(k.Id, k.Name, k.CreatedAt, k.LastUsedAt)).ToListAsync(ct);

    public Task<List<byte[]>> IdsAsync(Guid owner, CancellationToken ct) =>
        Keys.Where(k => k.UserId == owner).Select(k => k.CredentialId).ToListAsync(ct);

    public Task<Passkey?> OwnedAsync(Guid owner, Guid id, CancellationToken ct) =>
        Keys.SingleOrDefaultAsync(k => k.UserId == owner && k.Id == id, ct);

    public Task<Passkey?> FindAsync(byte[] id, CancellationToken ct) =>
        Keys.SingleOrDefaultAsync(k => k.CredentialId.SequenceEqual(id), ct);

    public Task<UserEntity?> UserAsync(Guid id, CancellationToken ct) =>
        db.Set<UserEntity>().SingleOrDefaultAsync(u => u.Id == id, ct);

    public void Add(Passkey key) => Keys.Add(key);
    public void Remove(Passkey key) => Keys.Remove(key);
    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

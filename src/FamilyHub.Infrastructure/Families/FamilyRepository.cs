using FamilyHub.Application.Families;
using FamilyHub.Domain.Families;
using FamilyHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FamilyHub.Infrastructure.Families;

public sealed class FamilyRepository(FamilyHubDbContext dbContext) : IFamilyRepository
{
    private readonly Dictionary<Guid, LoadedFamily> _loaded = new();

    public async Task<Family?> GetAsync(Guid familyId,
        CancellationToken cancellationToken = default)
    {
        var family = await dbContext.Families.AsTracking().Include(x => x.Members)
            .SingleOrDefaultAsync(x => x.Id == familyId, cancellationToken);

        if (family is not null)
            _loaded.TryAdd(family.Id, Snapshot(family));

        return family;
    }

    public async Task<IReadOnlyList<Family>> GetForUserAsync(Guid userId,
        CancellationToken cancellationToken = default)
    {
        var families = await dbContext.Families.AsTracking()
            .Where(x => x.Members.Any(member => member.UserId == userId))
            .Include(x => x.Members)
            .OrderBy(x => x.Name)
            .ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);

        foreach (var family in families)
            _loaded.TryAdd(family.Id, Snapshot(family));

        return families;
    }

    public async Task SaveAsync(Family family, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(family);

        if (!_loaded.TryGetValue(family.Id, out var previous))
        {
            if (await dbContext.Families.AnyAsync(x => x.Id == family.Id, cancellationToken))
                throw new InvalidOperationException("Load an existing family in this repository scope before saving.");

            dbContext.Families.Add(family);
        }
        else
        {
            if (!ReferenceEquals(previous.Aggregate, family))
                throw new InvalidOperationException("The family instance is not tracked by this repository.");

            var current = family.Members.ToDictionary(x => x.UserId);
            foreach (var removed in previous.Members.Values.Where(x => !current.ContainsKey(x.UserId)))
                dbContext.FamilyMembers.Remove(removed);

            foreach (var added in current.Values.Where(x => !previous.Members.ContainsKey(x.UserId)))
                dbContext.FamilyMembers.Add(added);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        _loaded[family.Id] = Snapshot(family);
    }

    private static LoadedFamily Snapshot(Family family) =>
        new(family, family.Members.ToDictionary(x => x.UserId));

    private sealed record LoadedFamily(Family Aggregate, Dictionary<Guid, FamilyMember> Members);
}

using Potsure.Data.Entities;
using Potsure.Data.Persistence;
using Potsure.Infrastructure.Persistence;

namespace Potsure.Infrastructure.Persistence.Repositories;

/// <summary>
/// Persists import UX preferences on the budget profile. Upload and session entities were
/// removed in schema version 3 (FR-012); this type keeps the historical name for column mapping.
/// </summary>
public sealed class StatementUploadRepository(PotsureUserStateContext dbContext)
{
    public async Task SaveRememberedColumnMappingJsonAsync(
        string mappingJson,
        bool persistChanges = true,
        CancellationToken cancellationToken = default)
    {
        BudgetProfileEntity? profile = await dbContext.BudgetProfiles.SingleOrDefaultAsync(cancellationToken);
        if (profile is null)
        {
            return;
        }

        profile.RememberedColumnMappingJson = mappingJson;
        if (persistChanges)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<string?> GetRememberedColumnMappingJsonAsync(CancellationToken cancellationToken)
    {
        BudgetProfileEntity? profile = await dbContext.BudgetProfiles.SingleOrDefaultAsync(cancellationToken);
        return profile?.RememberedColumnMappingJson;
    }
}

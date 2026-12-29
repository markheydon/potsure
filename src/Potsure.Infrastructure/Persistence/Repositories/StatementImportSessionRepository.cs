using Potsure.Data.Entities;
using Potsure.Data.Persistence;
using Potsure.Data.Tenancy;
using Potsure.Infrastructure.Persistence;

namespace Potsure.Infrastructure.Persistence.Repositories;

public sealed class StatementImportSessionRepository(
    PotsureUserStateContext dbContext,
    ICurrentOwnerAccessor ownerAccessor)
{
    public async Task<StatementImportSessionEntity> CreateAsync(CancellationToken cancellationToken = default)
    {
        StatementImportSessionEntity session = new()
        {
            Id = Guid.NewGuid(),
            OwnerKey = ownerAccessor.OwnerKey,
            StartedAt = DateTimeOffset.UtcNow,
        };
        dbContext.StatementImportSessions.Add(session);
        return session;
    }

    public Task<StatementImportSessionEntity> GetAsync(Guid sessionId, CancellationToken cancellationToken) =>
        dbContext.StatementImportSessions.SingleAsync(s => s.Id == sessionId, cancellationToken);

    public async Task CompleteAsync(
        Guid sessionId,
        int acceptedCount,
        int duplicateCount,
        int failedRowCount,
        int ambiguityWarningCount,
        string outcomeSummaryJson,
        bool persistChanges = true,
        CancellationToken cancellationToken = default)
    {
        StatementImportSessionEntity session = await GetAsync(sessionId, cancellationToken);
        EntityOwnershipValidator.EnsureOwnedBy(session.OwnerKey, ownerAccessor.OwnerKey);
        session.CompletedAt = DateTimeOffset.UtcNow;
        session.AcceptedCount = acceptedCount;
        session.DuplicateCount = duplicateCount;
        session.FailedRowCount = failedRowCount;
        session.AmbiguityWarningCount = ambiguityWarningCount;
        session.OutcomeSummaryJson = outcomeSummaryJson;
        if (persistChanges)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}

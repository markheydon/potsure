using Potsure.Data.Documents;
using Potsure.Data.Entities;

namespace Potsure.Infrastructure.Persistence;

public sealed class DocumentSchemaMigrator
{
    public static UserStateDocument MigrateIfNeeded(UserStateDocument document, string expectedUserId)
    {
        if (!string.IsNullOrEmpty(document.UserId)
            && !string.Equals(document.UserId, expectedUserId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Document user id does not match the blob owner.");
        }

        document.UserId = expectedUserId;

        if (document.SchemaVersion < 1)
        {
            document.SchemaVersion = 0;
            document = ApplyVersion0To1(document);
        }

        if (document.SchemaVersion < 2)
        {
            document = ApplyVersion1To2(document);
        }

        if (document.SchemaVersion < 3)
        {
            document = ApplyVersion2To3(document);
        }

        if (document.SchemaVersion > UserStateDocument.CurrentSchemaVersion)
        {
            throw new InvalidOperationException(
                $"Unsupported schema version {document.SchemaVersion}.");
        }

        return document;
    }

    private static UserStateDocument ApplyVersion0To1(UserStateDocument document)
    {
        document.SchemaVersion = 1;
        document.BudgetProfiles ??= [];
        document.BudgetCategories ??= [];
        document.BankPots ??= [];
        document.MonzoAccounts ??= [];
        document.Transactions ??= [];
        document.IncomeSources ??= [];
        document.RecurringExpenses ??= [];
        document.Assignments ??= [];
        return document;
    }

    private static UserStateDocument ApplyVersion1To2(UserStateDocument document)
    {
        document.SchemaVersion = 2;
        foreach (MonzoAccountAssociationEntity account in document.MonzoAccounts)
        {
            account.EstablishedAt ??= account.ConfirmedByUser ? DateTimeOffset.UtcNow : null;
        }

        return document;
    }

    private static UserStateDocument ApplyVersion2To3(UserStateDocument document)
    {
        document.SchemaVersion = 3;
        return document;
    }
}

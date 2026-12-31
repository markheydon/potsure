namespace Potsure.Statements;

/// <summary>
/// Plain-language layout rejection text for Monzo CSV imports (FR-002).
/// </summary>
public static class MonzoLayoutMessages
{
    public static string UnsupportedLayoutMessage(IReadOnlyList<string> missingRequiredHeaders)
    {
        if (missingRequiredHeaders.Count == 0)
        {
            return "This file does not match a supported Monzo export layout.";
        }

        string names = string.Join(", ", missingRequiredHeaders);
        return
            $"This file does not match a supported Monzo export layout. Missing required columns: {names}.";
    }
}

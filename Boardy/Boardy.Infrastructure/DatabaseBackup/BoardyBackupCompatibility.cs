namespace Boardy.Infrastructure.DatabaseBackup;

internal static class BoardyBackupCompatibility
{
    private static readonly string[] RequiredTables =
    [
        "Games",
        "Matches",
        "MatchCriterionResults",
        "MatchParticipants",
        "Players",
        "ScoreCriteria",
        "ScoreTemplates"
    ];

    public static bool HasRequiredTables(string archiveContents)
    {
        var tables = new HashSet<string>(StringComparer.Ordinal);
        var tableData = new HashSet<string>(StringComparer.Ordinal);

        foreach (var line in archiveContents.Split('\n'))
        {
            var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 7 && parts[3] == "TABLE" && parts[4] == "public")
            {
                tables.Add(parts[5]);
            }
            else if (parts.Length >= 8 && parts[3] == "TABLE" && parts[4] == "DATA" && parts[5] == "public")
            {
                tableData.Add(parts[6]);
            }
        }

        return RequiredTables.All(table => tables.Contains(table) && tableData.Contains(table));
    }
}

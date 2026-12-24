namespace WpfAgentInspector.Agent.Inspection;

internal static class ClosestNames
{
    private const int Shown = 5;
    private const int MinimumFragment = 3;

    public static List<string> Rank(string wanted, IEnumerable<string> names)
    {
        var needle = wanted.ToUpperInvariant();
        var allowed = Math.Max(2, wanted.Length / 3);

        return [.. names.Distinct(StringComparer.Ordinal)
            .Select(name => new Candidate(name, Score(needle, name.ToUpperInvariant())))
            .Where(candidate => candidate.Score <= allowed)
            .OrderBy(static candidate => candidate.Score)
            .ThenBy(static candidate => candidate.Name, StringComparer.Ordinal)
            .Take(Shown)
            .Select(static candidate => candidate.Name)];
    }

    private static int Score(string wanted, string name) => Contains(wanted, name) || Contains(name, wanted) ? 1 : Distance(wanted, name);

    private static bool Contains(string text, string fragment) => fragment.Length >= MinimumFragment && TextScan.ContainsOrdinal(text, fragment);

    private static int Distance(string left, string right)
    {
        var row = Enumerable.Range(0, right.Length + 1).ToArray();

        foreach (var character in left)
            Advance(row, character, right);

        return row[right.Length];
    }

    private static void Advance(int[] row, char character, string right)
    {
        var diagonal = row[0]++;

        for (var index = 1; index < row.Length; index++)
        {
            var substituted = diagonal + (right[index - 1] == character ? 0 : 1);

            diagonal = row[index];
            row[index] = Math.Min(substituted, Math.Min(row[index], row[index - 1]) + 1);
        }
    }

    private sealed record Candidate(string Name, int Score);
}

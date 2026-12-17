namespace WpfAgentInspector.Server.Updates;

public readonly record struct ReleaseVersion(int Major, int Minor, int Patch, string Prerelease) : IComparable<ReleaseVersion>
{
    public static bool TryParse(ReadOnlySpan<char> text, out ReleaseVersion version)
    {
        version = default;

        var trimmed = text.Trim().TrimStart('v');
        var plus = trimmed.IndexOf('+');
        var core = plus < 0 ? trimmed : trimmed[..plus];
        var dash = core.IndexOf('-');
        var numbers = dash < 0 ? core : core[..dash];
        Span<Range> parts = stackalloc Range[4];

        if (numbers.Split(parts, '.') != 3)
            return false;

        if (!Number(numbers[parts[0]], out var major) || !Number(numbers[parts[1]], out var minor) || !Number(numbers[parts[2]], out var patch))
            return false;

        version = new ReleaseVersion(major, minor, patch, dash < 0 ? string.Empty : core[(dash + 1)..].ToString());

        return true;
    }

    public static bool operator <(ReleaseVersion left, ReleaseVersion right) => left.CompareTo(right) < 0;

    public static bool operator >(ReleaseVersion left, ReleaseVersion right) => left.CompareTo(right) > 0;

    public static bool operator <=(ReleaseVersion left, ReleaseVersion right) => left.CompareTo(right) <= 0;

    public static bool operator >=(ReleaseVersion left, ReleaseVersion right) => left.CompareTo(right) >= 0;

    public bool IsNewerThan(ReleaseVersion other) => this > other;

    public int CompareTo(ReleaseVersion other)
    {
        var order = (Major.CompareTo(other.Major), Minor.CompareTo(other.Minor), Patch.CompareTo(other.Patch)) switch
        {
            (not 0 and var major, _, _) => major,
            (_, not 0 and var minor, _) => minor,
            (_, _, var patch) => patch,
        };

        return order is not 0 ? order : ComparePrerelease(Prerelease, other.Prerelease);
    }

    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Major}.{Minor}.{Patch}") + (Prerelease.Length > 0 ? "-" + Prerelease : string.Empty);

    private static int ComparePrerelease(string left, string right) => (left.Length, right.Length) switch
    {
        (0, 0) => 0,
        (0, _) => 1,
        (_, 0) => -1,
        _ => Identifiers(left, right),
    };

    private static int Identifiers(string left, string right)
    {
        var leftParts = left.Split('.');
        var rightParts = right.Split('.');

        for (var index = 0; index < Math.Min(leftParts.Length, rightParts.Length); index++)
        {
            var order = Identifier(leftParts[index], rightParts[index]);

            if (order is not 0)
                return order;
        }

        return leftParts.Length.CompareTo(rightParts.Length);
    }

    private static int Identifier(string left, string right) =>
        (Number(left, out var leftNumber), Number(right, out var rightNumber)) switch
        {
            (true, true) => leftNumber.CompareTo(rightNumber),
            (true, false) => -1,
            (false, true) => 1,
            _ => string.CompareOrdinal(left, right),
        };

    private static bool Number(ReadOnlySpan<char> text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
}

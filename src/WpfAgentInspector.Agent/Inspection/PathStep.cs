namespace WpfAgentInspector.Agent.Inspection;

internal enum PathStepKind
{
    Member,
    Qualified,
    Index,
    CurrentItem,
}

internal sealed record PathStep(PathStepKind Kind, string Text)
{
    private static readonly char[] MemberEnds = ['.', '/', '['];

    public static List<PathStep> Parse(string path)
    {
        var steps = new List<PathStep>();
        var position = 0;

        while (position < path.Length)
            position = Next(path, position, steps);

        return steps;
    }

    private static int Next(string path, int start, List<PathStep> steps) => path[start] switch
    {
        '.' or ' ' => start + 1,
        '/' => Add(steps, new PathStep(PathStepKind.CurrentItem, string.Empty), start + 1),
        '(' => Enclosed(path, start, ')', PathStepKind.Qualified, steps),
        '[' => Enclosed(path, start, ']', PathStepKind.Index, steps),
        _ => Member(path, start, steps),
    };

    private static int Member(string path, int start, List<PathStep> steps)
    {
        var found = path.IndexOfAny(MemberEnds, start);
        var end = found < 0 ? path.Length : found;

        return Add(steps, new PathStep(PathStepKind.Member, path.Substring(start, end - start).Trim()), end);
    }

    private static int Enclosed(string path, int start, char close, PathStepKind kind, List<PathStep> steps)
    {
        var found = path.IndexOf(close, start);
        var end = found < 0 ? path.Length : found;

        return Add(steps, new PathStep(kind, path.Substring(start + 1, end - start - 1).Trim()), end + 1);
    }

    private static int Add(List<PathStep> steps, PathStep step, int next)
    {
        steps.Add(step);

        return next;
    }
}

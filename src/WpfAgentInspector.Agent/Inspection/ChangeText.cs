namespace WpfAgentInspector.Agent.Inspection;

internal sealed record UiChange(List<string> Roots, StateDiff Tree, int Skipped)
{
    public string? State { get; init; }

    public bool Quiet => State is null && Roots.Count is 0 && Tree.OnlyFocus && Skipped is 0;
}

internal static class ChangeText
{
    private const int MaxLines = 6;
    private const int MaxTexts = 3;
    private const int TextLimit = 40;
    private const int Shown = 40;

    private static readonly string Limit = RootReader.Limit.ToString(CultureInfo.InvariantCulture);

    public static string Compact(UiChange change)
    {
        var lines = Acted(change);

        lines.AddRange(Capped(change.Roots, MaxLines - lines.Count));
        lines.AddRange(change.Tree.Texts.Take(Math.Min(MaxTexts, MaxLines - 1 - lines.Count)).Select(Text));
        lines.Add(Count(change) + (change.Tree.Nothing ? string.Empty : " (diff=true lists them)") + CutNote(change.Tree) + Missed(change.Skipped));

        return string.Join("\n", lines);
    }

    public static string Full(UiChange change)
    {
        List<string> lines = [.. Acted(change), .. change.Roots, Count(change) + Missed(change.Skipped)];

        lines.AddRange(change.Tree.Removed.Take(Shown).Select(static state => "- " + state.Line()));
        lines.AddRange(change.Tree.Added.Take(Shown).Select(static state => "+ " + state.Line()));

        if (change.Tree.Cut)
            lines.Add("(partial: a window has more than " + Limit + " nodes, so a change further down is not compared)");

        return string.Join("\n", lines);
    }

    public static string Missed(int skipped) =>
        skipped is 0 ? string.Empty : " - " + Number(skipped) + " window(s) or popup(s) not compared: their UI thread did not answer within 2 s";

    private static List<string> Acted(UiChange change) => change.State is { } state ? [state] : [];

    private static List<string> Capped(List<string> roots, int room) =>
        roots.Count < room ? roots : [.. roots.Take(room - 2), "and " + Number(roots.Count - room + 2) + " more windows or popups opened or closed (diff=true lists them)"];

    private static string Count(UiChange change) => change switch
    {
        { Tree.Nothing: false } => "changed: +" + Number(change.Tree.Added.Count) + " -" + Number(change.Tree.Removed.Count),
        { Skipped: > 0 } or { Tree.Cut: true } => "changed: nothing seen",
        { Roots.Count: > 0 } or { State: not null } => "changed: nothing else",
        _ => "changed: nothing in windows, texts, sizes or visibility",
    };

    private static string CutNote(StateDiff tree) =>
        tree.Cut ? " - a window with more than " + Limit + " elements is only watched for opening and closing (diff=true compares its first " + Limit + ")" : string.Empty;

    private static string Text(TextChange change) =>
        "text: " + change.After.Identity() + " " + Quoted(change.Before) + " -> " + Quoted(change.After);

    private static string Quoted(ElementState state) => Texts.Quote(state.Text ?? string.Empty, TextLimit);

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}

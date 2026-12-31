using System.Collections.Frozen;

namespace WpfAgentInspector.Server.Recording;

internal sealed class SuppliedTexts
{
    private const char ListSeparator = '\u001F';
    private const string Withheld = " (the rest of the answer is left out: it can hold the text you passed)\nremedy: do this step by hand to see why; the steps after it did not run";

    private const int TellingLength = 8;

    private readonly FrozenDictionary<int, string[]> texts;

    private SuppliedTexts(FrozenDictionary<int, string[]> texts) => this.texts = texts;

    public static SuppliedTexts None { get; } = new([]);

    public static SuppliedTexts For(IReadOnlyList<RecordedStep> steps, IReadOnlyList<string?> entries)
    {
        var given = entries.Index()
            .Select(static entry => Parsed(entry.Index + 1, entry.Item))
            .GroupBy(static pair => pair.Key, static pair => pair.Value)
            .ToFrozenDictionary(static group => group.Key, static group => group.ToArray());
        var open = steps.Index().Where(static entry => LeftOut(entry.Item).Count > 0).Select(static entry => KeyValuePair.Create(entry.Index + 1, entry.Item)).ToList();

        if (given.Keys.Except(open.Select(static entry => entry.Key)).Order().ToList() is [var stray, ..])
            throw SuppliedTextErrors.NotNeeded(stray, open.ConvertAll(static entry => entry.Key));

        if (open.FindAll(entry => !Fits(entry.Value, given.GetValueOrDefault(entry.Key, []))) is { Count: > 0 } missing)
            throw SuppliedTextErrors.Needed(missing);

        return new SuppliedTexts(given);
    }

    public static IReadOnlyList<string> LeftOut(RecordedStep step) =>
        step.Blocker is StepBuilder.Unrecorded ? [.. step.Arguments.Where(static pair => pair.Value is RecordedStep.Redacted).Select(static pair => pair.Key)] : [];

    public RecordedStep Fill(int number, RecordedStep step)
    {
        if (!texts.TryGetValue(number, out var given))
            return step;

        var values = new Queue<string>(IsList(step) ? [string.Join(ListSeparator, given)] : given);

        return step with
        {
            Blocker = StepBuilder.Unstable(step),
            Arguments = [.. step.Arguments.Select(pair => pair.Value is RecordedStep.Redacted ? KeyValuePair.Create(pair.Key, values.Dequeue()) : pair)],
        };
    }

    public string Hide(int number, string answer) =>
        texts.ContainsKey(number) || texts.Values.Any(given => Array.Exists(given, text => Shows(answer, text)))
            ? Outcome(answer) + Withheld
            : answer;

    private static bool Shows(string answer, string text)
    {
        var start = string.Concat(Unescaped(text).TakeWhile(static character => !char.IsControl(character)).Take(TellingLength));

        return start.Length is 0 || Unescaped(answer).Contains(start, StringComparison.OrdinalIgnoreCase);
    }

    private static string Unescaped(string text) => text.Replace("\\", string.Empty, StringComparison.Ordinal);

    private static string Outcome(string answer) =>
        answer.StartsWith("ERROR ", StringComparison.Ordinal) && answer.IndexOf(':', StringComparison.Ordinal) is > 0 and var end ? answer[..end] : "failed";

    private static KeyValuePair<int, string> Parsed(int position, string? entry) =>
        entry?.Split('=', 2) is [var number, { Length: > 0 } text] && int.TryParse(number, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out var step)
            ? KeyValuePair.Create(step, text)
            : throw SuppliedTextErrors.Malformed(position);

    private static bool Fits(RecordedStep step, string[] values) => IsList(step) ? values.Length > 0 : values.Length == LeftOut(step).Count;

    private static bool IsList(RecordedStep step) => LeftOut(step) is ["args"];
}

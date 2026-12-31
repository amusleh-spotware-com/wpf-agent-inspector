namespace WpfAgentInspector.Server.Recording;

internal static class SuppliedTextErrors
{
    private const string Invalid = "InvalidArgument";

    public static ServerException Malformed(int position) =>
        new(Invalid, "texts= entry " + Number(position) + " is not <step number>=<text>", "pass texts=[\"10=<text>\"] with the step number record action=read or the exported file shows");

    public static ServerException NotNeeded(int step, IReadOnlyList<int> open) =>
        new(Invalid, "step " + Number(step) + " takes no text from texts=, so no step ran", open is [] ? "drop texts=: no step of this flow left a text out" : "the steps that left a text out: " + string.Join(", ", open.Select(Number)));

    public static ServerException Needed(IReadOnlyList<KeyValuePair<int, RecordedStep>> missing) =>
        new(
            "TextNeeded",
            "texts= must give what these steps did not record, so no step ran:" + string.Concat(missing.Select(static entry => "\n" + Number(entry.Key) + " " + entry.Value.Render())),
            "pass texts=[" + string.Join(", ", missing.SelectMany(Entries)) + "] with the real text after each =; repeat the number for each argument of a method");

    public static ServerException OnlyForReplay() =>
        new(Invalid, "texts= belongs to action=replay", "drop texts=, or pass action=replay");

    private static IEnumerable<string> Entries(KeyValuePair<int, RecordedStep> entry) =>
        SuppliedTexts.LeftOut(entry.Value).Select(name => "\"" + Number(entry.Key) + "=<" + name + ">\"");

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}

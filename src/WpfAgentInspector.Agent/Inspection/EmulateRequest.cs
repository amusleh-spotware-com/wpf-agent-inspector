using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record EmulateRequest
{
    public double? Width { get; private init; }

    public double? Height { get; private init; }

    public double? Scale { get; private init; }

    public double? Text { get; private init; }

    public CultureInfo? Culture { get; private init; }

    public string? Theme { get; private init; }

    public string? Replace { get; private init; }

    public bool Reset { get; private init; }

    public bool HasSettings => Width is not null || Height is not null || Scale is not null || Text is not null || Culture is not null || Theme is not null;

    public static EmulateRequest From(CommandArguments arguments)
    {
        var replace = arguments.Text("replace");

        return new EmulateRequest
        {
            Width = Within(arguments, "width", 100, 10000),
            Height = Within(arguments, "height", 100, 10000),
            Scale = Within(arguments, "scale", 1, 3),
            Text = Within(arguments, "text", 1, 2),
            Culture = arguments.Text("culture") is { Length: > 0 } name ? CultureOf(name) : null,
            Theme = replace is { Length: > 0 } ? arguments.Required("theme") : arguments.Text("theme"),
            Replace = replace,
            Reset = arguments.Flag("reset"),
        };
    }

    private static double? Within(CommandArguments arguments, string name, double minimum, double maximum) => arguments.Number(name) switch
    {
        null => null,
        { } value when value >= minimum && value <= maximum => value,
        { } value => throw AgentErrors.Invalid(name, value.ToString(CultureInfo.InvariantCulture), Texts.Invariant($"a number from {minimum} to {maximum}")),
    };

    private static CultureInfo CultureOf(string name)
    {
        try
        {
            return CultureInfo.GetCultureInfo(name);
        }
        catch (CultureNotFoundException)
        {
            throw AgentErrors.Invalid("culture", name, "a culture name like de-DE");
        }
    }
}

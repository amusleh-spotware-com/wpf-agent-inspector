namespace WpfAgentInspector.Boot;

public sealed record BootRequest(string Mode, string Agent, string Config, string Type, string Method, string Argument, string Log)
{
    public const char Separator = '\n';

    public bool IsFramework => string.Equals(Mode, "framework", StringComparison.Ordinal);

    public static BootRequest? Parse(string text)
    {
        var parts = text.Split(Separator);

        return parts.Length is 7 ? new BootRequest(parts[0], parts[1], parts[2], parts[3], parts[4], parts[5], parts[6]) : null;
    }

    public string Render() => string.Join(Separator, Mode, Agent, Config, Type, Method, Argument, Log);
}

using System.Reflection;

namespace WpfAgentInspector.Server.Install;

internal static class SkillAsset
{
    private const string ResourceName = "WpfAgentInspector.Server.Assets.SKILL.md";

    private static readonly Lazy<string> Text = new(Load);

    public static string Read() => Text.Value;

    private static string Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("embedded resource '" + ResourceName + "' is missing");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var buffer = new char[stream.Length];
        var length = reader.ReadBlock(buffer, 0, buffer.Length);

        return new string(buffer, 0, length);
    }
}

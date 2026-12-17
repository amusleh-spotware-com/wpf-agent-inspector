using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace WpfAgentInspector.UnitTests;

public sealed partial class CensusUnitTests
{
    private const string Ratchet = "untested-server-types.txt";

    [Fact]
    public void EveryServerType_IsReferencedByAUnitTest_OrListedInTheShrinkingRatchet()
    {
        var sources = string.Join('\n', Directory.EnumerateFiles(Path.Combine(Root(), "tests", "WpfAgentInspector.UnitTests"), "*.cs", SearchOption.AllDirectories).Select(File.ReadAllText));
        var untested = ServerTypes().Where(name => !Regex.IsMatch(sources, @"\b" + name + @"\b")).ToHashSet(StringComparer.Ordinal);
        var allowed = File.ReadAllLines(Path.Combine(Root(), "tests", Ratchet)).Where(static line => line.Length > 0 && !line.StartsWith('#')).ToHashSet(StringComparer.Ordinal);

        Assert.True(untested.SetEquals(allowed), "new untested types (write a unit test): " + string.Join(", ", untested.Except(allowed)) + " | tested or gone, remove from tests/" + Ratchet + ": " + string.Join(", ", allowed.Except(untested)));
    }

    private static IEnumerable<string> ServerTypes() =>
        typeof(WpfAgentInspector.Server.ArgumentCheck).Assembly.GetTypes()
            .Where(static type => type is { DeclaringType: null, Namespace: { } space } && IsServerCode(space) && IsHandWritten(type))
            .Select(static type => type.Name.Split('`')[0])
            .Distinct(StringComparer.Ordinal);

    private static bool IsServerCode(string space) =>
        space.StartsWith("WpfAgentInspector.Server", StringComparison.Ordinal) && !space.EndsWith(".Tools", StringComparison.Ordinal);

    private static bool IsHandWritten(Type type) =>
        type.GetCustomAttribute<CompilerGeneratedAttribute>() is null && !GeneratedName().IsMatch(type.Name);

    internal static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "WpfAgentInspector.slnx")))
            directory = directory.Parent;

        return directory?.FullName ?? throw new InvalidOperationException("WpfAgentInspector.slnx not found above the test binaries");
    }

    [GeneratedRegex(@"[<>]|^__|Program$")]
    private static partial Regex GeneratedName();
}

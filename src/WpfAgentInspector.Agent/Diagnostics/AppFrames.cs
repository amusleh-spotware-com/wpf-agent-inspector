using System.Diagnostics;
using System.Reflection;
using System.Windows.Threading;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Diagnostics;

internal static class AppFrames
{
    private const int Shown = 2;
    private const int Reach = 6;

    private static readonly string[] Platform =
    [
        "System,", "System.", "mscorlib,", "netstandard,", "Microsoft.", "WindowsBase,",
        "PresentationFramework", "PresentationCore,", "PresentationUI,", "UIAutomation",
    ];

    public static string Caller()
    {
        var frames = OfApp(new StackTrace(fNeedFileInfo: false).GetFrames());
        var setter = frames.FindIndex(static method => method.IsSpecialName && method.Name.StartsWith("set_", StringComparison.Ordinal));

        return frames.Count is 0 ? "no app code on the stack" : string.Join(" < ", frames.Skip(Math.Max(setter, 0)).Take(Shown).Select(Name));
    }

    public static string Name(MethodBase method)
    {
        var type = method.DeclaringType!;
        var name = Written(method.Name) ?? method.Name;

        while (type.DeclaringType is { } outer && type.Name[0] is '<')
        {
            name = Written(type.Name) ?? name;
            type = outer;
        }

        return ValueText.TypeName(type) + "." + name;
    }

    private static List<MethodBase> OfApp(StackFrame?[] frames)
    {
        var found = new List<MethodBase>(Reach);

        foreach (var frame in frames)
        {
            if (frame?.GetMethod() is not { DeclaringType: { } type } method)
                continue;

            if (found.Count >= Reach || (type == typeof(Dispatcher) && method.Name is "PushFrame" or "PushFrameImpl"))
                break;

            if (IsApp(type.Assembly))
                found.Add(method);
        }

        return found;
    }

    private static bool IsApp(Assembly assembly) =>
        assembly != typeof(AppFrames).Assembly
        && assembly.FullName is { } name
        && !Platform.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal));

    private static string? Written(string compiled) =>
        compiled[0] is '<' && compiled.IndexOf('>') is > 1 and var close ? compiled.Substring(1, close - 1) : null;
}

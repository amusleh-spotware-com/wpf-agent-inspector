using System.Reflection;

namespace WpfLens.Server.Updates;

internal static class UpdateSettings
{
    private static readonly TimeSpan Window = TimeSpan.FromHours(24);

    public static string Informational { get; } =
        typeof(UpdateSettings).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";

    public static string Version => Informational.IndexOf('+') is var plus and >= 0 ? Informational[..plus] : Informational;

    public static bool Enabled() => !string.Equals(Environment.GetEnvironmentVariable("WPFLENS_UPDATE"), "0", StringComparison.Ordinal);

    public static string Home() =>
        Environment.GetEnvironmentVariable("WPFLENS_HOME") is { Length: > 0 } home ? home : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    public static UpdateRequest? Requested() =>
        Enabled() && ReleaseVersion.TryParse(Informational, out var running)
            ? new UpdateRequest(running, Path.Combine(Home(), ".wpflens", "update"), Endpoint(), Window)
            : null;

    private static string Endpoint() =>
        Environment.GetEnvironmentVariable("WPFLENS_UPDATE_URL") is { Length: > 0 } overridden ? overridden : UpdateCheck.DefaultEndpoint;
}

internal static class UpdateBanner
{
    private static string? pending;

    public static void Publish(string? notice) => Interlocked.Exchange(ref pending, notice);

    public static string Append(string text) => Interlocked.Exchange(ref pending, null) is { } notice ? text + "\n" + notice : text;
}

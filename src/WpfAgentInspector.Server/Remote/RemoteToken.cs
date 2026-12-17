using System.Buffers.Text;
using System.Security.Cryptography;

namespace WpfAgentInspector.Server.Remote;

internal static class RemoteToken
{
    private const string Scheme = "Bearer ";
    private const int TokenBytes = 32;

    public static string DefaultFile() => Path.Combine(Updates.UpdateSettings.Home(), ".wpf-agent-inspector", "remote.token");

    public static async Task<string> ResolveAsync(string? token, string? file, CancellationToken cancellationToken)
    {
        if (token is { Length: > 0 })
            return token;

        var path = file ?? DefaultFile();

        if (File.Exists(path) && (await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false)).Trim() is { Length: > 0 } stored)
            return stored;

        var created = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes));

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, created, cancellationToken).ConfigureAwait(false);

        return created;
    }

    public static string Header(string token) => Scheme + token;

    public static bool Matches(string? header, string token) =>
        header is { } value && value.StartsWith(Scheme, StringComparison.Ordinal)
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(value[Scheme.Length..]), Encoding.UTF8.GetBytes(token));
}

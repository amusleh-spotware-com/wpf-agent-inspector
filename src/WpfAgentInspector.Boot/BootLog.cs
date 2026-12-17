using System.Globalization;

namespace WpfAgentInspector.Boot;

internal static class BootLog
{
    public static void Write(string? path, string message)
    {
        if (string.IsNullOrEmpty(path))
            return;

        try
        {
            File.AppendAllText(path, DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture) + " " + message + Environment.NewLine);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    public static uint Fail(BootRequest request, uint code, int status)
    {
        Write(request.Log, BootCodes.Describe(code) + " (status 0x" + status.ToString("X8", CultureInfo.InvariantCulture) + ")");

        return code;
    }
}

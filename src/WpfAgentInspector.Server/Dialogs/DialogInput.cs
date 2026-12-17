using WpfAgentInspector.Server.Native;

namespace WpfAgentInspector.Server.Dialogs;

internal static class DialogInput
{
    private const uint SetText = 0x000C;
    private const uint GetText = 0x000D;
    private const uint Character = 0x0102;
    private const uint AbortIfHung = 0x0002 | 0x0001;
    private const uint MessageDeadline = 2000;
    private const int TextCapacity = 1024;

    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(150);

    public static async Task TypeAsync(string title, nint edit, string input, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + Settle;
        var held = 0;

        while (held < 2)
        {
            if (DateTime.UtcNow > deadline)
                throw Busy(title, "did not keep the input within 3 s", "retry once the dialog has finished opening, or check the app with app_info");

            held = Read(edit) == input ? held + 1 : Retype(title, edit, input);
            await Task.Delay(Poll, cancellationToken).ConfigureAwait(false);
        }
    }

    public static unsafe string Read(nint edit)
    {
        var buffer = stackalloc char[TextCapacity];

        return Win32.SendMessageTimeout(edit, GetText, TextCapacity, buffer, AbortIfHung, MessageDeadline, out var copied) is 0 ? string.Empty : new string(buffer, 0, (int)copied);
    }

    private static int Retype(string title, nint edit, string input)
    {
        if (Win32.SendMessageTimeout(edit, SetText, 0, string.Empty, AbortIfHung, MessageDeadline, out _) is 0)
            throw Busy(title, "did not take the input within 2 s - the app is not pumping messages", "retry, or check the app with app_info");

        foreach (var character in input)
            Win32.PostMessage(edit, Character, character, 0);

        return 0;
    }

    private static ServerException Busy(string title, string problem, string remedy) => new("DialogBusy", "\"" + title + "\" " + problem, remedy);
}

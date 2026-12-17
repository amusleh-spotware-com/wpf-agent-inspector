using WpfAgentInspector.Server.Native;

namespace WpfAgentInspector.Server.Dialogs;

internal sealed record NativeDialog(nint Handle, string Title, IReadOnlyList<string> Texts, IReadOnlyList<ChildWindow> Buttons, ChildWindow? Input);

internal static class NativeDialogs
{
    private const string DialogClass = "#32770";
    private const uint Command = 0x0111;
    private const uint SetText = 0x000C;
    private const uint GetText = 0x000D;
    private const int TextCapacity = 1024;

    private static readonly TimeSpan InputSettle = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan InputPoll = TimeSpan.FromMilliseconds(150);
    private const uint AbortIfHung = 0x0002 | 0x0001;
    private const uint InputDeadline = 2000;
    private const int FileNameCombo = 0x047C;
    private const int FileNameEdit = 0x0480;

    public static List<NativeDialog> ShownBy(int processId) =>
        [.. WindowScan.All().Where(window => window.ProcessId == processId && window.Visible && window.ClassName == DialogClass).Select(static window => Read(window.Handle, window.Title))];

    public static NativeDialog Read(nint handle, string title)
    {
        var children = DialogScan.Children(handle);
        var edits = children.Where(static child => child.ClassName == "Edit").ToList();
        var input = edits.FirstOrDefault(IsFileName) ?? edits.FirstOrDefault(InEditableComboBox) ?? edits.FirstOrDefault(static edit => edit.Text.Length > 0) ?? edits.FirstOrDefault();

        return new NativeDialog(handle, title, [.. children.Where(static child => child.ClassName == "Static" && child.Text.Length > 0).Select(static child => child.Text)], [.. children.Where(static child => child.ClassName == "Button" && child.Text.Length > 0)], input);
    }

    public static string Render(int processId, IReadOnlyList<NativeDialog> dialogs) =>
        dialogs.Count is 0
            ? "0 dialogs - pid " + processId.ToString(CultureInfo.InvariantCulture) + " shows no MessageBox or common dialog"
            : string.Join('\n', [Count(dialogs.Count), .. dialogs.Select(Describe)]);

    public static async Task<string> ClickAsync(NativeDialog dialog, string button, string? input, CancellationToken cancellationToken)
    {
        var target = dialog.Buttons.FirstOrDefault(candidate => Plain(candidate.Text).Equals(Plain(button), StringComparison.OrdinalIgnoreCase))
            ?? throw new ServerException("InvalidArgument", "\"" + dialog.Title + "\" has no button '" + button + "' - it has " + Buttons(dialog), "pass one of those as button=");

        if (!Win32.IsWindowEnabled(target.Handle))
            throw new ServerException("InvalidArgument", "'" + Plain(target.Text) + "' in \"" + dialog.Title + "\" is disabled", "fill what the dialog needs first (input= for a file name), then click it");

        if (input is not null && dialog.Input is { } edit)
            await TypeAsync(dialog, edit, input, cancellationToken).ConfigureAwait(false);

        Win32.PostMessage(dialog.Handle, Command, Win32.GetDlgCtrlID(target.Handle), target.Handle);

        return "clicked " + Plain(target.Text) + " in \"" + dialog.Title + "\"";
    }

    public static string Plain(string text) => text.Replace("&&", "\u0001", StringComparison.Ordinal).Replace("&", string.Empty, StringComparison.Ordinal).Replace('\u0001', '&').Trim();

    private static string Describe(NativeDialog dialog) =>
        "\"" + dialog.Title + "\"" + string.Concat(dialog.Texts.Select(static text => "\n  text: " + text)) + (dialog.Input is { } edit ? "\n  input: \"" + edit.Text + "\"" : string.Empty) + "\n  buttons: " + Buttons(dialog);

    private static string Buttons(NativeDialog dialog) => string.Join(", ", dialog.Buttons.Select(static button => Plain(button.Text)));

    private static string Count(int count) => count.ToString(CultureInfo.InvariantCulture) + (count is 1 ? " dialog" : " dialogs");

    private static bool IsFileName(ChildWindow edit)
    {
        for (var window = edit.Handle; window != 0; window = Win32.GetParent(window))
        {
            if (Win32.GetDlgCtrlID(window) is FileNameCombo or FileNameEdit)
                return true;
        }

        return false;
    }

    private static bool InEditableComboBox(ChildWindow edit) => DialogScan.ClassOf(Win32.GetParent(edit.Handle)) == "ComboBox";

    private static async Task TypeAsync(NativeDialog dialog, ChildWindow edit, string input, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + InputSettle;
        var held = 0;

        while (held < 2)
        {
            if (DateTime.UtcNow > deadline)
                throw new ServerException("DialogBusy", "\"" + dialog.Title + "\" did not keep the input within 3 s", "retry once the dialog has finished opening, or check the app with app_info");

            if (Read(edit.Handle) == input)
                held++;
            else if (Win32.SendMessageTimeout(edit.Handle, SetText, 0, input, AbortIfHung, InputDeadline, out _) is 0)
                throw new ServerException("DialogBusy", "\"" + dialog.Title + "\" did not take the input within 2 s - the app is not pumping messages", "retry, or check the app with app_info");
            else
                held = 0;

            await Task.Delay(InputPoll, cancellationToken).ConfigureAwait(false);
        }
    }

    private static unsafe string Read(nint edit)
    {
        var buffer = stackalloc char[TextCapacity];

        return Win32.SendMessageTimeout(edit, GetText, TextCapacity, buffer, AbortIfHung, InputDeadline, out var copied) is 0 ? string.Empty : new string(buffer, 0, (int)copied);
    }
}

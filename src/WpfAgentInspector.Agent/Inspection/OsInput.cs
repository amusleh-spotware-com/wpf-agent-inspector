using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal static class OsInput
{
    private static readonly int InputSize = Marshal.SizeOf<NativeMethods.NativeInput>();

    public static void Activate(object target)
    {
        if (target is not DependencyObject dependency || Window.GetWindow(dependency) is not { } window)
            return;

        var handle = new WindowInteropHelper(window).Handle;

        if (NativeMethods.GetForegroundWindow() != handle)
        {
            Send([Key(NativeMethods.VirtualMenu, 0), Key(NativeMethods.VirtualMenu, NativeMethods.KeyUp)]);
            NativeMethods.SetForegroundWindow(handle);
        }

        window.Activate();
    }

    public static string Type(string text)
    {
        var inputs = new List<NativeMethods.NativeInput>(text.Length * 2);

        foreach (var character in text)
        {
            inputs.Add(Unicode(character, NativeMethods.KeyUnicode));
            inputs.Add(Unicode(character, NativeMethods.KeyUnicode | NativeMethods.KeyUp));
        }

        Send([.. inputs]);

        return "typed " + text.Length.ToString(CultureInfo.InvariantCulture) + " chars";
    }

    public static string Press(KeyChord chord)
    {
        var modifiers = Modifiers(chord.Modifiers).ToArray();
        var key = (ushort)KeyInterop.VirtualKeyFromKey(chord.Key);
        var inputs = new List<NativeMethods.NativeInput>();

        inputs.AddRange(modifiers.Select(static code => Key(code, 0)));
        inputs.Add(Key(key, 0));
        inputs.Add(Key(key, NativeMethods.KeyUp));
        inputs.AddRange(Enumerable.Reverse(modifiers).Select(static code => Key(code, NativeMethods.KeyUp)));
        Send([.. inputs]);

        return "pressed " + chord;
    }

    public static void Send(NativeMethods.NativeInput[] inputs)
    {
        if (NativeMethods.SendInput((uint)inputs.Length, inputs, InputSize) != inputs.Length)
            throw AgentErrors.Failed("Windows rejected the synthesized input (error " + Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture) + ") - the desktop may be locked or owned by an elevated window", "use mode=wpf, which needs no desktop");
    }

    public static NativeMethods.NativeInput Mouse(uint flags, int data = 0) =>
        new() { Type = NativeMethods.InputMouse, Data = new NativeMethods.NativeInputUnion { Mouse = new NativeMethods.NativeMouseInput { Flags = flags, Data = unchecked((uint)data) } } };

    private static IEnumerable<ushort> Modifiers(ModifierKeys modifiers)
    {
        if (modifiers.HasFlag(ModifierKeys.Control))
            yield return 0x11;

        if (modifiers.HasFlag(ModifierKeys.Shift))
            yield return 0x10;

        if (modifiers.HasFlag(ModifierKeys.Alt))
            yield return NativeMethods.VirtualMenu;

        if (modifiers.HasFlag(ModifierKeys.Windows))
            yield return 0x5B;
    }

    private static NativeMethods.NativeInput Key(ushort virtualKey, uint flags) =>
        new() { Type = NativeMethods.InputKeyboard, Data = new NativeMethods.NativeInputUnion { Keyboard = new NativeMethods.NativeKeyboardInput { VirtualKey = virtualKey, Flags = flags } } };

    private static NativeMethods.NativeInput Unicode(char character, uint flags) =>
        new() { Type = NativeMethods.InputKeyboard, Data = new NativeMethods.NativeInputUnion { Keyboard = new NativeMethods.NativeKeyboardInput { ScanCode = character, Flags = flags } } };
}

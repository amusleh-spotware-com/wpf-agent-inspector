using System.ComponentModel;
using ModelContextProtocol.Server;

namespace WpfAgentInspector.Server.Tools;

[McpServerToolType]
public static class EmulateTools
{
    [McpServerTool(Name = "emulate"), Description("Show the running app at another window size, layout scale, culture, theme or text length without editing settings files or restarting it, then call audit_ui to find what clips or overflows. The answer lists everything emulated now with its original value; without a setting it only reports. reset=true puts every original value back. High contrast is a Windows-wide setting and cannot be emulated.")]
    public static Task<string> Emulate(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description("The window, or any element in it; default the main window. Same selectors as get_tree.")] string? element = null,
        [Description("Window width, 100-10000; a maximized window is restored first.")] double? width = null,
        [Description("Window height, 100-10000.")] double? height = null,
        [Description("Layout scale 1.0-3.0 of the window's content; the monitor DPI the app reads stays the same.")] double? scale = null,
        [Description("Culture name such as de-DE for every UI thread and window.")] string? culture = null,
        [Description("ResourceDictionary to swap into the application resources: Themes/Dark.xaml, or /Assembly;component/Themes/Dark.xaml.")] string? theme = null,
        [Description("Part of the Source of the merged dictionary theme= replaces; omit when the app merges only one.")] string? replace = null,
        [Description("Lengthen the visible texts by this factor, 1.0-2.0, as a translation would.")] double? text = null,
        [Description("Restore every original value, in all windows.")] bool reset = false,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "emulate", new ToolArguments().Add("element", element).Add("width", width).Add("height", height).Add("scale", scale).Add("culture", culture).Add("theme", theme).Add("replace", replace).Add("text", text).Add("reset", reset), cancellationToken);
}

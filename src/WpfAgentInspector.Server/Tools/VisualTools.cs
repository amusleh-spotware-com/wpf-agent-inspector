using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace WpfAgentInspector.Server.Tools;

[McpServerToolType]
public static class VisualTools
{
    [McpServerTool(Name = "screenshot", ReadOnly = true), Description("Render one element or window to PNG from inside the app - exact pixels of that element only, no desktop, no overlapping windows, works while the app is behind others. Answers the image, or saves it with path= and answers only the line. Prefer get_tree / get_properties for facts; use this to judge visuals.")]
    public static async Task<CallToolResult> Screenshot(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description(Text.Element)] string? element = null,
        [Description("Longest side in pixels, default 1600.")] int? maxSize = null,
        [Description("Save the PNG to this file instead of returning it.")] string? path = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var reply = await gateway.SendAsync(app, "screenshot", new ToolArguments().Add("element", element).Add("maxSize", maxSize), cancellationToken).ConfigureAwait(false);

            if (!reply.Succeeded || reply.Binary is null)
                return Result(reply.Text);

            return path is { Length: > 0 }
                ? Result(reply.Text + "\nsaved " + await SaveAsync(path, reply.Binary, cancellationToken).ConfigureAwait(false))
                : new CallToolResult { Content = [new TextContentBlock { Text = reply.Text }, ImageContentBlock.FromBytes(reply.Binary, "image/png")] };
        }
        catch (ServerException exception)
        {
            return Result(exception.Render());
        }
    }

    [McpServerTool(Name = "highlight"), Description("Draw a red box over an element in the running app for a few seconds, so a human watching sees which element you mean.")]
    public static Task<string> Highlight(
        AgentGateway gateway,
        [Description(Text.RequiredElement)] string element,
        [Description(Text.App)] string? app = null,
        [Description("Seconds, 1-60, default 3.")] int? seconds = null,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "highlight", new ToolArguments().Add("element", element).Add("seconds", seconds), cancellationToken);

    [McpServerTool(Name = "get_layout", ReadOnly = true), Description("Layout facts of an element: actual, desired and render size, width/height/min/max, margin, padding, alignment, visibility, layout slot and clip (says when it is clipped), transforms, its rectangle in the window and on screen, and its Grid/Canvas/Dock placement. Use to explain why something is cut off, misplaced or invisible.")]
    public static Task<string> GetLayout(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description(Text.Element)] string? element = null,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "get_layout", new ToolArguments().Add("element", element), cancellationToken);

    [McpServerTool(Name = "get_xaml", ReadOnly = true), Description("The live element serialized back to XAML with XamlWriter, or its control template with template=true - the markup as it exists at runtime, after styles and code changed it.")]
    public static Task<string> GetXaml(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description(Text.Element)] string? element = null,
        [Description("Serialize the control template instead.")] bool template = false,
        [Description("Character limit, default 8000.")] int? maxChars = null,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "get_xaml", new ToolArguments().Add("element", element).Add("template", template).Add("maxChars", maxChars), cancellationToken);

    private static async Task<string> SaveAsync(string path, byte[] png, CancellationToken cancellationToken)
    {
        var full = Path.GetFullPath(path);

        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await File.WriteAllBytesAsync(full, png, cancellationToken).ConfigureAwait(false);

        return full;
    }

    private static CallToolResult Result(string text) => new() { Content = [new TextContentBlock { Text = text }] };
}

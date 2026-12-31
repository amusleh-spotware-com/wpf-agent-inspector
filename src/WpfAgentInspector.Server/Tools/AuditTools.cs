using System.ComponentModel;
using ModelContextProtocol.Server;

namespace WpfAgentInspector.Server.Tools;

[McpServerToolType]
public static class AuditTools
{
    [McpServerTool(Name = "audit_ui", ReadOnly = true), Description("Check what a screenshot hides, before calling UI work done: clipped text (a TextBlock whose text needs more room than it has - long labels, translations), elements that extend past the window, off-theme colours (a brush whose colour is in no resource dictionary of the app - an invented colour instead of a theme resource) grouped by colour with its uses - a colour that arrives through a data binding counts as a theme colour - buttons with no text, AutomationProperties.Name or ToolTip, enabled buttons, text boxes, combo boxes and sliders whose centre another element of the window covers, so a user's click there does not reach them, and text contrast by WCAG 2.2 (4.5:1, large text 3:1) of every enabled TextBlock against the colour painted behind it: a pass is silent, a fail names both colours and the ratio, and needs review counts text on a gradient, image, effect or overlap. Scans every visible window, or element= only.")]
    public static Task<string> AuditUi(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description("Audit this element's subtree only; default every visible window.")] string? element = null,
        [Description("Findings listed per category, default 20.")] int? max = null,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "audit_ui", new ToolArguments().Add("element", element).Add("max", max), cancellationToken);

    [McpServerTool(Name = "get_datacontext", ReadOnly = true), Description("An element's view model: the DataContext type, whether it implements INotifyPropertyChanged, which ancestor set it, and every public property with its live value - an ICommand shows CanExecute. Use when a binding shows the wrong value or a button does nothing, instead of guessing the view model's state from XAML.")]
    public static Task<string> GetDataContext(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description(Text.Element)] string? element = null,
        [Description("Property name contains this, case-insensitive.")] string? filter = null,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "get_datacontext", new ToolArguments().Add("element", element).Add("filter", filter), cancellationToken);
}

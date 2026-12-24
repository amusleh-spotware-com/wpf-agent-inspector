using System.Reflection;
using System.Windows;
using System.Windows.Controls;

namespace WpfAgentInspector.Agent.Inspection;

internal static class ContextMenus
{
    private const double KeyboardPosition = -1;

    private static readonly PropertyInfo? Service = typeof(FrameworkElement).GetProperty("PopupControlService", BindingFlags.Static | BindingFlags.NonPublic);
    private static readonly MethodInfo? RaiseOpening = Service?.PropertyType.GetMethod("RaiseContextMenuOpeningEvent", BindingFlags.Instance | BindingFlags.NonPublic, null, [typeof(IInputElement), typeof(double), typeof(double), typeof(bool)], null);

    public static string Open(IInputElement source)
    {
        if (RaiseOpening is null || Service?.GetValue(null) is not { } service)
            return " - this WPF version does not let the agent open a ContextMenu; use mode=os";

        var isTaken = RaiseOpening.Invoke(service, [source, KeyboardPosition, KeyboardPosition, false]) is true;

        return PointerTarget.SelfAndAncestors(source).FirstOrDefault(static node => ContextMenuService.GetContextMenu(node) is { IsOpen: true }) is { } owner ? " and opened the ContextMenu of " + Describe.Short(owner)
            : isTaken ? " - ContextMenuOpening was handled by the control or the app"
            : " - no ContextMenu opened: neither it nor its ancestors have an enabled one";
    }
}

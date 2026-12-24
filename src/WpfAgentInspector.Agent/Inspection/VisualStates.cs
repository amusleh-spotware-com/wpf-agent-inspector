using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record StateGroup(FrameworkElement Element, FrameworkElement Root, VisualStateGroup Group)
{
    public string Name => Group.Name is { Length: > 0 } name ? name : "(unnamed)";

    public IEnumerable<VisualState> States => Group.States.OfType<VisualState>();

    public bool GoTo(string state) =>
        ReferenceEquals(Element, Root) ? VisualStateManager.GoToElementState(Root, state, false) : VisualStateManager.GoToState(Element, state, false);

    public string Line() =>
        "visual states " + Name + ": " + string.Join(", ", States.Select(state => state.Name + (ReferenceEquals(state, Group.CurrentState) ? " (current)" : string.Empty)));
}

internal sealed record StateTarget(StateGroup Group, VisualState State);

internal static class VisualStates
{
    public static List<StateGroup> GroupsOf(FrameworkElement element) =>
        [.. Roots(element).SelectMany(root => VisualStateManager.GetVisualStateGroups(root).OfType<VisualStateGroup>().Select(group => new StateGroup(element, root, group)))];

    public static StateTarget? Find(IEnumerable<StateGroup> groups, string name, StringComparison comparison) =>
        groups.SelectMany(static group => group.States.Select(state => new StateTarget(group, state))).FirstOrDefault(target => string.Equals(target.State.Name, name, comparison));

    private static IEnumerable<FrameworkElement> Roots(FrameworkElement element)
    {
        yield return element;

        if (TemplateRoot(element) is { } root)
            yield return root;
    }

    private static FrameworkElement? TemplateRoot(FrameworkElement element) => element switch
    {
        UserControl control => control.Content as FrameworkElement,
        Control when VisualTreeHelper.GetChildrenCount(element) > 0 => VisualTreeHelper.GetChild(element, 0) as FrameworkElement,
        _ => null,
    };
}

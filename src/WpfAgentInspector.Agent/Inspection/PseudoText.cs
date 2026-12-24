using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed class LongerText
{
    private readonly SavedValue saved;
    private readonly string shown;

    public LongerText(TextBlock block, double growth)
    {
        saved = new SavedValue(block, TextBlock.TextProperty);
        shown = PseudoText.Lengthen(block.Text, growth);
        saved.Override(shown);
    }

    public void Restore()
    {
        if (saved.Owner is TextBlock block && block.Text == shown)
            saved.Restore();
    }
}

internal static class PseudoText
{
    private const int NodeBudget = 20000;
    private const string Padding = " áéîõü ñçßàý";

    public static IReadOnlyList<LongerText> Apply(Window window, double growth)
    {
        var blocks = VisibleTexts(window).Where(IsReversible).ToList();

        return [.. blocks.Select(block => new LongerText(block, growth))];
    }

    public static string Lengthen(string text, double growth)
    {
        var length = Math.Max(text.Length + 1, (int)Math.Ceiling(text.Length * growth));
        var builder = new StringBuilder(text, length);

        for (var index = 0; builder.Length < length; index++)
            builder.Append(Padding[index % Padding.Length]);

        return builder.ToString();
    }

    private static IEnumerable<TextBlock> VisibleTexts(Window window)
    {
        var pending = new Stack<object>();

        pending.Push(window);

        for (var visited = 0; pending.Count > 0 && visited < NodeBudget; visited++)
        {
            var node = pending.Pop();

            if (node is UIElement { IsVisible: false })
                continue;

            if (node is TextBlock { Text.Length: > 0 } block)
                yield return block;

            ElementSelector.PushChildren(pending, node);
        }
    }

    private static bool IsReversible(TextBlock block) =>
        DependencyPropertyHelper.GetValueSource(block, TextBlock.TextProperty) is { IsCurrent: false, BaseValueSource: not BaseValueSource.Default }
        && (block.ReadLocalValue(TextBlock.TextProperty) is not BindingExpressionBase expression || IsOneWay(expression.ParentBindingBase));

    private static bool IsOneWay(BindingBase binding) =>
        binding is Binding { Mode: BindingMode.Default or BindingMode.OneWay } or MultiBinding { Mode: BindingMode.Default or BindingMode.OneWay };
}

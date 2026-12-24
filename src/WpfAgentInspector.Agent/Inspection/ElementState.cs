using System.Windows;

namespace WpfAgentInspector.Agent.Inspection;

internal readonly record struct ElementState(object Element)
{
    private const int TextLimit = 40;

    public string? Name { get; init; }

    public string? AutomationId { get; init; }

    public string? Text { get; init; }

    public bool Sized { get; init; }

    public double Width { get; init; }

    public double Height { get; init; }

    public Visibility Visibility { get; init; }

    public bool Disabled { get; init; }

    public bool Focused { get; init; }

    public static ElementState Named(object node) =>
        new(node) { Name = Describe.NameOf(node), AutomationId = Describe.AutomationIdOf(node) };

    public static ElementState Of(object node)
    {
        var element = node as UIElement;
        var size = node is FrameworkElement framework ? new Size(framework.ActualWidth, framework.ActualHeight) : element?.RenderSize ?? Size.Empty;

        return Named(node) with
        {
            Text = Texts.Of(node),
            Sized = !size.IsEmpty,
            Width = Math.Round(size.Width),
            Height = Math.Round(size.Height),
            Visibility = element?.Visibility ?? Visibility.Visible,
            Disabled = element is { IsEnabled: false },
            Focused = element is { IsKeyboardFocused: true },
        };
    }

    public bool Matches(ElementState other, bool focus) =>
        focus ? this == other : this with { Focused = false } == other with { Focused = false };

    public string Identity()
    {
        var builder = new StringBuilder(48);

        AppendIdentity(builder);

        return builder.ToString();
    }

    public string Line()
    {
        var builder = new StringBuilder(96);

        AppendIdentity(builder);

        if (Text is { Length: > 0 } text)
            builder.Append(' ').Append(Texts.Quote(text, TextLimit));

        if (Sized)
            builder.Append(' ').Append(Texts.Integer(Width)).Append('x').Append(Texts.Integer(Height));

        AppendFlags(builder);

        return builder.ToString();
    }

    private void AppendIdentity(StringBuilder builder)
    {
        builder.Append(Handles.Label(Element)).Append(' ').Append(Element.GetType().Name);

        if (Name is not null)
            builder.Append(" #").Append(Name);

        if (AutomationId is not null && AutomationId != Name)
            builder.Append(" @").Append(AutomationId);
    }

    private void AppendFlags(StringBuilder builder)
    {
        builder.Append(Visibility switch
        {
            Visibility.Hidden => " hidden",
            Visibility.Collapsed => " collapsed",
            _ => string.Empty,
        });

        if (Disabled)
            builder.Append(" disabled");

        if (Focused)
            builder.Append(" focused");
    }
}

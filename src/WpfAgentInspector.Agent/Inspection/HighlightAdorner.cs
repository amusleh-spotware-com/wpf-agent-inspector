using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed class HighlightAdorner : Adorner
{
    private static readonly Pen Outline = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(0xE8, 0x11, 0x23)), 2));
    private static readonly Brush Fill = Frozen(new SolidColorBrush(Color.FromArgb(0x30, 0xE8, 0x11, 0x23)));

    private HighlightAdorner(UIElement adorned)
        : base(adorned) => IsHitTestVisible = false;

    public static string Show(object target, TimeSpan duration)
    {
        var element = Adornable(target);
        var layer = AdornerLayer.GetAdornerLayer(element) ?? throw Hosting.AgentErrors.Unsupported(Describe.Short(target) + " has no adorner layer above it", "highlight a control inside a window");
        var adorner = new HighlightAdorner(element);
        var timer = new DispatcherTimer(duration, DispatcherPriority.Normal, (sender, _) => Remove(layer, adorner, (DispatcherTimer)sender!), element.Dispatcher);

        layer.Add(adorner);
        timer.Start();

        return Texts.Invariant($"highlighting {Describe.Short(target)} for {duration.TotalSeconds:0.#} s");
    }

    protected override void OnRender(DrawingContext drawingContext) =>
        drawingContext.DrawRectangle(Fill, Outline, new Rect(AdornedElement.RenderSize));

    private static UIElement Adornable(object target) => target switch
    {
        System.Windows.Window { Content: UIElement content } => content,
        UIElement element => element,
        _ => throw Hosting.AgentErrors.Unsupported(Describe.Short(target) + " is not a UI element", "pass a control or panel"),
    };

    private static void Remove(AdornerLayer layer, Adorner adorner, DispatcherTimer timer)
    {
        timer.Stop();
        layer.Remove(adorner);
    }

    private static T Frozen<T>(T freezable)
        where T : Freezable
    {
        freezable.Freeze();

        return freezable;
    }
}

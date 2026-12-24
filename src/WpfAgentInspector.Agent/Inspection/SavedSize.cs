using System.Windows;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed class SavedSize(Window window)
{
    private readonly SavedValue width = new(window, FrameworkElement.WidthProperty);
    private readonly SavedValue height = new(window, FrameworkElement.HeightProperty);
    private readonly SavedValue sizeToContent = new(window, Window.SizeToContentProperty);
    private readonly SavedValue state = new(window, Window.WindowStateProperty);

    private readonly bool wasNormal = window.WindowState is WindowState.Normal;

    public Size Normal { get; } = NormalSize(window);

    public void Override(double? newWidth, double? newHeight)
    {
        state.Override(WindowState.Normal);
        sizeToContent.Override(SizeToContent.Manual);

        if (newWidth is { } wide)
            width.Override(wide);

        if (newHeight is { } high)
            height.Override(high);
    }

    public void Restore()
    {
        Override(Normal.Width, Normal.Height);
        RestoreLength(width);
        RestoreLength(height);
        sizeToContent.Restore();
        state.Restore();
    }

    private void RestoreLength(SavedValue length)
    {
        if (wasNormal)
            length.Restore();
        else
            length.RestoreUnlessLiteral();
    }

    private static Size NormalSize(Window window) =>
        window.WindowState is not WindowState.Normal && window.RestoreBounds is { IsEmpty: false } bounds ? bounds.Size : window.RenderSize;
}

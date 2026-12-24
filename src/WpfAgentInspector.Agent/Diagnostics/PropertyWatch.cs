using System.Windows;
using System.Windows.Threading;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Diagnostics;

internal sealed class PropertyWatch
{
    private readonly WeakReference target;
    private readonly string label;
    private ChangeSource? source;
    private string last = "null";
    private volatile bool ended;

    private PropertyWatch(object element, string path)
    {
        target = new WeakReference(element);
        label = Describe.Short(element) + " ." + path;
        Element = Handles.Label(element);
        Path = path;
        Attach(element);
    }

    public string Element { get; }

    public string Path { get; }

    public static PropertyWatch Start(object element, string path)
    {
        var watch = new PropertyWatch(element, path);

        switch (element)
        {
            case FrameworkElement node:
                node.Unloaded += watch.OnUnloaded;

                if (watch.source is { FromModel: true })
                    node.DataContextChanged += watch.OnContextChanged;

                break;
            case FrameworkContentElement content:
                content.Unloaded += watch.OnUnloaded;
                break;
        }

        return watch;
    }

    public string Render() => label + " = " + last;

    public void Stop()
    {
        ended = true;

        if ((target.Target as DispatcherObject)?.Dispatcher is { } dispatcher && !dispatcher.CheckAccess())
            _ = dispatcher.InvokeAsync(Release, DispatcherPriority.Send);
        else
            Release();
    }

    private void Release()
    {
        source?.Detach();
        source = null;

        switch (target.Target)
        {
            case FrameworkElement node:
                node.Unloaded -= OnUnloaded;
                node.DataContextChanged -= OnContextChanged;
                break;
            case FrameworkContentElement content:
                content.Unloaded -= OnUnloaded;
                break;
        }
    }

    private void Attach(object element)
    {
        source = ChangeSource.Of(element, Path, OnChanged);
        last = source.Read().Text;
    }

    private void OnChanged(bool named)
    {
        if (ended || source is not { } live)
            return;

        try
        {
            var now = live.Read();
            var before = Interlocked.Exchange(ref last, now.Text);

            if (named || before != now.Text)
                Log(before + " -> " + now.Text + " source=" + now.Source + " by " + AppFrames.Caller());
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Log("changed, but reading it threw " + exception.GetType().Name);
        }
    }

    private void OnContextChanged(object sender, DependencyPropertyChangedEventArgs arguments)
    {
        if (ended)
            return;

        source?.Detach();
        source = null;

        try
        {
            var before = last;

            Attach(sender);
            Log(before + " -> " + last + " source=new DataContext by " + AppFrames.Caller());
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Log("lost until the next DataContext: " + exception.Message);
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs arguments)
    {
        if (ended)
            return;

        Log("watch ended: the element was unloaded");
        PropertyWatches.Drop(this);
    }

    private void Log(string change) => WatchLog.Add(Element, Path, label + " " + change);
}

using System.Windows;
using System.Windows.Threading;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Diagnostics;

internal sealed class PropertyWatch
{
    private const string Unreadable = "not readable";

    private readonly WeakReference target;
    private readonly string label;
    private readonly CallerBudget callers = new();
    private List<ChangeSource> owners = [];
    private ChangeSource? source;
    private string last = "null";
    private volatile bool ended;

    private PropertyWatch(object element, string path)
    {
        target = new WeakReference(element);
        label = Describe.Short(element) + " ." + path;
        Element = Handles.Label(element);
        Path = path;

        try
        {
            Attach(element);
        }
        catch
        {
            ended = true;
            Detach();

            throw;
        }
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

        if (target.Target is DispatcherObject { Dispatcher: { } dispatcher } && !dispatcher.CheckAccess())
            _ = dispatcher.InvokeAsync(Release, DispatcherPriority.Send);
        else
            Release();
    }

    private void Release()
    {
        Detach();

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

    private void Detach()
    {
        foreach (var attached in owners)
            attached.Detach();

        owners = [];
        source?.Detach();
        source = null;
    }

    private void Attach(object element)
    {
        foreach (var owner in WatchedPath.Owners(Path))
        {
            if (OwnerSource(element, owner) is { } attached)
                owners.Add(attached);
        }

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
                Log(before + " -> " + now.Text + " source=" + now.Source, callers.Read());
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Log("changed, but reading it threw " + exception.GetType().Name);
        }
    }

    private ChangeSource? OwnerSource(object element, string owner)
    {
        try
        {
            return ChangeSource.Of(element, owner, _ => OnOwnerChanged(owner));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return null;
        }
    }

    private void OnContextChanged(object sender, DependencyPropertyChangedEventArgs arguments) => OnOwnerChanged(WatchedPath.Context);

    private void OnOwnerChanged(string owner)
    {
        if (ended || target.Target is not { } element)
            return;

        var caller = callers.Read();

        if (element is DispatcherObject { Dispatcher: { } dispatcher } && !dispatcher.CheckAccess())
            _ = dispatcher.InvokeAsync(() => Follow(element, owner, caller), DispatcherPriority.Send);
        else
            Follow(element, owner, caller);
    }

    private void Follow(object element, string owner, string caller)
    {
        if (ended)
            return;

        var before = last;

        Detach();

        try
        {
            Attach(element);

            if (before != last)
                Log(before + " -> " + last + " source=new " + owner, caller);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            last = Unreadable;
            Log("lost until " + owner + " changes again: " + exception.Message);
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs arguments)
    {
        if (ended)
            return;

        Log("watch ended: the element was unloaded");
        PropertyWatches.Drop(this);
    }

    private void Log(string change, string caller = "") => WatchLog.Add(Element, Path, label + " " + change + caller, caller is CallerBudget.Skipped);
}

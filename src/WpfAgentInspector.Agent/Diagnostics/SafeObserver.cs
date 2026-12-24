#if NET
namespace WpfAgentInspector.Agent.Diagnostics;

internal sealed class SafeObserver<T>(Action<T> next) : IObserver<T>
{
    public void OnNext(T value)
    {
        try
        {
            next(value);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            TraceLog.Add("WpfAgentInspector http capture: " + exception.GetType().Name + ": " + exception.Message);
        }
    }

    public void OnCompleted()
    {
    }

    public void OnError(Exception error)
    {
    }
}
#endif

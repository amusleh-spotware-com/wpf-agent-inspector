using System.Windows.Input;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal static class RaisedGesture
{
    public static string Run(Func<string> raise)
    {
        var captured = Mouse.Captured;

        try
        {
            return raise();
        }
        catch (Exception exception) when (exception is not (AgentException or OutOfMemoryException))
        {
            if (!ReferenceEquals(Mouse.Captured, captured))
                Mouse.Capture(captured);

            throw AgentErrors.Failed("the app's own code threw " + exception.GetType().Name + " while the gesture was raised: " + exception.Message, "if the handler needs the real mouse, as Window.DragMove does, retry with mode=os; otherwise fix the handler");
        }
    }
}

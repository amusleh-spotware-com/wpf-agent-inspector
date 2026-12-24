using System.Windows;

namespace WpfAgentInspector.Agent.Inspection;

internal static class DragDropGuard
{
    public static bool Cancelled(UIElement element, Action work)
    {
        var root = PresentationSource.FromVisual(element)?.RootVisual as UIElement ?? element;
        var isCancelled = false;

        void Cancel(object sender, QueryContinueDragEventArgs arguments)
        {
            isCancelled = true;
            arguments.Action = DragAction.Cancel;
            arguments.Handled = true;
        }

        DragDrop.AddPreviewQueryContinueDragHandler(root, Cancel);

        try
        {
            using var waker = new DragLoopWaker();

            work();
        }
        finally
        {
            DragDrop.RemovePreviewQueryContinueDragHandler(root, Cancel);
        }

        return isCancelled;
    }
}

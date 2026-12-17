using System.Linq;
using System.Windows;

namespace WpfAgentInspector.Sample;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Contains("--second"))
            Dispatcher.BeginInvoke(new System.Action(SecondWindow.OpenOnNewThread));
    }
}

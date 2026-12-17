using System.Windows;

namespace WpfAgentInspector.Sample;

public partial class MainWindow : Window
{
    private readonly MainViewModel viewModel = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void OnSaveClicked(object sender, RoutedEventArgs e) => viewModel.Clicks++;

    private void OnDiscardClicked(object sender, RoutedEventArgs e) =>
        ((System.Windows.Controls.Button)sender).Content = "Answered " + MessageBox.Show(this, "Discard the changes?", "Confirm", MessageBoxButton.YesNo).ToString();

    private void OnSaveAsClicked(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog { FileName = "report.txt", Filter = "Text|*.txt" };

        ((System.Windows.Controls.Button)sender).Content = dialog.ShowDialog(this) == true ? "Saved " + dialog.FileName : "Cancelled";
    }

    private void OnOpenSecond(object sender, RoutedEventArgs e) => SecondWindow.OpenOnNewThread();

    public const string SimulatedFailure = "simulated click failure";

    private void OnThrowClicked(object sender, RoutedEventArgs e) => throw new System.InvalidOperationException(SimulatedFailure);
}

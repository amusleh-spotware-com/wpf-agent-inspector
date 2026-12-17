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

    private void OnOpenSecond(object sender, RoutedEventArgs e) => SecondWindow.OpenOnNewThread();

    public const string SimulatedFailure = "simulated click failure";

    private void OnThrowClicked(object sender, RoutedEventArgs e) => throw new System.InvalidOperationException(SimulatedFailure);
}

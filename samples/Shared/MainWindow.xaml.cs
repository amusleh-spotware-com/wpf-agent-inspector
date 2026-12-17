using System.Windows;

namespace WpfLens.Sample;

public partial class MainWindow : Window
{
    private readonly MainViewModel viewModel = new MainViewModel();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void OnSaveClicked(object sender, RoutedEventArgs e) => viewModel.Clicks++;

    private void OnOpenSecond(object sender, RoutedEventArgs e) => SecondWindow.OpenOnNewThread();
}

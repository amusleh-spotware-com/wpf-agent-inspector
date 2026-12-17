using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace WpfAgentInspector.IntegrationTests;

public static class SampleWindow
{
    public static Window Create()
    {
        var model = new SampleModel();
        var window = new Window { Title = "Integration", Width = 640, Height = 480, Left = 40, Top = 40, ShowActivated = false, Name = "HostWindow", DataContext = model };

        window.Resources["AccentBrush"] = new SolidColorBrush(Color.FromRgb(0x00, 0x78, 0xD4));
        window.Content = Layout(model, window);
        window.InputBindings.Add(new KeyBinding(model.SaveCommand, Key.S, ModifierKeys.Control));
        window.Show();

        return window;
    }

    private static StackPanel Layout(SampleModel model, Window window)
    {
        var panel = new StackPanel { Name = "Panel", Background = Brushes.White };
        var name = new TextBox { Name = "NameBox", Width = 200 };
        var save = new Button { Name = "SaveButton", Content = "Save", Command = model.SaveCommand, Style = PrimaryStyle(window) };
        var broken = new TextBlock { Name = "BrokenBinding" };
        var status = new TextBlock { Name = "StatusText" };
        var list = new ListBox { Name = "ItemsList", ItemsSource = model.Items, Height = 80 };

        AutomationProperties.SetAutomationId(name, "NameInput");
        name.SetBinding(TextBox.TextProperty, new Binding(nameof(SampleModel.CustomerName)) { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
        broken.SetBinding(TextBlock.TextProperty, new Binding("DoesNotExist"));
        status.SetBinding(TextBlock.TextProperty, new Binding(nameof(SampleModel.Status)));

        var row = new StackPanel { Name = "ButtonRow", Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };

        row.Children.Add(save);

        foreach (var child in new UIElement[] { name, row, new CheckBox { Name = "AgreeBox", Content = "I agree" }, list, new Expander { Name = "DetailsExpander", Header = "Details", Content = new TextBlock { Text = "Hidden details" } }, broken, status, new Slider { Name = "VolumeSlider", Minimum = 0, Maximum = 100, Value = 25 } })
            panel.Children.Add(child);

        return panel;
    }

    private static Style PrimaryStyle(Window window)
    {
        var style = new Style(typeof(Button));
        var trigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };

        style.Setters.Add(new Setter(Control.BackgroundProperty, window.Resources["AccentBrush"]));
        style.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        trigger.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.Yellow));
        style.Triggers.Add(trigger);
        window.Resources["PrimaryButton"] = style;

        return style;
    }
}

public sealed class ClickableAdorner : System.Windows.Documents.Adorner
{
    private ClickableAdorner(UIElement adorned)
        : base(adorned)
    {
    }

    public static ClickableAdorner Attach(UIElement adorned)
    {
        var adorner = new ClickableAdorner(adorned);

        System.Windows.Documents.AdornerLayer.GetAdornerLayer(adorned)!.Add(adorner);
        adorned.UpdateLayout();

        return adorner;
    }

    public bool Detach()
    {
        System.Windows.Documents.AdornerLayer.GetAdornerLayer(AdornedElement)!.Remove(this);

        return true;
    }

    protected override void OnRender(DrawingContext drawingContext) =>
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(AdornedElement.RenderSize));
}

public sealed class SampleModel : INotifyPropertyChanged
{
    public SampleModel() => SaveCommand = new SaveCommandImplementation(this);

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<string> Items { get; } = ["Alpha", "Beta", "Gamma"];

    public ICommand SaveCommand { get; }

    public string CustomerName
    {
        get;
        set
        {
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CustomerName)));
        }
    } = "Alice";

    public string Status
    {
        get;
        set
        {
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Status)));
        }
    } = "Ready";

    public string Describe(string prefix, int count) => prefix + ":" + count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + Status;

    private sealed class SaveCommandImplementation(SampleModel model) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => model.Status = "Saved " + model.CustomerName;
    }
}

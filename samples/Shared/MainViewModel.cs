using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace WpfLens.Sample;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private string customerName = "Alice";
    private string status = "Ready";
    private string? selectedItem;
    private bool agreed;
    private bool isDirty;
    private int clicks;

    public MainViewModel() => SaveCommand = new RelayCommand(Save);

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Title => "WpfLens Sample (" + RuntimeLabel.Current + ")";

    public ObservableCollection<string> Items { get; } = new ObservableCollection<string> { "Alpha", "Beta", "Gamma" };

    public ICommand SaveCommand { get; }

    public string Greeting => "Hello, " + customerName;

    public string CustomerName
    {
        get => customerName;
        set
        {
            if (Set(ref customerName, value))
            {
                IsDirty = true;
                Raise(nameof(Greeting));
            }
        }
    }

    public string Status
    {
        get => status;
        set => Set(ref status, value);
    }

    public string? SelectedItem
    {
        get => selectedItem;
        set => Set(ref selectedItem, value);
    }

    public bool Agreed
    {
        get => agreed;
        set => Set(ref agreed, value);
    }

    public bool IsDirty
    {
        get => isDirty;
        set => Set(ref isDirty, value);
    }

    public int Clicks
    {
        get => clicks;
        set => Set(ref clicks, value);
    }

    public void Reset()
    {
        CustomerName = "Alice";
        IsDirty = false;
        Status = "Reset";
    }

    public string Describe(string prefix, int count) => prefix + ":" + count.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private void Save()
    {
        Status = "Saved " + CustomerName;
        IsDirty = false;
    }

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (Equals(field, value))
            return false;

        field = value;
        Raise(name);

        return true;
    }

    private void Raise(string? name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class RelayCommand : ICommand
{
    private readonly Action execute;

    public RelayCommand(Action execute) => this.execute = execute;

    public event EventHandler? CanExecuteChanged
    {
        add { CommandManager.RequerySuggested += value; }
        remove { CommandManager.RequerySuggested -= value; }
    }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter) => execute();
}

public static class RuntimeLabel
{
#if NET
    public static string Current => System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription;
#else
    public static string Current => ".NET Framework " + Environment.Version.ToString();
#endif
}

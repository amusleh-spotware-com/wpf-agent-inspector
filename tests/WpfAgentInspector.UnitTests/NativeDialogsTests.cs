using System.IO;
using System.Windows;
using WpfAgentInspector.Server.Dialogs;
using WpfAgentInspector.Server.Native;

namespace WpfAgentInspector.UnitTests;

public sealed class NativeDialogsTests
{
    [Theory]
    [InlineData("&Yes", "Yes")]
    [InlineData("Save && Close", "Save & Close")]
    [InlineData(" &Open ", "Open")]
    public void Plain_DropsTheAcceleratorButKeepsALiteralAmpersand(string text, string expected) =>
        Assert.Equal(expected, NativeDialogs.Plain(text));

    [Fact]
    public void Render_ListsTitleTextsInputAndButtons_OrSaysThereIsNone()
    {
        var dialog = new NativeDialog(1, "Save As", ["Choose a name"], [new ChildWindow(2, "Button", "&Save"), new ChildWindow(3, "Button", "Cancel")], new ChildWindow(4, "Edit", "report.txt"));

        Assert.Equal("1 dialog\n\"Save As\"\n  text: Choose a name\n  input: \"report.txt\"\n  buttons: Save, Cancel", NativeDialogs.Render(7, [dialog]));
        Assert.Equal("0 dialogs - pid 7 shows no MessageBox or common dialog", NativeDialogs.Render(7, []));
    }

    [Fact]
    public async Task OfAndClick_ARealMessageBoxInThisProcess_AreListedAndAnswered()
    {
        var answer = new TaskCompletionSource<MessageBoxResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var owner = new Thread(() => answer.SetResult(MessageBox.Show("Discard the changes?", "Unit confirm", MessageBoxButton.YesNo)));

        owner.SetApartmentState(ApartmentState.STA);
        owner.Start();

        var dialog = await ShownAsync("Unit confirm");

        Assert.Contains("Discard the changes?", dialog.Texts);
        Assert.Equal(["Yes", "No"], dialog.Buttons.Select(static button => NativeDialogs.Plain(button.Text)));
        Assert.Equal("clicked No in \"Unit confirm\"", await NativeDialogs.ClickAsync(dialog, "no", input: null, TestContext.Current.CancellationToken));
        Assert.Equal(MessageBoxResult.No, await answer.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        Assert.DoesNotContain(DialogScan.Children(dialog.Handle), static child => child.ClassName == "Button");
    }

    [Fact]
    public async Task DialogInput_TypedIntoARealSaveFileDialog_IsTheFileNameItReturns()
    {
        var chosen = Path.Combine(Directory.CreateTempSubdirectory("wai-unit-save-").FullName, "typed.txt");
        var result = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var owner = new Thread(() =>
        {
            var dialog = new Microsoft.Win32.SaveFileDialog { Title = "Unit save", FileName = "default.txt" };

            result.SetResult(dialog.ShowDialog() == true ? dialog.FileName : null);
        });

        owner.SetApartmentState(ApartmentState.STA);
        owner.Start();

        var shown = await ShownAsync("Unit save");
        var input = Assert.IsType<ChildWindow>(shown.Input);

        await DialogInput.TypeAsync(shown.Title, input.Handle, chosen, TestContext.Current.CancellationToken);
        Assert.Equal(chosen, DialogInput.Read(input.Handle));
        Assert.StartsWith("clicked Save", await NativeDialogs.ClickAsync(shown, "Save", input: null, TestContext.Current.CancellationToken), StringComparison.Ordinal);
        Assert.Equal(chosen, await result.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
    }

    private static async Task<NativeDialog> ShownAsync(string title)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);

        while (DateTime.UtcNow < deadline)
        {
            if (NativeDialogs.ShownBy(Environment.ProcessId).FirstOrDefault(dialog => dialog.Title == title) is { } shown)
                return shown;

            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException("the MessageBox did not appear");
    }
}

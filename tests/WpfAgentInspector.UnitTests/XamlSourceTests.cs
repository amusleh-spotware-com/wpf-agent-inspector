extern alias agent;

using agent::WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.UnitTests;

public sealed class XamlSourceTests
{
    [Theory]
    [InlineData("pack://application:,,,/My.App;component/views/mainwindow.xaml", "source: views/mainwindow.xaml:51:14 in My.App")]
    [InlineData("file:///C:/repo/Views/MainWindow.xaml", "source: C:\\repo\\Views\\MainWindow.xaml:51:14")]
    public void Format_NamesTheFileTheLineTheColumnAndTheAssembly(string uri, string expected)
    {
        _ = System.IO.Packaging.PackUriHelper.UriSchemePack;

        Assert.Equal(expected, XamlSource.Format(new Uri(uri), 51, 14));
    }

    [Fact]
    public void Line_OfANonElement_SaysWhyThereIsNoSource() =>
        Assert.StartsWith("source: unknown - start the app with launch", XamlSource.Line(new object()), StringComparison.Ordinal);
}

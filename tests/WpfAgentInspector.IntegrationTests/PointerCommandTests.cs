using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class PointerCommandTests(WpfHost host)
{
    [Fact]
    public async Task SendInput_RightClick_OpensTheContextMenuOfAnAncestorAndNamesThePopup()
    {
        var menu = await host.RunAsync(static () => new ContextMenu { Items = { new MenuItem { Header = "Cut it" } } });
        var window = await host.ShowAsync("MenuWindow", () => new Border { Name = "MenuHost", Background = Brushes.White, ContextMenu = menu, Child = new TextBlock { Name = "MenuChild", Text = "menu" } });

        try
        {
            var answer = await host.TextAsync("send_input", ("element", "#MenuChild"), ("click", "right"));

            Assert.Matches(@"^right-clicked e\d+ TextBlock #MenuChild and opened the ContextMenu of e\d+ Border #MenuHost \(wpf\)\n", answer);
            Assert.Matches(@"\nopened: e\d+ PopupRoot ", answer);
            Assert.True(await host.RunAsync(() => menu.IsOpen));
        }
        finally
        {
            await host.RunAsync(() => menu.IsOpen = false);
            await host.CloseAsync(window);
        }
    }

    [Fact]
    public async Task SendInput_RightClick_WithoutAContextMenu_RaisesTheButtonEventsAndSaysThereIsNone()
    {
        var seen = new List<string>();
        var answer = await OnBorderAsync("NoMenu", border =>
        {
            border.MouseRightButtonDown += (_, _) => seen.Add("down");
            border.MouseRightButtonUp += (_, _) => seen.Add("up");
        }, ("click", "right"));

        Assert.Equal(["down", "up"], seen);
        Assert.Contains(" - no ContextMenu opened: neither it nor its ancestors have an enabled one (wpf)", answer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SendInput_LeftClick_OnAnElementInteractRefuses_RaisesItsMouseEvents()
    {
        var seen = new List<string>();
        var window = await host.ShowAsync("PlainWindow", () => Listening("PlainBorder", border => border.MouseLeftButtonUp += (_, _) => seen.Add("up")));

        try
        {
            var refused = await host.SendAsync("interact", ("element", "#PlainBorder"));
            var answer = await host.TextAsync("send_input", ("element", "#PlainBorder"), ("click", "left"));

            Assert.Matches(@"Border #PlainBorder has no automation peer\nremedy: send_input click=left element=e\d+$", refused.Text);
            Assert.Equal(["up"], seen);
            Assert.Contains("use mode=os for those (wpf)", answer, StringComparison.Ordinal);
        }
        finally
        {
            await host.CloseAsync(window);
        }
    }

    [Fact]
    public async Task SendInput_DoubleClick_RaisesMouseDoubleClickOnce()
    {
        var doubles = 0;
        var window = await host.ShowAsync("DoubleWindow", () =>
        {
            var label = new Label { Name = "DoubleLabel", Content = "twice", Background = Brushes.White };

            label.MouseDoubleClick += (_, _) => doubles++;

            return label;
        });

        try
        {
            var answer = await host.TextAsync("send_input", ("element", "#DoubleLabel"), ("click", "Double"));

            Assert.StartsWith("double-clicked e", answer, StringComparison.Ordinal);
            Assert.Equal(1, doubles);
        }
        finally
        {
            await host.CloseAsync(window);
        }
    }

    [Fact]
    public async Task SendInput_Hover_RaisesEnterAndMove()
    {
        var seen = new List<string>();
        var answer = await OnBorderAsync("HoverMe", border =>
        {
            border.MouseEnter += (_, _) => seen.Add("enter");
            border.MouseMove += (_, _) => seen.Add("move");
        }, ("click", "hover"));

        Assert.Contains("enter", seen);
        Assert.Contains("move", seen);
        Assert.Contains("force_state state=hover holds the hover look", answer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SendInput_Wheel_ScrollsTheNearestScrollViewerDownAndUpAgain()
    {
        ScrollViewer? viewer = null;
        var window = await host.ShowAsync("WheelWindow", () => viewer = new ScrollViewer { Name = "WheelViewer", Height = 100, Content = new Border { Name = "WheelContent", Height = 1000, Background = Brushes.White } });

        try
        {
            var down = await host.TextAsync("send_input", ("element", "#WheelContent"), ("wheel", "-2"));
            var offset = await host.RunAsync(() => viewer!.VerticalOffset);
            var up = await host.TextAsync("send_input", ("element", "#WheelContent"), ("wheel", "2"));

            Assert.True(offset > 0, down);
            Assert.Matches(@"^wheel -2 on e\d+ Border #WheelContent - e\d+ ScrollViewer #WheelViewer vertical 0 -> [1-9][\d.]* of ", down);
            Assert.Matches(@" vertical [1-9][\d.]* -> 0 of ", up);
        }
        finally
        {
            await host.CloseAsync(window);
        }
    }

    [Fact]
    public async Task SendInput_DragToAnOffset_MovesAThumbByIt()
    {
        var moved = new Vector();
        var window = await host.ShowAsync("ThumbWindow", () =>
        {
            var thumb = new Thumb { Name = "Grip", Width = 20, Height = 20 };

            thumb.DragDelta += (_, delta) => moved += new Vector(delta.HorizontalChange, delta.VerticalChange);

            return thumb;
        });

        try
        {
            var answer = await host.TextAsync("send_input", ("element", "#Grip"), ("dragTo", "40,-10"));

            Assert.Equal(new Vector(40, -10), moved);
            Assert.Matches(@"^dragged e\d+ Thumb #Grip by \(40,-10\) with its DragStarted", answer);
        }
        finally
        {
            await host.CloseAsync(window);
        }
    }

    [Fact]
    public async Task SendInput_ADragThatStartsDragAndDrop_IsCancelledAndNamesTheOsMode()
    {
        var effect = DragDropEffects.All;
        var answer = await OnBorderAsync("DragSource", border => border.MouseLeftButtonDown += (_, _) => effect = DragDrop.DoDragDrop(border, "payload", DragDropEffects.Copy), ("dragTo", "30,0"));

        Assert.Equal(DragDropEffects.None, effect);
        Assert.Contains("the app started a drag-and-drop, which follows the real mouse, so it was cancelled; use mode=os", answer, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("#NameBox", "click", "triple", "'triple' is not left, right, double, middle or hover for click")]
    [InlineData("", "click", "left", "the mouse gesture needs element=")]
    public async Task SendInput_AGestureItCannotDo_IsRefused(string element, string name, string value, string expected)
    {
        var reply = await host.SendAsync("send_input", ("element", element), (name, value));

        Assert.False(reply.Succeeded);
        Assert.Contains(expected, reply.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SendInput_TwoGesturesInOneCall_AreRefused()
    {
        var reply = await host.SendAsync("send_input", ("element", "#NameBox"), ("click", "right"), ("wheel", "1"));

        Assert.Contains("one mouse gesture per call", reply.Text, StringComparison.Ordinal);
    }

    private static Border Listening(string name, Action<Border> listen)
    {
        var border = new Border { Name = name, Width = 80, Height = 40, Background = Brushes.White };

        listen(border);

        return border;
    }

    private async Task<string> OnBorderAsync(string name, Action<Border> listen, (string Name, string Value) gesture)
    {
        var window = await host.ShowAsync(name + "Window", () => Listening(name, listen));

        try
        {
            return await host.TextAsync("send_input", ("element", "#" + name), gesture);
        }
        finally
        {
            await host.CloseAsync(window);
        }
    }
}

using System.IO;
using System.Windows.Media.Imaging;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class VisualCommandTests(WpfHost host)
{
    [Fact]
    public async Task Screenshot_OfAButtonWithABlueBackground_RendersBluePixels()
    {
        var reply = await host.SendAsync("screenshot", ("element", "#SaveButton"));

        Assert.True(reply.Succeeded, reply.Text);
        Assert.Contains("png", reply.Text, StringComparison.Ordinal);
        Assert.True(await host.RunAsync(() => BluePixels(reply.Binary!)) > 50, "the rendered button has no accent-blue pixels");
    }

    [Fact]
    public async Task Screenshot_OfAPanelWithNoBackground_RendersItsChildren()
    {
        var reply = await host.SendAsync("screenshot", ("element", "#ButtonRow"));

        Assert.True(reply.Succeeded, reply.Text);
        Assert.True(await host.RunAsync(() => BluePixels(reply.Binary!)) > 50, "the panel rendered without its blue button");
    }

    private static int BluePixels(byte[] png)
    {
        var frame = BitmapDecoder.Create(new MemoryStream(png), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
        var converted = new FormatConvertedBitmap(frame, System.Windows.Media.PixelFormats.Bgra32, null, 0);
        var stride = converted.PixelWidth * 4;
        var pixels = new byte[stride * converted.PixelHeight];

        converted.CopyPixels(pixels, stride, 0);

        var count = 0;

        for (var index = 0; index < pixels.Length; index += 4)
        {
            if (pixels[index] > 0xB0 && pixels[index + 1] is > 0x50 and < 0xA0 && pixels[index + 2] < 0x30)
                count++;
        }

        return count;
    }
}

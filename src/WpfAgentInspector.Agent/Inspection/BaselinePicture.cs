using System.Windows.Media.Imaging;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record BaselinePicture(PixelBuffer Buffer, double Dpi)
{
    private const int CopyBuffer = 81920;

    public static async Task<BaselinePicture> LoadAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            using var png = await ReadAsync(path, cancellationToken).ConfigureAwait(false);

            return await ImagingThread.RunAsync(() => Decode(png), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not (OperationCanceledException or OutOfMemoryException))
        {
            throw new AgentException("InvalidArgument", "compare='" + path + "' cannot be read as a picture: " + exception.Message, "save the baseline first with screenshot path=<png>, change the UI, then pass that file as compare=");
        }
    }

    private static async Task<MemoryStream> ReadAsync(string path, CancellationToken cancellationToken)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, CopyBuffer, useAsync: true);

        if (file.Length > Capture.MaxPng)
            throw new InvalidDataException("the file is over 32 MB");

        var png = new MemoryStream((int)file.Length);

        await file.CopyToAsync(png, CopyBuffer, cancellationToken).ConfigureAwait(false);
        png.Position = 0;

        return png;
    }

    private static BaselinePicture Decode(MemoryStream png)
    {
        var frame = BitmapDecoder.Create(png, BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0];

        return Math.Max(frame.PixelWidth, frame.PixelHeight) > Capture.LongestSide
            ? throw new InvalidDataException(Texts.Invariant($"the picture is {frame.PixelWidth}x{frame.PixelHeight} px, over {Capture.LongestSide}"))
            : new BaselinePicture(PixelBuffer.Of(frame), frame.DpiX > 0 ? frame.DpiX : Capture.StandardDpi);
    }
}

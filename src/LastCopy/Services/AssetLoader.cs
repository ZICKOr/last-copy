using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;

namespace LastCopy.Services;

internal static class AssetLoader
{
    private const string AppIconResource = "LastCopy.Assets.app.ico";
    private const string LogoIconResource = "LastCopy.Assets.logo-icon.png";
    private const string LogoBannerResource = "LastCopy.Assets.logo.png";

    private static Icon? _cachedAppIcon;
    private static Bitmap? _cachedLogoIconSource;
    private static Bitmap? _cachedLogoBanner;

    public static Icon GetAppIcon()
    {
        if (_cachedAppIcon is not null)
        {
            return (Icon)_cachedAppIcon.Clone();
        }

        using Stream stream = OpenRequiredResource(AppIconResource);
        _cachedAppIcon = new Icon(stream);
        return (Icon)_cachedAppIcon.Clone();
    }

    public static Icon GetTrayIcon()
    {
        using Stream stream = OpenRequiredResource(AppIconResource);
        return new Icon(stream, SystemInformation.SmallIconSize);
    }

    public static Bitmap GetLogoIconBitmap(int size)
    {
        _cachedLogoIconSource ??= LoadDetachedBitmap(LogoIconResource);
        return ResizeHighQuality(_cachedLogoIconSource, size, size);
    }

    public static Bitmap GetLogoBannerBitmap()
    {
        _cachedLogoBanner ??= LoadDetachedBitmap(LogoBannerResource);
        return new Bitmap(_cachedLogoBanner);
    }

    private static Stream OpenRequiredResource(string name)
    {
        Stream? stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        return stream ?? throw new InvalidOperationException($"Missing embedded asset: {name}");
    }

    private static Bitmap LoadDetachedBitmap(string resourceName)
    {
        using Stream stream = OpenRequiredResource(resourceName);
        using var decoded = new Bitmap(stream);
        var copy = new Bitmap(decoded.Width, decoded.Height, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(copy);
        g.DrawImageUnscaled(decoded, 0, 0);
        return copy;
    }

    private static Bitmap ResizeHighQuality(Image source, int width, int height)
    {
        var dest = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(dest);
        g.CompositingMode = CompositingMode.SourceCopy;
        g.CompositingQuality = CompositingQuality.HighQuality;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.SmoothingMode = SmoothingMode.HighQuality;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(source, 0, 0, width, height);
        return dest;
    }
}

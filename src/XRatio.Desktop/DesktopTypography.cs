using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Path = Avalonia.Controls.Shapes.Path;

namespace XRatio.Desktop;

/// <summary>
/// Windows ships the interface and icon fonts. Linux does not, so it uses the
/// bundled Selawik family, which has the same metrics, and drawn icons.
/// </summary>
internal static class DesktopTypography
{
    private const string SelawikFamily = "avares://XRatio/Assets/Fonts#Selawik";

    public static FontFamily TextFamily { get; } =
        new(OperatingSystem.IsLinux() ? SelawikFamily : "Segoe UI Variable Text, Segoe UI");

    public static FontFamily LabelFamily { get; } =
        OperatingSystem.IsLinux() ? TextFamily : new FontFamily("Segoe UI");

    public static FontFamily IconFamily { get; } =
        OperatingSystem.IsLinux() ? TextFamily : new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

    public static Control CreateNavigationIcon(string glyph, IBrush foreground) =>
        OperatingSystem.IsLinux()
            ? new Path
            {
                Tag = "NavIcon",
                Data = StreamGeometry.Parse(IconPath(glyph)),
                Stroke = foreground,
                StrokeThickness = 1.2,
                StrokeJoin = PenLineJoin.Round,
                StrokeLineCap = PenLineCap.Round,
                Width = 16,
                Height = 16,
                VerticalAlignment = VerticalAlignment.Center
            }
            : new TextBlock
            {
                Tag = "NavIcon",
                Text = glyph,
                FontFamily = IconFamily,
                FontSize = 14,
                Width = 16,
                ClipToBounds = true,
                TextAlignment = TextAlignment.Center,
                Foreground = foreground,
                VerticalAlignment = VerticalAlignment.Center
            };

    // 16 x 16 outlines, keyed by the Windows glyph they stand for.
    private static string IconPath(string glyph) => glyph switch
    {
        "\uE80F" => "M2.5 7.2L8 2.3L13.5 7.2V13.5H9.8V9.5H6.2V13.5H2.5Z",
        "\uE895" => "M13.6 8A5.6 5.6 0 0 1 3.4 11.2M2.4 8A5.6 5.6 0 0 1 12.6 4.8M12.8 2V4.9H9.9M3.2 14V11.1H6.1",
        "\uE768" => "M4.2 2.6L13 8L4.2 13.4Z",
        "\uE81C" => "M3.1 5A6 6 0 1 1 2 8.5M2.8 2.2V5.2H5.8M8 4.8V8.3H10.6",
        "\uE713" => "M2 4.5H8.8M12.2 4.5H14M12.2 4.5A1.7 1.7 0 1 1 8.8 4.5A1.7 1.7 0 1 1 12.2 4.5" +
                    "M2 11.5H3.8M7.2 11.5H14M7.2 11.5A1.7 1.7 0 1 1 3.8 11.5A1.7 1.7 0 1 1 7.2 11.5",
        "\uE83D" => "M8 1.8L13.2 3.7V7.8C13.2 10.9 11.1 13.1 8 14.2C4.9 13.1 2.8 10.9 2.8 7.8V3.7Z",
        _ => throw new ArgumentOutOfRangeException(nameof(glyph))
    };
}

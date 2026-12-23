using Avalonia.Media;

namespace XRatio.Desktop;

public sealed partial class MainWindow
{
    private static class XRatioPalette
    {
        // The reference components use their own semantic aliases, but the
        // aliases follow the selected XRatio theme. A dark island inside the
        // light console breaks hierarchy and was the source of the previous
        // onboarding's visual mismatch.
        public static readonly SolidColorBrush ReferenceCanvas = Brush("#111111");
        public static readonly SolidColorBrush ReferenceSurface = Brush("#171717");
        public static readonly SolidColorBrush ReferenceRaised = Brush("#1D1D1D");
        public static readonly SolidColorBrush ReferenceField = Brush("#262626");
        public static readonly SolidColorBrush ReferenceSelected = Brush("#242424");
        public static readonly SolidColorBrush ReferenceBorder = Brush("#2B2B2B");
        public static readonly SolidColorBrush ReferenceText = Brush("#F5F5F5");
        public static readonly SolidColorBrush ReferenceMuted = Brush("#A5A5A5");
        public static readonly SolidColorBrush ReferenceSubtle = Brush("#777777");
        public static readonly SolidColorBrush ReferenceGreen = Brush("#42D39A");
        public static readonly SolidColorBrush ReferenceGreenSoft = Brush("#19382F");
        public static readonly SolidColorBrush Canvas = Brush("#F4F6FA");
        public static readonly SolidColorBrush Topbar = Brush("#FFFFFF");
        public static readonly SolidColorBrush Sidebar = Brush("#E9EEF7");
        public static readonly SolidColorBrush NavCanvas = Brush("#F4F6FA");
        public static readonly SolidColorBrush NavPanel = Brush("#FFFFFF");
        public static readonly SolidColorBrush NavBorder = Brush("#D8E1EC");
        public static readonly SolidColorBrush NavSelected = Brush("#E7EDF3");
        public static readonly SolidColorBrush Surface = Brush("#FFFFFF");
        public static readonly SolidColorBrush SurfaceRaised = Brush("#F8FAFD");
        public static readonly SolidColorBrush MetricSurface = Brush("#F3F6FA");
        public static readonly SolidColorBrush Ink = Brush("#122034");
        public static readonly SolidColorBrush Muted = Brush("#5C6B7E");
        public static readonly SolidColorBrush Subtle = Brush("#5C6B7E");
        public static readonly SolidColorBrush Border = Brush("#D8E1EC");
        public static readonly SolidColorBrush SectionBorder = Brush("#8297AE");
        public static readonly SolidColorBrush Accent = Brush(AccentPalette.Primary(AccentPalette.Blue, dark: false));
        public static readonly SolidColorBrush AccentSoft = Brush(AccentPalette.Soft(AccentPalette.Blue, dark: false));
        public static readonly SolidColorBrush Positive = Brush("#0B8F68");
        public static readonly SolidColorBrush PositiveSoft = Brush("#DCF7EB");
        public static readonly SolidColorBrush Warning = Brush("#A66A00");
        public static readonly SolidColorBrush Danger = Brush("#B42333");
        public static readonly SolidColorBrush DangerSoft = Brush("#FDE9EC");
        public static readonly SolidColorBrush DangerBorder = Brush("#E9A9B2");
        public static readonly SolidColorBrush NeutralSoft = Brush("#E7EDF3");
        public static readonly SolidColorBrush OnAccent = Brush("#FFFFFF");
        public static readonly FontFeatureCollection TabularNumbers =
            FontFeatureCollection.Parse("tnum");

        internal static void Apply(string themeMode, string? accentColor = null)
        {
            var normalized = ThemePalette.Normalize(themeMode);
            var dark = normalized == ThemePalette.Dark;
            var dim = normalized == ThemePalette.Dim;
            var softDark = normalized == ThemePalette.SoftDark;
            Set(Canvas, dark ? "#0B1120" : softDark ? "#171A20" : dim ? "#253247" : "#F4F6FA");
            Set(Topbar, dark ? "#101827" : softDark ? "#1D2129" : dim ? "#2D3A50" : "#FFFFFF");
            Set(Sidebar, dark ? "#0D1625" : softDark ? "#20252E" : dim ? "#202C40" : "#E9EEF7");
            // The navigation rail is part of the same open canvas as the work
            // area. Keep the inset rounded panel as the only navigation
            // surface so dark themes do not show a hard vertical color seam.
            Set(NavCanvas, dark ? "#0B1120" : softDark ? "#171A20" : dim ? "#253247" : "#F4F6FA");
            Set(NavPanel, dark || dim ? "#171717" : softDark ? "#1B1E24" : "#FFFFFF");
            Set(NavBorder, dark || dim ? "#2A2A2A" : softDark ? "#343A44" : "#D8E1EC");
            Set(NavSelected, dark || dim ? "#2B2B2B" : softDark ? "#2A3038" : "#E7EDF3");
            Set(Surface, dark ? "#131F30" : softDark ? "#242A33" : dim ? "#31405A" : "#FFFFFF");
            Set(SurfaceRaised, dark ? "#172638" : softDark ? "#2A303A" : dim ? "#384963" : "#F8FAFD");
            Set(MetricSurface, dark ? "#0F1A29" : softDark ? "#1F252E" : dim ? "#2B3950" : "#F3F6FA");
            Set(Ink, dark ? "#F4F8FD" : softDark ? "#E9EDF3" : dim ? "#F2F6FB" : "#122034");
            Set(Muted, dark ? "#9FB2C8" : softDark ? "#B6C0CE" : dim ? "#C0CBD9" : "#5C6B7E");
            Set(Subtle, dark ? "#7086A0" : softDark ? "#929EAE" : dim ? "#A7B5C8" : "#5C6B7E");
            Set(Border, dark ? "#25364A" : softDark ? "#3A424F" : dim ? "#52637A" : "#D8E1EC");
            Set(SectionBorder, dark ? "#4A6685" : softDark ? "#596574" : dim ? "#6E829C" : "#8297AE");
            Set(Accent, AccentPalette.Primary(accentColor, dark, dim, softDark));
            Set(AccentSoft, AccentPalette.Soft(accentColor, dark, dim, softDark));
            Set(Positive, dark ? "#61E6B0" : softDark ? "#70D6A5" : dim ? "#66D9B0" : "#0B8F68");
            Set(PositiveSoft, dark ? "#153A34" : softDark ? "#214238" : dim ? "#244C44" : "#DCF7EB");
            Set(Warning, dark ? "#F3C56C" : softDark ? "#E6BF74" : dim ? "#F4C66E" : "#A66A00");
            Set(Danger, dark ? "#FF7A8A" : softDark ? "#F099A8" : dim ? "#FF8997" : "#B42333");
            Set(DangerSoft, dark ? "#40222B" : softDark ? "#4A2D35" : dim ? "#59323D" : "#FDE9EC");
            Set(DangerBorder, dark ? "#7D3848" : softDark ? "#955463" : dim ? "#A85E6C" : "#E9A9B2");
            Set(NeutralSoft, dark ? "#243449" : softDark ? "#303740" : dim ? "#3A4A61" : "#E7EDF3");
            Set(OnAccent, dark ? "#07151A" : softDark ? "#10161D" : dim ? "#081425" : "#FFFFFF");

            ReferenceCanvas.Color = Canvas.Color;
            ReferenceSurface.Color = Surface.Color;
            ReferenceRaised.Color = SurfaceRaised.Color;
            ReferenceField.Color = MetricSurface.Color;
            ReferenceSelected.Color = NeutralSoft.Color;
            ReferenceBorder.Color = Border.Color;
            ReferenceText.Color = Ink.Color;
            ReferenceMuted.Color = Muted.Color;
            ReferenceSubtle.Color = Subtle.Color;
            ReferenceGreen.Color = Positive.Color;
            ReferenceGreenSoft.Color = PositiveSoft.Color;
        }

        private static SolidColorBrush Brush(string hex) =>
            new(Color.Parse(hex));

        private static void Set(SolidColorBrush brush, string hex) =>
            brush.Color = Color.Parse(hex);
    }
}

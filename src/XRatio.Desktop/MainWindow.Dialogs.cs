using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace XRatio.Desktop;

public sealed partial class MainWindow
{
    private async Task<bool> ConfirmDangerousActionAsync(
        string title,
        string message,
        string confirmLabel,
        bool browserAction = false)
    {
        var confirmed = false;
        var dialog = new Window
        {
            Title = title,
            Width = browserAction ? 392 : 430,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            ShowInTaskbar = false,
            WindowDecorations = WindowDecorations.None,
            Background = Brushes.Transparent,
            TransparencyLevelHint = [WindowTransparencyLevel.Transparent],
            TransparencyBackgroundFallback = XRatioPalette.Canvas,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };

        var confirmWidth = browserAction ? 148d : 136d;
        var cancelWidth = browserAction ? 96d : 108d;
        var confirm = CreateButton(
            confirmLabel,
            browserAction ? ButtonTone.Primary : ButtonTone.DangerStrong,
            confirmWidth);
        var cancel = CreateButton("Cancel", ButtonTone.Secondary, cancelWidth);
        confirm.Width = confirmWidth;
        cancel.Width = cancelWidth;
        confirm.Height = 36;
        cancel.Height = 36;
        confirm.HorizontalAlignment = HorizontalAlignment.Stretch;
        cancel.HorizontalAlignment = HorizontalAlignment.Stretch;

        var close = new Button
        {
            Content = "×",
            Width = 32,
            MinWidth = 32,
            Height = 32,
            MinHeight = 32,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(16),
            Foreground = XRatioPalette.Muted,
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"),
            FontSize = 18,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        close.Classes.Add("dialog-close");
        close.Styles.Add(new Style(selector =>
            selector.OfType<Button>().Class("dialog-close").Class(":pointerover"))
        {
            Setters =
            {
                new Setter(Button.BackgroundProperty, XRatioPalette.SurfaceRaised),
                new Setter(Button.BorderBrushProperty, XRatioPalette.Border),
                new Setter(Button.BorderThicknessProperty, new Thickness(1)),
                new Setter(Button.ForegroundProperty, XRatioPalette.Ink)
            }
        });
        close.Styles.Add(new Style(selector =>
            selector.OfType<Button>().Class("dialog-close").Class(":focus-visible"))
        {
            Setters =
            {
                new Setter(Button.BorderBrushProperty, XRatioPalette.Accent),
                new Setter(Button.BorderThicknessProperty, new Thickness(1))
            }
        });

        var titleMarker = browserAction
            ? (Control)new Border
            {
                Width = 30,
                Height = 30,
                CornerRadius = new CornerRadius(15),
                Background = XRatioPalette.AccentSoft,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new PathIcon
                {
                    Data = StreamGeometry.Parse(
                        "M14 3h7v7h-2V6.41l-9.29 9.3-1.42-1.42L17.59 5H14V3zM5 5h5V3H5a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2v-5h-2v5H5V5z"),
                    Width = 15,
                    Height = 15,
                    Foreground = XRatioPalette.Accent,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            }
            : new Border
            {
                Width = 7,
                Height = 7,
                CornerRadius = new CornerRadius(4),
                Background = XRatioPalette.Danger,
                VerticalAlignment = VerticalAlignment.Center
            };

        var titleBar = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            MinHeight = browserAction ? 32 : 30,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                Place(new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = browserAction ? 10 : 9,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        titleMarker,
                        new TextBlock
                        {
                            Text = title,
                            FontSize = browserAction ? 14 : 13,
                            FontWeight = FontWeight.SemiBold,
                            Foreground = XRatioPalette.Ink,
                            VerticalAlignment = VerticalAlignment.Center
                        }
                    }
                }),
                Place(close, column: 1)
            }
        };

        titleBar.Children[0].PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(titleBar).Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonPressed)
                dialog.BeginMoveDrag(e);
        };

        confirm.Click += (_, _) =>
        {
            confirmed = true;
            dialog.Close();
        };
        close.Click += (_, _) => dialog.Close();
        cancel.Click += (_, _) => dialog.Close();

        var actions = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
            ColumnSpacing = 8,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Children =
            {
                Place(cancel, column: 1),
                Place(confirm, column: 2)
            }
        };

        var messageSurface = new Border
        {
            Background = browserAction ? XRatioPalette.MetricSurface : Brushes.Transparent,
            BorderBrush = browserAction ? XRatioPalette.Border : Brushes.Transparent,
            BorderThickness = browserAction ? new Thickness(1) : new Thickness(0),
            CornerRadius = browserAction ? new CornerRadius(8) : new CornerRadius(0),
            Padding = browserAction ? new Thickness(12, 10) : new Thickness(0),
            Child = new TextBlock
            {
                Text = message,
                Foreground = XRatioPalette.Ink,
                FontSize = browserAction ? 13 : 13.5,
                LineHeight = browserAction ? 19 : 20,
                TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                MaxWidth = browserAction ? 350 : 382
            }
        };

        dialog.Content = new Border
        {
            Background = XRatioPalette.Surface,
            BorderBrush = XRatioPalette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(browserAction ? 14 : 13),
            Margin = new Thickness(6),
            Padding = new Thickness(18, 16, 18, 16),
            Child = new StackPanel
            {
                Spacing = browserAction ? 12 : 14,
                Children =
                {
                    new Border
                    {
                        BorderBrush = browserAction ? Brushes.Transparent : XRatioPalette.Border,
                        BorderThickness = browserAction ? new Thickness(0) : new Thickness(0, 0, 0, 1),
                        Padding = browserAction ? new Thickness(0) : new Thickness(0, 0, 0, 12),
                        Child = titleBar
                    },
                    messageSurface,
                    new Border
                    {
                        BorderBrush = browserAction ? Brushes.Transparent : XRatioPalette.Border,
                        BorderThickness = browserAction ? new Thickness(0) : new Thickness(0, 1, 0, 0),
                        Padding = browserAction ? new Thickness(0) : new Thickness(0, 12, 0, 0),
                        Child = actions
                    }
                }
            }
        };
        dialog.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
                dialog.Close();
        };
        ApplyLocalization(dialog);
        await dialog.ShowDialog(this);
        return confirmed;
    }
}

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace XRatio.Desktop;

public sealed partial class MainWindow
{
    private static string AbbreviateHash(string infoHash) =>
        infoHash.Length <= 8 ? infoHash : $"{infoHash[..8]}…";

    private static string FormatBytes(long bytes)
    {
        double value = bytes;
        var index = 0;
        while (Math.Abs(value) >= 1024 && index < ByteSuffixes.Length - 1)
        {
            value /= 1024;
            index++;
        }
        return index == 0
            ? $"{value:0} {ByteSuffixes[index]}"
            : $"{value:0.0} {ByteSuffixes[index]}";
    }

    private Control BuildTabLayout(string title, string subtitle, Control surface)
    {
        return new Border
        {
            Background = Brushes.Transparent,
            Padding = new Thickness(30, 26, 30, 30),
            Child = new Grid
            {
                RowDefinitions = new RowDefinitions("Auto,*"),
                RowSpacing = 18,
                Children =
                {
                    BuildTabHeading(title, subtitle),
                    Place(surface, row: 1)
                }
            }
        };
    }

    private static Control BuildTabHeading(string title, string subtitle)
    {
        return new StackPanel
        {
            Spacing = 5,
            Children =
            {
                new TextBlock
                {
                    Text = title,
                    FontSize = 25,
                    FontWeight = FontWeight.Bold,
                    Foreground = XRatioPalette.Ink,
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap
                },
                new TextBlock
                {
                    Text = subtitle,
                    FontSize = 12,
                    Foreground = XRatioPalette.Muted,
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap
                }
            }
        };
    }

    private static Border BuildListSurface(Control list)
    {
        return new Border
        {
            Background = XRatioPalette.SurfaceRaised,
            BorderBrush = XRatioPalette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(14),
            Child = list
        };
    }

    private static Border BuildSettingsSection(
        string title,
        string subtitle,
        Control body,
        double bottomPadding = 22)
    {
        return new Border
        {
            BorderBrush = XRatioPalette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(0, 18, 0, bottomPadding),
            Margin = new Thickness(0),
            Child = new StackPanel
            {
                Spacing = 14,
                Children =
                {
                    new StackPanel
                    {
                        Spacing = 3,
                        Children =
                        {
                            new TextBlock
                            {
                                Text = title,
                                FontSize = 13,
                                FontWeight = FontWeight.Bold,
                                Foreground = XRatioPalette.Ink
                            },
                            new TextBlock
                            {
                                Text = subtitle,
                                FontSize = 11.5,
                                Foreground = XRatioPalette.Muted,
                                TextWrapping = Avalonia.Media.TextWrapping.Wrap
                            }
                        }
                    },
                    body
                }
            }
        };
    }

    private static StackPanel BuildSettingsBody(params Control[] controls)
    {
        var body = new StackPanel { Spacing = 12 };
        foreach (var control in controls)
            body.Children.Add(control);
        return body;
    }

    private static Grid BuildFieldGrid(params (string Label, Control Editor)[] fields)
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("220,*"),
            RowSpacing = 10,
            ColumnSpacing = 18
        };
        for (var index = 0; index < fields.Length; index++)
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

        for (var index = 0; index < fields.Length; index++)
            AddField(grid, index, fields[index].Label, fields[index].Editor);
        return grid;
    }

    private static StackPanel BuildToggleGroup(params CheckBox[] toggles)
    {
        var group = new StackPanel { Spacing = 8 };
        foreach (var toggle in toggles)
            group.Children.Add(toggle);
        return group;
    }

    private static void ConfigureList(ListBox list)
    {
        list.Background = Brushes.Transparent;
        list.BorderThickness = new Thickness(0);
        list.Foreground = XRatioPalette.Ink;
        list.FontSize = 12;
        list.FontFeatures = XRatioPalette.TabularNumbers;
        list.Padding = new Thickness(0);
    }

    private static void ConfigureTextBox(TextBox input, string watermark)
    {
        input.Background = XRatioPalette.SurfaceRaised;
        input.BorderBrush = XRatioPalette.Border;
        input.BorderThickness = new Thickness(1);
        input.CornerRadius = new CornerRadius(4);
        input.Foreground = XRatioPalette.Ink;
        input.FontSize = 13;
        input.FontFeatures = XRatioPalette.TabularNumbers;
        input.MinHeight = 36;
        input.MinWidth = 180;
        input.Width = 220;
        input.Padding = new Thickness(11, 7);
        input.PlaceholderText = watermark;
        input.HorizontalAlignment = HorizontalAlignment.Left;
    }

    private static void ConfigureSimulationSpeedInput(TextBox input, string watermark)
    {
        ConfigureTextBox(input, watermark);
        input.MinWidth = 64;
        input.Width = 64;
        input.Padding = new Thickness(8, 6);
    }

    private static void ConfigureComboBox(ComboBox comboBox, double width)
    {
        comboBox.Background = XRatioPalette.SurfaceRaised;
        comboBox.BorderBrush = XRatioPalette.Border;
        comboBox.BorderThickness = new Thickness(1);
        comboBox.CornerRadius = new CornerRadius(4);
        comboBox.Foreground = XRatioPalette.Ink;
        comboBox.MinHeight = 36;
        comboBox.Width = width;
        comboBox.HorizontalAlignment = HorizontalAlignment.Left;
    }

    private static Control BuildLanguageOption(string? value)
    {
        var index = UiText.LanguageIndex(value);
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = new Cursor(StandardCursorType.Arrow),
            Children =
            {
                BuildFlagIcon(UiText.FlagCodeAt(index)),
                new TextBlock
                {
                    Text = UiText.DisplayNameAt(index),
                    Foreground = XRatioPalette.Ink,
                    VerticalAlignment = VerticalAlignment.Center,
                    Cursor = new Cursor(StandardCursorType.Arrow)
                }
            }
        };
    }

    private static Control BuildFlagIcon(string code)
    {
        const double width = 22;
        const double height = 14;
        var canvas = new Canvas
        {
            Width = width,
            Height = height,
            ClipToBounds = true,
            Margin = new Thickness(0, 0, 1, 0),
            IsHitTestVisible = false
        };

        void Add(Control control, double left = 0, double top = 0)
        {
            Canvas.SetLeft(control, left);
            Canvas.SetTop(control, top);
            canvas.Children.Add(control);
        }

        Border Block(string color, double blockWidth = width, double blockHeight = height) =>
            new()
            {
                Background = new SolidColorBrush(Color.Parse(color)),
                Width = blockWidth,
                Height = blockHeight
            };

        void Band(string color, double top, double bandHeight) => Add(Block(color, width, bandHeight), 0, top);

        switch (code)
        {
            case "US":
                Add(Block("#FFFFFF"));
                for (var stripe = 0; stripe < 7; stripe++)
                    Band(stripe % 2 == 0 ? "#C83B45" : "#FFFFFF", stripe * 2, 2);
                Add(Block("#315AA8", 10, 8));
                break;
            case "FR":
                Add(Block("#315AA8", 7, height));
                Add(Block("#FFFFFF", 8, height), 7);
                Add(Block("#C83B45", 7, height), 15);
                break;
            case "ES":
                Band("#C83B45", 0, 3);
                Band("#F1C453", 3, 8);
                Band("#C83B45", 11, 3);
                break;
            case "DE":
                Band("#20242B", 0, 4.67);
                Band("#C84A4A", 4.67, 4.67);
                Band("#E4B84C", 9.34, 4.66);
                break;
            case "IT":
                Add(Block("#4B9B6B", 7, height));
                Add(Block("#FFFFFF", 8, height), 7);
                Add(Block("#C83B45", 7, height), 15);
                break;
            case "PT":
                Add(Block("#3D8D62", 8, height));
                Add(Block("#C83B45", 14, height), 8);
                Add(new Border
                {
                    Background = new SolidColorBrush(Color.Parse("#F1C453")),
                    Width = 5,
                    Height = 5,
                    CornerRadius = new CornerRadius(3)
                }, 6, 4.5);
                break;
            case "JP":
                Add(Block("#FFFFFF"));
                Add(new Border
                {
                    Background = new SolidColorBrush(Color.Parse("#C83B45")),
                    Width = 8,
                    Height = 8,
                    CornerRadius = new CornerRadius(4)
                }, 7, 3);
                break;
            case "CN":
                Add(Block("#C83B45"));
                Add(new TextBlock
                {
                    Text = "★",
                    Foreground = new SolidColorBrush(Color.Parse("#F1C453")),
                    FontSize = 8,
                    FontWeight = FontWeight.Bold,
                    Width = 9,
                    Height = 9,
                    TextAlignment = TextAlignment.Center
                }, 2, 1);
                break;
            case "SA":
                Add(Block("#2F8A68"));
                Add(Block("#FFFFFF", 12, 1), 5, 7);
                break;
            case "RU":
                Band("#FFFFFF", 0, 4.67);
                Band("#3F68A8", 4.67, 4.67);
                Band("#C83B45", 9.34, 4.66);
                break;
            default:
                Add(Block("#8994A6"));
                break;
        }

        Add(new Border
        {
            Width = width,
            Height = height,
            BorderBrush = new SolidColorBrush(Color.Parse("#728096")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(2),
            Background = Brushes.Transparent
        });
        return canvas;
    }

    private static void ConfigureCheckBox(CheckBox checkBox)
    {
        checkBox.Foreground = XRatioPalette.Ink;
        checkBox.FontSize = 13;
        checkBox.HorizontalAlignment = HorizontalAlignment.Left;
        checkBox.MinHeight = 36;
        checkBox.Margin = new Thickness(0);
    }

    /// <summary>Picks the sentence that matches how the current system works.</summary>
    private static string ForPlatform(string windows, string linux) =>
        OperatingSystem.IsLinux() ? linux : windows;

    private static void ConfigureContextMenuItem(MenuItem item)
    {
        item.Foreground = XRatioPalette.Ink;
        item.FontSize = 12;
        item.MinHeight = 36;
        item.Padding = new Thickness(10, 8);
    }

    private static void ConfigureGuideButton(Button button)
    {
        button.Classes.Add("guide-action");
        button.Background = Brushes.Transparent;
        button.BorderBrush = XRatioPalette.Border;
        button.BorderThickness = new Thickness(1);
        button.CornerRadius = new CornerRadius(17);
        button.Foreground = XRatioPalette.Muted;
        button.FontFamily = DesktopTypography.IconFamily;
        button.FontSize = 15;
        button.FontWeight = FontWeight.SemiBold;
        button.HorizontalContentAlignment = HorizontalAlignment.Center;
        button.VerticalContentAlignment = VerticalAlignment.Center;
        button.Width = 36;
        button.MinWidth = 36;
        button.Height = 36;
        button.MinHeight = 36;
        button.Padding = new Thickness(0);
        button.Styles.Add(new Style(selector =>
            selector.OfType<Button>().Class("guide-action").Class(":pointerover"))
        {
            Setters =
            {
                new Setter(Button.BackgroundProperty, Brushes.Transparent),
                new Setter(Button.BorderBrushProperty, XRatioPalette.Accent),
                new Setter(Button.ForegroundProperty, XRatioPalette.Accent),
                new Setter(Button.CornerRadiusProperty, new CornerRadius(17))
            }
        });
        button.Styles.Add(new Style(selector =>
            selector.OfType<Button>().Class("guide-action").Class(":pressed"))
        {
            Setters =
            {
                new Setter(Button.BackgroundProperty, XRatioPalette.AccentSoft),
                new Setter(Button.BorderBrushProperty, XRatioPalette.Accent),
                new Setter(Button.ForegroundProperty, XRatioPalette.Accent),
                new Setter(Button.CornerRadiusProperty, new CornerRadius(17))
            }
        });
    }

    private static Grid BuildCloseGlyph(double size = CloseGlyphSize)
    {
        var glyph = new Grid
        {
            Tag = "CloseGlyph",
            Width = size,
            Height = size,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            ClipToBounds = false
        };

        foreach (var angle in new[] { 45d, -45d })
        {
            glyph.Children.Add(new Border
            {
                Tag = "CloseGlyphStroke",
                Width = size,
                Height = 1.5,
                CornerRadius = new CornerRadius(0.75),
                Background = XRatioPalette.Subtle,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
                RenderTransform = new RotateTransform(angle)
            });
        }

        return glyph;
    }

    private static Button CreateButton(string content, ButtonTone tone, double minWidth)
    {
        var button = new Button { Content = content };
        StyleButton(button, tone, minWidth);
        return button;
    }

    private static void SetCloseButtonHoverState(Button button, bool hovered)
    {
        button.Background = hovered ? XRatioPalette.NeutralSoft : Brushes.Transparent;
        button.BorderBrush = hovered ? XRatioPalette.NavBorder : Brushes.Transparent;
        button.BorderThickness = hovered ? new Thickness(1) : new Thickness(0);
        button.Foreground = hovered ? XRatioPalette.Ink : XRatioPalette.Subtle;
        button.Opacity = hovered ? 1 : 0.78;
        var radius = Math.Min(button.Width, button.Height) / 2;
        button.CornerRadius = double.IsNaN(radius) || double.IsInfinity(radius)
            ? new CornerRadius(12)
            : new CornerRadius(radius);
        if (button.Content is PathIcon icon)
            icon.Foreground = hovered ? XRatioPalette.Ink : XRatioPalette.Subtle;
        if (button.Content is TextBlock glyph)
            glyph.Foreground = hovered ? XRatioPalette.Ink : XRatioPalette.Subtle;
        if (button.Content is Grid closeGlyph)
        {
            foreach (var stroke in closeGlyph.Children.OfType<Border>()
                         .Where(child => Equals(child.Tag, "CloseGlyphStroke")))
            {
                stroke.Background = hovered ? XRatioPalette.Ink : XRatioPalette.Subtle;
            }
        }
    }

    private static void StyleButton(Button button, ButtonTone tone, double minWidth)
    {
        button.Background = tone switch
        {
            ButtonTone.Primary => XRatioPalette.Accent,
            ButtonTone.DangerStrong => XRatioPalette.Danger,
            ButtonTone.Danger => XRatioPalette.DangerSoft,
            ButtonTone.Secondary => XRatioPalette.SurfaceRaised,
            _ => Brushes.Transparent
        };
        button.BorderBrush = tone switch
        {
            ButtonTone.Primary => XRatioPalette.Accent,
            ButtonTone.DangerStrong => XRatioPalette.Danger,
            ButtonTone.Danger => XRatioPalette.DangerBorder,
            ButtonTone.Secondary => XRatioPalette.Border,
            _ => Brushes.Transparent
        };
        button.BorderThickness = tone is ButtonTone.Primary or ButtonTone.DangerStrong
            ? new Thickness(0)
            : new Thickness(1);
        button.CornerRadius = new CornerRadius(5);
        button.Foreground = tone switch
        {
            ButtonTone.Primary => XRatioPalette.OnAccent,
            ButtonTone.DangerStrong => XRatioPalette.OnAccent,
            ButtonTone.Danger => XRatioPalette.Danger,
            _ => XRatioPalette.Ink
        };
        button.FontSize = 11.5;
        button.FontWeight = FontWeight.SemiBold;
        button.HorizontalContentAlignment = HorizontalAlignment.Center;
        button.VerticalContentAlignment = VerticalAlignment.Center;
        button.MinHeight = 36;
        button.MinWidth = minWidth;
        button.Padding = new Thickness(13, 7);
    }

    private static void AddField(Grid grid, int row, string label, Control editor)
    {
        var fieldLabel = new TextBlock
        {
            Text = label,
            FontSize = 13,
            Foreground = XRatioPalette.Ink,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetLabeledBy(editor, fieldLabel);
        grid.Children.Add(Place(fieldLabel, row));
        grid.Children.Add(Place(editor, row, 1));
    }

    private enum ButtonTone
    {
        Primary,
        Danger,
        DangerStrong,
        Secondary,
        Quiet
    }

    private static T Place<T>(T control, int row = 0, int column = 0) where T : Control
    {
        Grid.SetRow(control, row);
        Grid.SetColumn(control, column);
        return control;
    }

    private static IEnumerable<Control> Descendants(Control root)
    {
        yield return root;

        if (root is Panel panel)
        {
            foreach (var child in panel.Children)
            {
                foreach (var descendant in Descendants(child))
                    yield return descendant;
            }
        }

        if (root is ContentControl contentControl && contentControl.Content is Control content)
        {
            foreach (var descendant in Descendants(content))
                yield return descendant;
        }

        if (root is Decorator decorator && decorator.Child is Control decoratedChild)
        {
            foreach (var descendant in Descendants(decoratedChild))
                yield return descendant;
        }

        if (root is ItemsControl itemsControl)
        {
            foreach (var item in itemsControl.Items.OfType<Control>())
            {
                foreach (var descendant in Descendants(item))
                    yield return descendant;
            }
        }
    }
}

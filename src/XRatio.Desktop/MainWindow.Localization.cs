using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace XRatio.Desktop;

public sealed partial class MainWindow
{
    private void ApplyTheme(string? themeMode, string? accentColor = null)
    {
        var normalized = NormalizeThemeMode(themeMode);
        var normalizedAccent = NormalizeAccentColor(accentColor ?? _settings.AccentColor);
        XRatioPalette.Apply(normalized, normalizedAccent);
        App.ApplyThemeVariant(normalized, normalizedAccent);
    }

    private string SelectedThemeMode() =>
        _themeMode.SelectedIndex >= 0 && _themeMode.SelectedIndex < ThemePalette.Options.Count
            ? ThemePalette.Options[_themeMode.SelectedIndex]
            : ThemePalette.Light;

    private string SelectedAccentColor() =>
        _accentColor.SelectedIndex >= 0 && _accentColor.SelectedIndex < AccentPalette.Options.Count
            ? AccentPalette.Options[_accentColor.SelectedIndex]
            : AccentPalette.Blue;

    private string SelectedLanguage() =>
        UiText.At(_languageMode.SelectedIndex);

    private void ApplyLocalization(Control? root = null)
    {
        var surface = root ?? Content as Control;
        if (surface is null)
            return;

        ApplyEditorNames();
        _suppressLanguageSelection = true;
        try
        {
            LocalizeTree(surface);
        }
        finally
        {
            _suppressLanguageSelection = false;
        }

        ApplySettingsTooltips();
        RefreshHttpsBlockedBanner();
        _status.Text = L(_statusCanonicalText);
        _autostartCapability.Text = $"{L("Autostart")}: {L(_autostart.Capability.Description)}";
        _certificateCapability.Text = $"{L("Certificates")}: {L(_certificates.Capability.Description)}";
        // Keep the compact action label anchored to the canonical key. A
        // previous locale can have already translated the TextBlock, so using
        // the current value here would make language switches one-way.
        _updateIndicatorLabel.Text = UiText.UpdateIndicatorLabel(_language);
        RefreshUpdateIndicatorState();
        RefreshOnboarding();

        if (root is Window window)
            window.Title = UiText.TranslateMessage(window.Title ?? string.Empty, _language);
    }

    /// <summary>Translates only the given subtree, without refreshing global surfaces.</summary>
    private void LocalizeTree(Control surface)
    {
        foreach (var control in Descendants(surface))
        {
            if (AutomationProperties.GetName(control) is string accessibleName && !string.IsNullOrEmpty(accessibleName))
                AutomationProperties.SetName(control, UiText.TranslateMessage(accessibleName, _language));
            if (ToolTip.GetTip(control) is string tooltipText)
                ToolTip.SetTip(control, UiText.TranslateMessage(tooltipText, _language));

            switch (control)
            {
                case TextBlock textBlock when Equals(textBlock.Tag, "OnboardingSidebarLabel"):
                    // The compact navigation label is a product name, not a
                    // localized sentence. Keep it stable in every locale.
                    break;
                case TextBlock textBlock:
                    textBlock.Text = UiText.TranslateMessage(textBlock.Text ?? string.Empty, _language);
                    break;
                case Button button when button.Content is string buttonText:
                    button.Content = UiText.TranslateMessage(buttonText, _language);
                    break;
                case CheckBox checkBox when checkBox.Content is string checkBoxText:
                    checkBox.Content = UiText.TranslateMessage(checkBoxText, _language);
                    break;
                case TextBox textBox:
                    textBox.PlaceholderText = UiText.TranslateMessage(textBox.PlaceholderText ?? string.Empty, _language);
                    break;
                case TabItem tabItem when tabItem.Header is Control header:
                    foreach (var headerText in Descendants(header).OfType<TextBlock>())
                        headerText.Text = UiText.TranslateMessage(headerText.Text ?? string.Empty, _language);
                    break;
                case MenuItem menuItem when menuItem.Header is string menuText:
                    menuItem.Header = UiText.TranslateMessage(menuText, _language);
                    break;
                case TabItem tabItem when tabItem.Header is string tabText:
                    tabItem.Header = UiText.TranslateMessage(tabText, _language);
                    break;
                case ComboBox comboBox:
                    LocalizeComboItems(comboBox);
                    break;
            }
        }
    }

    private string L(string text) => UiText.TranslateMessage(text, _language);

    private void SetStatus(string canonicalText)
    {
        _statusCanonicalText = canonicalText;
        _status.Text = L(canonicalText);
        ToolTip.SetTip(_status, _status.Text);
    }

    private void ApplySettingsTooltips()
    {
        SetTooltip(_port, "The localhost port used by XRatio's HTTP proxy. Keep it free and use the same port in qBittorrent.");
        SetTooltip(_minimumPeers, "Minimum incomplete peers required before ratio shaping adds calculated upload.");
        SetTooltip(_onlyTrackers, "Blocks non-tracker traffic so XRatio stays focused on tracker announce requests.");
        SetTooltip(_onlyLocal, "Keeps the proxy bound to localhost. This required security boundary cannot be disabled.");
        SetTooltip(_proxyDebugLogging, ForPlatform(
            "Writes redacted proxy diagnostics to %APPDATA%\\XRatio\\proxy_debug.log. Log files are retained for up to 7 days and rotated at 1 MiB. Enable only while troubleshooting.",
            "Writes redacted proxy diagnostics to ~/.config/XRatio/proxy_debug.log. Log files are retained for up to 7 days and rotated at 1 MiB. Enable only while troubleshooting."));
        SetTooltip(_downloadRatioMin, "Lower bound for upload credited per actual download during announce shaping.");
        SetTooltip(_downloadRatioMax, "Upper bound for upload credited per actual download during announce shaping.");
        SetTooltip(_uploadRatioMin, "Lower bound for the upload multiplier applied to actual upload.");
        SetTooltip(_uploadRatioMax, "Upper bound for the upload multiplier applied to actual upload.");
        SetTooltip(_boost, "Maximum extra upload boost used during a shaped announce, in KiB/s.");
        SetTooltip(_boostChance, "Percentage chance, from 0 to 100, that the extra upload boost is applied.");
        SetTooltip(_noDownload, "Always enabled: reports zero downloaded bytes. Use Pause or Stop to suspend rewriting.");
        SetTooltip(_pretendSeed, "Does not increase your ratio. When enabled, completed torrents are reported with left=0 so the tracker sees them as seeding; active downloads keep their remaining bytes.");
        SetTooltip(_themeMode, "Changes the visual theme without changing proxy behavior.");
        SetTooltip(_accentColor, "Changes the interface accent color without changing proxy behavior.");
        SetTooltip(_trayIconStyle, "Chooses whether the notification-area icon uses color states or monochrome.");
        SetTooltip(_languageMode, "Changes the language used by the XRatio interface.");
        SetTooltip(_autoStart, ForPlatform(
            "Starts XRatio automatically with your Windows session.",
            "Starts XRatio automatically with your session."));
        SetTooltip(_showTrayIcon, ForPlatform(
            "Keeps an XRatio icon in the Windows notification area.",
            "Keeps an XRatio icon in the notification area, when your desktop has one."));
        SetTooltip(_startMinimized, "Starts XRatio hidden in the notification area instead of opening the main window.");
        SetTooltip(_certificateConsent, ForPlatform(
            "Confirms that XRatio may add its local CA to the current Windows user's trust store for HTTPS interception.",
            "Confirms that XRatio may add its local CA to the trusted certificates of this computer for HTTPS interception."));
        SetTooltip(_settingsResetAction, "Restores configurable settings to their defaults. Tracked torrents, statistics, onboarding progress and simulation sessions are preserved.");
        // Keep this action on the native arrow cursor. The compact button
        // reveals its text on hover, so the tooltip remains supplemental and
        // must not turn the pointer into the misleading help cursor.
        ToolTip.SetTip(_updateIndicator, L("Download the new version"));
        ToolTip.SetTip(_bugReportButton, L("Report a bug on GitHub"));
        AutomationProperties.SetName(_bugReportButton, L("Report a bug"));
        SetTooltip(_checkUpdatesOnStartup, "Checks GitHub when XRatio starts, then every 6 hours.");
    }

    private void SetTooltip(Control control, string message)
    {
        var localized = L(message);
        ToolTip.SetTip(control, localized);
        var helpCursor = new Cursor(StandardCursorType.Help);
        var textOnly = control is CheckBox;
        if (control is ComboBox comboBox)
        {
            // A selector is an interactive control, not a help target. Keep the
            // tooltip, but never replace the normal arrow with the question-mark
            // cursor while the dropdown or its selected value is under the pointer.
            ApplyNormalCursor(comboBox);
            comboBox.TemplateApplied -= OnTooltipComboBoxTemplateApplied;
            comboBox.TemplateApplied += OnTooltipComboBoxTemplateApplied;
        }
        else if (control is TextBox textBox)
        {
            // Text fields are edited or selected, not help targets. Keep the
            // tooltip on the field label while using the text-selection cursor
            // over the editable value itself.
            ApplyTextBoxCursor(textBox);
            textBox.TemplateApplied -= OnTooltipTextBoxTemplateApplied;
            textBox.TemplateApplied += OnTooltipTextBoxTemplateApplied;
        }
        else
        {
            ApplyTooltipCursor(control, helpCursor, textOnly);
        }
        if (control is CheckBox checkBox)
        {
            // Fluent creates the checkbox glyph and content presenter only
            // when the template is applied. Reapply the split cursor then.
            checkBox.TemplateApplied -= OnTooltipCheckBoxTemplateApplied;
            checkBox.TemplateApplied += OnTooltipCheckBoxTemplateApplied;
        }

        if (control.GetVisualParent() is not Grid grid)
            return;

        var row = Grid.GetRow(control);
        foreach (var label in grid.Children.OfType<TextBlock>())
        {
            if (Grid.GetRow(label) == row)
            {
                ToolTip.SetTip(label, localized);
                label.Cursor = helpCursor;
            }
        }
    }

    private void OnTooltipCheckBoxTemplateApplied(object? sender, TemplateAppliedEventArgs e)
    {
        if (sender is CheckBox checkBox)
            ApplyTooltipCursor(checkBox, new Cursor(StandardCursorType.Help), textOnly: true);
    }

    private static void OnTooltipComboBoxTemplateApplied(object? sender, TemplateAppliedEventArgs e)
    {
        if (sender is ComboBox comboBox)
            ApplyNormalCursor(comboBox);
    }

    private static void OnTooltipTextBoxTemplateApplied(object? sender, TemplateAppliedEventArgs e)
    {
        if (sender is TextBox textBox)
            ApplyTextBoxCursor(textBox);
    }

    private static void ApplyNormalCursor(Control control)
    {
        var arrowCursor = new Cursor(StandardCursorType.Arrow);
        control.Cursor = arrowCursor;
        foreach (var visual in control.GetVisualDescendants())
        {
            if (visual is InputElement inputElement)
                inputElement.Cursor = arrowCursor;
        }
    }

    private static void ApplyTextBoxCursor(TextBox textBox)
    {
        var textCursor = new Cursor(StandardCursorType.Ibeam);
        textBox.Cursor = textCursor;
        foreach (var visual in textBox.GetVisualDescendants())
        {
            if (visual is InputElement inputElement)
                inputElement.Cursor = textCursor;
        }
    }

    private static void ApplyTooltipCursor(Control control, Cursor helpCursor, bool textOnly)
    {
        var defaultCursor = textOnly
            ? new Cursor(StandardCursorType.Arrow)
            : helpCursor;
        control.Cursor = defaultCursor;
        foreach (var visual in control.GetVisualDescendants())
        {
            if (visual is not InputElement inputElement)
                continue;

            inputElement.Cursor = textOnly && IsTooltipTextVisual(visual)
                ? helpCursor
                : defaultCursor;
        }
    }

    private static bool IsTooltipTextVisual(Visual visual) =>
        visual is TextBlock or ContentPresenter ||
        visual.GetType().Name.Contains("TextPresenter", StringComparison.Ordinal);

    private void LocalizeComboItems(ComboBox comboBox)
    {
        if (comboBox.ItemsSource is not IEnumerable<string> items)
            return;

        var values = items.ToArray();
        if (values.Length == 0)
            return;

        var selectedIndex = comboBox.SelectedIndex;
        var translated = values
            .Select(value => UiText.TranslateAny(value, _language))
            .ToArray();
        if (values.SequenceEqual(translated, StringComparer.Ordinal))
            return;

        comboBox.ItemsSource = translated;
        if (selectedIndex >= 0 && selectedIndex < translated.Length)
            comboBox.SelectedIndex = selectedIndex;
    }

    private void RefreshNavigationStyles()
    {
        foreach (var (button, row) in _navigationItems)
        {
            var selected = button.Tag is int tabIndex && tabIndex == _tabs.SelectedIndex;
            row.Background = selected ? XRatioPalette.NavSelected : Brushes.Transparent;
            row.BorderBrush = Brushes.Transparent;
            row.BorderThickness = new Thickness(0);
            row.CornerRadius = new CornerRadius(10);

            ColorNavigation(row, selected);
        }

        foreach (var tab in _tabs.Items.OfType<TabItem>())
        {
            var selected = ReferenceEquals(tab, _tabs.SelectedItem);
            tab.Background = Brushes.Transparent;
            tab.BorderBrush = Brushes.Transparent;
            tab.BorderThickness = new Thickness(0);
            tab.CornerRadius = new CornerRadius(0);
            if (tab.Header is Control header)
            {
                var row = Descendants(header)
                    .OfType<Border>()
                    .FirstOrDefault(border => Equals(border.Tag, "NavRow"));
                if (row is not null)
                {
                    row.Background = selected ? XRatioPalette.NeutralSoft : Brushes.Transparent;
                    row.BorderBrush = Brushes.Transparent;
                    row.BorderThickness = new Thickness(0);
                    row.CornerRadius = new CornerRadius(10);
                }

                ColorNavigation(header, selected);
            }
        }
    }

    private static void ColorNavigation(Control root, bool selected)
    {
        var iconBrush = selected ? XRatioPalette.Accent : XRatioPalette.Muted;
        foreach (var control in Descendants(root))
        {
            if (control is Shape { Tag: "NavIcon" } icon)
                icon.Stroke = iconBrush;
            else if (control is TextBlock text &&
                     text.Tag is not ("OnboardingChecklistStatus" or
                         "OnboardingChecklistAction" or
                         "OnboardingChecklistProgress"))
                text.Foreground = Equals(text.Tag, "NavIcon")
                    ? iconBrush
                    : selected ? XRatioPalette.Accent : XRatioPalette.Ink;
        }
    }
}

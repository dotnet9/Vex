namespace Vex.Modules.Shell.ViewModels;

public sealed partial class ShellAppearanceViewModel
{
        private void ApplyUiDensity(string density)
    {
        if (global::Avalonia.Application.Current is not { } app) return;
        var (caption, body, subtitle, title, display, hSm, hMd, hLg, padSm, padMd, padLg, rowH, icon) = density switch
        {
            "compact" => (11.0, 12.0, 14.0, 17.0, 22.0, 24.0, 28.0, 34.0, 4.0, 8.0, 12.0, 26.0, 14.0),
            "relaxed" => (13.0, 15.0, 17.0, 21.0, 28.0, 32.0, 36.0, 44.0, 8.0, 12.0, 18.0, 36.0, 18.0),
            _ => (12.0, 14.0, 16.0, 20.0, 26.0, 28.0, 32.0, 38.0, 6.0, 10.0, 14.0, 30.0, 16.0),
        };
        
        var resources = new Avalonia.Controls.ResourceDictionary();
        ApplyChromeDensity(resources, density);
        resources["VexDensityFontSizeCaption"] = caption;
        resources["VexDensityFontSizeBody"] = body;
        
        resources["VexDensityFontSizeBodySm"] = body - 1;
        resources["VexDensityFontSizeSubtitle"] = subtitle;
        resources["VexDensityFontSizeTitle"] = title;
        resources["VexDensityFontSizeDisplay"] = display;
        resources["VexDensityControlHeightSm"] = hSm;
        resources["VexDensityControlHeightMd"] = hMd;
        resources["VexDensityControlHeightLg"] = hLg;
        resources["VexDensityPaddingSm"] = padSm;
        resources["VexDensityPaddingMd"] = padMd;
        resources["VexDensityPaddingLg"] = padLg;
        
        
        
        resources["VexDensityCornerRadiusSm"] = new Avalonia.CornerRadius(6 * _radiusScale);
        resources["VexDensityCornerRadiusMd"] = new Avalonia.CornerRadius(8 * _radiusScale);
        resources["VexDensityCornerRadiusLg"] = new Avalonia.CornerRadius(10 * _radiusScale);
        resources["VexDensityCornerRadiusPill"] = new Avalonia.CornerRadius(999 * _radiusScale);
        
        
        resources["VexDensityCornerRadiusXs"] = new Avalonia.CornerRadius(4 * _radiusScale);
        resources["VexDensityCornerRadiusPopover"] = new Avalonia.CornerRadius(16 * _radiusScale);
        resources["VexDensityRowHeight"] = rowH;
        resources["VexDensityIconSize"] = icon;
        
        
        resources["VexZoomDockHeight"] = hMd;
        
        resources["VexZoomDockStatusHeight"] = hSm - 8;
        resources["VexZoomDockPadding"] = new Avalonia.Thickness(padSm - 1, 0);
        resources["VexZoomDockGap"] = padSm;
        resources["VexZoomDockSliderWidth"] = hMd * 1.875;
        resources["VexZoomDockResetHeight"] = hMd - 9;
        resources["VexZoomDockDividerHeight"] = hMd - 17;
        resources["VexZoomDockIconSize"] = icon + 2;
        
        
        var segScale = hSm / 28;
        resources["VexSegmentedScale"] = segScale;
        
        
        resources["VexSegmentedInset"] = new Avalonia.Thickness(padSm / 2);
        resources["VexSegmentedHeightView"] = 26 * segScale;
        resources["VexSegmentedPaddingView"] = new Avalonia.Thickness(14, 3 * segScale);
        resources["VexSegmentedPaddingMcp"] = new Avalonia.Thickness(10, 4 * segScale);
        resources["VexSegmentedHeightDensity"] = 22 * segScale;
        resources["VexSegmentedPaddingDensity"] = new Avalonia.Thickness(10, 2 * segScale);
        resources["VexSegmentedHeightRenderDensity"] = 24 * segScale;
        
        resources["VexSegmentedPaddingPref"] = new Avalonia.Thickness(6, 4 * segScale);

        ((Avalonia.Controls.ResourceDictionary)app.Resources).SetItems(resources);
    }

    private static void ApplyChromeDensity(Avalonia.Controls.ResourceDictionary resources, string density)
    {
        var step = density switch { "compact" => -1, "relaxed" => 1, _ => 0 };
        double Size(double normal, double delta = 4) => normal + step * delta;
        double Space(double normal) => Math.Round(normal * (1 + step * .2), 1);
        void Set(string key, object value) => resources["VexUi" + key] = value;
        void Pad(string key, double x, double y) => Set(key, new Avalonia.Thickness(Space(x), Space(y)));

        Set("HeaderHeight", Size(36));
        Set("ControlHeight", Size(28));
        Set("SmallButtonHeight", Size(26, 2));
        Set("SelectionButtonHeight", Size(30));
        Set("FieldHeight", Size(32));
        Set("ListRowHeight", Size(28));
        Set("FolderRowHeight", Size(24, 2));
        Set("MenuRowHeight", Size(32));
        Set("NavigationHeight", Size(48, 6));
        Set("NavigationBottomHeight", Size(40, 4));
        Set("FormatIconSize", Size(18, 1));
        Set("FindHeight", Size(45, 6));
        Set("FindFieldHeight", Size(30));
        Set("DialogButtonHeight", Size(36));
        Set("PreferencesRowHeight", Size(53, 8));
        Set("PreferencesNavigationHeight", Size(40));
        Set("MenuFontSize", Size(14, 0));
        Set("SmallFontSize", Size(11, 0.5));
        Set("OutlineFontSize", Size(12, 1));
        Set("OutlineNumberFontSize", Size(11, 1));
        Set("OutlineLineHeight", Size(19.2, 1.6));
        Set("SmallLineHeight", Size(17.6, .8));
        Set("CaptionLineHeight", Size(19.2, 1.6));
        
        Set("OutlinePanelTitleFontSize", Size(12, 1));
        Set("OutlinePanelNumberFontSize", Size(11, 1));
        Set("OutlinePanelTitleLineHeight", Size(19.2, 1.6));
        Set("OutlinePanelNumberLineHeight", Size(17.6, .8));
        Set("OutlinePanelRowMinHeight", Size(32));
        Set("OutlinePanelRowPadding", new Avalonia.Thickness(0, Space(6), Space(6), Space(6)));
        Set("BodyLineHeight", Size(21, 1.5));
        foreach (var gap in new[] { 4, 6, 7, 8, 16, 24 })
            Set("Gap" + gap, Space(gap));
        Pad("HeaderPadding", 12, 0);
        Pad("SearchPadding", 10, 0);
        Pad("ListPadding", 8, 0);
        Pad("TitleMenuPadding", 10, 0);
        Pad("FolderPadding", 4, 0);
        Pad("MenuPadding", 10, 5);
        Pad("MenuInset", 6, 6);
        Pad("FieldPadding", 9, 5);
        Pad("DialogPadding", 22, 22);
        Pad("DialogActionPadding", 16, 8);
        Pad("ActionPadding", 16, 5);
        Pad("SelectionPadding", 8, 5);
        Pad("PreferencesContentPadding", 20, 20);
        Pad("PreferencesRowPadding", 0, 10);
        Pad("PreferencesNavigationPadding", 12, 9);
        Pad("ToolbarButtonPadding", 8, 4);
        Pad("FindPadding", 12, 7);
        Pad("FindActionPadding", 12, 2);
        Pad("FindFieldPadding", 10, 5);
        Pad("PanelPadding", 14, 14);
        Pad("MapToolPadding", 7, 4);
        Set("MapOptionMargin", new Avalonia.Thickness(0, 0, 0, Space(11)));
        Pad("MapHeaderPadding", 10, 4);
        Pad("LanguagePadding", 10, 6);
        Pad("CardPadding", 10, 10);
        Set("OutlinePadding", new Avalonia.Thickness(0, Space(6), Space(6), Space(6)));
        Set("NavigationPadding", new Avalonia.Thickness(0, Space(10), 0, 0));
        Set("ToolbarItemMargin", new Avalonia.Thickness(0, 0, Space(4), 0));
        Set("MenuSeparatorMargin", new Avalonia.Thickness(4, Space(4)));
        Set("ZoomPadding", new Avalonia.Thickness(Space(5), 0));
        Set("ZoomSliderWidth", Size(72, 8));
        Set("ZoomResetHeight", Size(22, 2));
        
        double Dialog(double normal) => Math.Round(normal * (1 + step * .06));
        Set("PreferencesCardWidth", Dialog(675));
        Set("PreferencesCardHeight", Dialog(700));
        Set("PreferencesNavigationWidth", Dialog(147));
        Set("AppearanceMenuWidth", Dialog(430));
        Set("LanguageMenuWidth", Dialog(248));
        Set("GalleryPaneHeight", Dialog(375));
    }
}

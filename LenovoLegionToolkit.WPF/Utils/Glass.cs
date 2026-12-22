using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using LenovoLegionToolkit.Lib.Settings;
using LenovoLegionToolkit.Lib.Utils;
using Microsoft.Win32;

namespace LenovoLegionToolkit.WPF.Utils;

/// <summary>
/// The "liquid glass" look: Windows blurs what is behind the main window, and cards are clear panes with a bright rim.
/// The blur is done by the desktop compositor, so it costs the app nothing even without hardware acceleration.
/// Cards use plain gradient brushes; there are no WPF effects, which would be slow when drawing on the CPU.
/// </summary>
public static class Glass
{
    private const string CardBackgroundKey = "GlassCardBackgroundBrush";
    private const string CardBorderKey = "GlassCardBorderBrush";

    /// <summary>Set once at startup. Changing the setting needs a restart.</summary>
    public static bool IsActive { get; private set; }

    /// <summary>
    /// How strongly the theme colour covers the blur. High enough that secondary text stays readable
    /// (contrast of at least 4.5:1) whatever is behind the window.
    /// </summary>
    public static double TintOpacity { get; private set; } = 0.68;

    public static void Initialize(ApplicationSettings settings)
    {
        IsActive = settings.Store.LiquidGlass && IsSupported();
        if (!IsActive)
            return;

        ApplyTheme(true);
        Application.Current.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/Styles/Glass.xaml") });
    }

    public static void ApplyTheme(bool isDark)
    {
        TintOpacity = isDark ? 0.68 : 0.72;

        // A flat fill: a gradient over the whole card cost noticeably more on every scrolled frame.
        var fill = new SolidColorBrush(Color.FromArgb(isDark ? (byte)0x12 : (byte)0xA6, 255, 255, 255));
        fill.Freeze();
        Application.Current.Resources[CardBackgroundKey] = fill;

        Application.Current.Resources[CardBorderKey] = isDark
            ? Gradient((Color.FromArgb(0x55, 255, 255, 255), 0), (Color.FromArgb(0x10, 255, 255, 255), 0.5), (Color.FromArgb(0x28, 255, 255, 255), 1))
            : Gradient((Color.FromArgb(0xFF, 255, 255, 255), 0), (Color.FromArgb(0x18, 0, 0, 0), 0.5), (Color.FromArgb(0x30, 0, 0, 0), 1));
    }

    /// <summary>
    /// Lays the theme colour over the blur. It is the colour the window is cleared with, not a shape drawn over it:
    /// blending a window-sized shape on every frame cost about a quarter of the scrolling frame rate.
    /// </summary>
    public static void TintWindow(Window window)
    {
        if (PresentationSource.FromVisual(window) is not HwndSource { CompositionTarget: { } target }
            || Application.Current.TryFindResource("ApplicationBackgroundBrush") is not SolidColorBrush theme)
            return;

        var color = theme.Color;
        target.BackgroundColor = Color.FromArgb((byte)Math.Round(TintOpacity * 255), color.R, color.G, color.B);
    }

    // Windows 11 22H2 or later, and only while the person has not asked Windows for solid or high contrast surfaces.
    private static bool IsSupported()
    {
        if (Environment.OSVersion.Version.Build < 22621 || SystemParameters.HighContrast)
            return false;

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("EnableTransparency") is not 0;
        }
        catch (Exception ex)
        {
            Log.Instance.Trace($"Couldn't check transparency setting.", ex);
            return true;
        }
    }

    private static LinearGradientBrush Gradient(params (Color Color, double Offset)[] stops)
    {
        var brush = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(0.15, 1) };
        foreach (var (color, offset) in stops)
            brush.GradientStops.Add(new GradientStop(color, offset));

        brush.Freeze();
        return brush;
    }
}

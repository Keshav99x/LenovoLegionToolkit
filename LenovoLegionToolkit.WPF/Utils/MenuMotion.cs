using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace LenovoLegionToolkit.WPF.Utils;

/// <summary>Right-click menus grow out of the point they were opened from instead of appearing all at once.</summary>
public static class MenuMotion
{
    private static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(150);

    public static void Register() =>
        EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.OpenedEvent, new RoutedEventHandler(OnOpened));

    private static void OnOpened(object sender, RoutedEventArgs e)
    {
        if (sender is not ContextMenu menu || !Motion.IsEnabled)
            return;

        var pointer = Mouse.GetPosition(menu);
        menu.RenderTransformOrigin = new Point(
            Math.Clamp(pointer.X / Math.Max(menu.ActualWidth, 1), 0, 1),
            Math.Clamp(pointer.Y / Math.Max(menu.ActualHeight, 1), 0, 1));

        var scale = new ScaleTransform();
        menu.RenderTransform = scale;

        var grow = new DoubleAnimation(0.92, 1, Duration) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        menu.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Duration) { FillBehavior = FillBehavior.Stop });
    }
}

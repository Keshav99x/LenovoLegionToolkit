using System;
using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using LenovoLegionToolkit.WPF.Utils;
using Wpf.Ui.Controls;

namespace LenovoLegionToolkit.WPF.Behaviors;

/// <summary>The knob of a switch stretches while it slides and lands round again.</summary>
public static class ToggleSquashBehavior
{
    private const double Stretch = 1.45;

    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached("IsEnabled", typeof(bool), typeof(ToggleSquashBehavior), new PropertyMetadata(false, OnIsEnabledChanged));

    public static bool GetIsEnabled(DependencyObject obj) => (bool)obj.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject obj, bool value) => obj.SetValue(IsEnabledProperty, value);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ToggleSwitch toggle)
            return;

        toggle.Checked -= Squash;
        toggle.Unchecked -= Squash;

        if (!(bool)e.NewValue)
            return;

        toggle.Checked += Squash;
        toggle.Unchecked += Squash;
    }

    private static void Squash(object sender, RoutedEventArgs e)
    {
        // Only for a change made by the person, not for values filled in while a page loads.
        if (sender is not ToggleSwitch { IsLoaded: true, Template: not null } toggle || !Motion.IsEnabled
            || !(toggle.IsMouseOver || toggle.IsKeyboardFocusWithin))
            return;

        foreach (var name in new[] { "ToggleEllipse", "ActiveToggleEllipse" })
        {
            if (toggle.Template.FindName(name, toggle) is not Ellipse knob || double.IsNaN(knob.Width))
                continue;

            knob.BeginAnimation(FrameworkElement.WidthProperty, new DoubleAnimation(knob.Width * Stretch, TimeSpan.FromMilliseconds(110))
            {
                AutoReverse = true,
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
                FillBehavior = FillBehavior.Stop
            });
        }
    }
}

using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using LenovoLegionToolkit.WPF.Utils;
using Wpf.Ui.Controls;

namespace LenovoLegionToolkit.WPF.Behaviors;

/// <summary>The accent bar of the sidebar glides from the previous page to the new one, stretching on the way.</summary>
public static class NavigationGlideBehavior
{
    private static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(260);

    private static NavigationItem? _previous;

    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached("IsEnabled", typeof(bool), typeof(NavigationGlideBehavior), new PropertyMetadata(false, OnIsEnabledChanged));

    public static bool GetIsEnabled(DependencyObject obj) => (bool)obj.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject obj, bool value) => obj.SetValue(IsEnabledProperty, value);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not NavigationItem item)
            return;

        // Sidebar items live as long as their window, so the handler is not holding on to anything short-lived.
        var descriptor = DependencyPropertyDescriptor.FromProperty(NavigationItem.IsActiveProperty, typeof(NavigationItem));
        descriptor.RemoveValueChanged(item, OnIsActiveChanged);
        if ((bool)e.NewValue)
            descriptor.AddValueChanged(item, OnIsActiveChanged);
    }

    private static void OnIsActiveChanged(object? sender, EventArgs e)
    {
        if (sender is not NavigationItem { IsActive: true } item)
            return;

        var from = _previous;
        _previous = item;

        if (from is null || ReferenceEquals(from, item) || !Motion.IsEnabled || !from.IsVisible || !item.IsVisible
            || PresentationSource.FromVisual(from) != PresentationSource.FromVisual(item)
            || item.Template?.FindName("ActiveRectangle", item) is not FrameworkElement indicator)
            return;

        var distance = from.TranslatePoint(new Point(), item).Y;

        var stretch = new ScaleTransform();
        var move = new TranslateTransform();
        indicator.RenderTransformOrigin = new Point(0.5, 0.5);
        indicator.RenderTransform = new TransformGroup { Children = { stretch, move } };

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(distance, 0, Duration) { EasingFunction = ease });

        var squash = new DoubleAnimationUsingKeyFrames { Duration = Duration };
        squash.KeyFrames.Add(new EasingDoubleKeyFrame(2.0, KeyTime.FromPercent(0.35), ease));
        squash.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromPercent(1.0), ease));
        stretch.BeginAnimation(ScaleTransform.ScaleYProperty, squash);
    }
}

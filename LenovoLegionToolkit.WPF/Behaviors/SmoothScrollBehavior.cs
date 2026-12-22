using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace LenovoLegionToolkit.WPF.Behaviors;

public static class SmoothScrollBehavior
{
    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached(
            "IsEnabled",
            typeof(bool),
            typeof(SmoothScrollBehavior),
            new UIPropertyMetadata(false, OnIsEnabledChanged));

    public static bool GetIsEnabled(DependencyObject obj) => (bool)obj.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject obj, bool value) => obj.SetValue(IsEnabledProperty, value);

    private static readonly DependencyProperty ScrollDataProperty =
        DependencyProperty.RegisterAttached(
            "ScrollData",
            typeof(ScrollViewerScrollData),
            typeof(SmoothScrollBehavior),
            new UIPropertyMetadata(null));

    private static ScrollViewerScrollData GetScrollData(DependencyObject obj) => (ScrollViewerScrollData)obj.GetValue(ScrollDataProperty);
    private static void SetScrollData(DependencyObject obj, ScrollViewerScrollData value) => obj.SetValue(ScrollDataProperty, value);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ScrollViewer scrollViewer)
            return;

        if ((bool)e.NewValue)
        {
            var data = new ScrollViewerScrollData(scrollViewer);
            SetScrollData(scrollViewer, data);
            scrollViewer.PreviewMouseWheel += ScrollViewer_PreviewMouseWheel;
            scrollViewer.PreviewMouseDown += ScrollViewer_UserTookOver;
            scrollViewer.PreviewKeyDown += ScrollViewer_UserTookOver;
        }
        else
        {
            scrollViewer.PreviewMouseWheel -= ScrollViewer_PreviewMouseWheel;
            scrollViewer.PreviewMouseDown -= ScrollViewer_UserTookOver;
            scrollViewer.PreviewKeyDown -= ScrollViewer_UserTookOver;
            var data = GetScrollData(scrollViewer);
            if (data != null)
            {
                data.Stop();
                SetScrollData(scrollViewer, null!);
            }
        }
    }

    private static void ScrollViewer_UserTookOver(object sender, RoutedEventArgs e)
    {
        if (sender is ScrollViewer scrollViewer)
            GetScrollData(scrollViewer)?.Stop();
    }

    private static void ScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not ScrollViewer scrollViewer)
            return;

        if (scrollViewer.ScrollableHeight <= 0)
            return;

        if (e.OriginalSource is DependencyObject source && IsInsideOpenComboBox(source))
            return;

        var data = GetScrollData(scrollViewer);
        if (data == null)
            return;

        data.Scroll(e.Delta);
        e.Handled = true;
    }

    private static bool IsInsideOpenComboBox(DependencyObject source)
    {
        var current = source;
        while (current != null)
        {
            if (current is ComboBox { IsDropDownOpen: true })
                return true;
            current = current is Visual || current is Visual3D
                ? VisualTreeHelper.GetParent(current) ?? LogicalTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }
        return false;
    }

    private class ScrollViewerScrollData
    {
        // How quickly the view catches up with the wheel. At 22 one notch is done in about a third of a second.
        private const double Stiffness = 22.0;
        private const double MaxFrameSeconds = 0.05;

        private readonly ScrollViewer _scrollViewer;
        private double _targetOffset;
        private double _position;
        private double _velocity;
        private TimeSpan _lastFrameTime;
        private bool _isHooked;

        public ScrollViewerScrollData(ScrollViewer scrollViewer)
        {
            _scrollViewer = scrollViewer;
        }

        public void Scroll(double delta)
        {
            if (!_isHooked)
            {
                _position = _targetOffset = _scrollViewer.VerticalOffset;
                _velocity = 0;
                _lastFrameTime = TimeSpan.Zero;
            }
            else if (Math.Sign(-delta) != Math.Sign(_targetOffset - _position))
            {
                // Turning the wheel back responds at once instead of finishing the old direction first.
                _targetOffset = _position;
                _velocity = 0;
            }

            _targetOffset = Math.Clamp(_targetOffset - delta, 0, _scrollViewer.ScrollableHeight);

            Start();
        }

        public void Stop()
        {
            if (_isHooked)
            {
                CompositionTarget.Rendering -= OnRendering;
                _isHooked = false;
            }
        }

        private void Start()
        {
            if (!_isHooked)
            {
                CompositionTarget.Rendering += OnRendering;
                _isHooked = true;
            }
        }

        private void OnRendering(object? sender, EventArgs e)
        {
            // Time steps follow the time each frame is rendered for, and a frame raised twice is skipped.
            var frameTime = ((RenderingEventArgs)e).RenderingTime;
            if (frameTime == _lastFrameTime)
                return;

            var previousFrameTime = _lastFrameTime;
            _lastFrameTime = frameTime;
            if (previousFrameTime == TimeSpan.Zero)
                return;

            var dt = Math.Min((frameTime - previousFrameTime).TotalSeconds, MaxFrameSeconds);

            // Critically damped spring: speed changes gradually, so separate wheel notches blend into one motion.
            // The position is tracked here because VerticalOffset only updates after the next layout pass.
            var distance = _position - _targetOffset;
            var decay = Math.Exp(-Stiffness * dt);
            var impulse = (_velocity + Stiffness * distance) * dt;
            _velocity = (_velocity - Stiffness * impulse) * decay;
            _position = _targetOffset + (distance + impulse) * decay;

            if (Math.Abs(_position - _targetOffset) < 0.5 && Math.Abs(_velocity) < 10)
            {
                _scrollViewer.ScrollToVerticalOffset(_targetOffset);
                Stop();
                return;
            }

            _scrollViewer.ScrollToVerticalOffset(_position);
        }
    }
}

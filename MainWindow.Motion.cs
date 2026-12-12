using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DcInk;

public partial class MainWindow
{
    private static readonly DependencyProperty AnimatedOffsetProperty = DependencyProperty.Register(
        "AnimatedOffset", typeof(double), typeof(MainWindow), new PropertyMetadata(0.0, AnimatedOffsetChanged));

    private bool _scrolling;
    private bool _navigating;
    private double _scrollTarget;

    private static void AnimatedOffsetChanged(DependencyObject owner, DependencyPropertyChangedEventArgs e)
    {
        var window = (MainWindow)owner;
        if (window._scrolling) window.CanvasScrollViewer.ScrollToVerticalOffset((double)e.NewValue);
    }

    private static DoubleAnimation Ease(double from, double to, int milliseconds) =>
        new(from, to, TimeSpan.FromMilliseconds(milliseconds))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        };

    private void StopScrolling()
    {
        _navigating = false;
        if (!_scrolling) return;
        _scrolling = false;
        BeginAnimation(AnimatedOffsetProperty, null);
    }

    private void ScrollSmoothly(double target, bool navigate)
    {
        var start = CanvasScrollViewer.VerticalOffset;
        StopScrolling();
        _scrollTarget = target;
        if (!SystemParameters.ClientAreaAnimation || Math.Abs(start - target) < 1)
        {
            CanvasScrollViewer.ScrollToVerticalOffset(target);
            return;
        }

        _navigating = navigate;
        _scrolling = true;
        var animation = Ease(start, target, navigate ? 245 : 145);
        // Hold the final value until StopScrolling detaches the animation. A reset to
        // its base value while the viewer is still listening would jump to page one.
        animation.FillBehavior = FillBehavior.HoldEnd;
        animation.Completed += (_, _) =>
        {
            StopScrolling();
            CanvasScrollViewer.ScrollToVerticalOffset(target);
        };
        BeginAnimation(AnimatedOffsetProperty, animation);
    }

    private void AnimateSheetArrival()
    {
        if (!SystemParameters.ClientAreaAnimation || !IsLoaded) return;
        _activeSurface.BeginAnimation(OpacityProperty, Ease(0.5, 1, 160));
    }

    private void AnimatePanel(Border panel, bool show)
    {
        // Clip the fixed-width contents instead of reflowing labels each frame.
        var full = panel == PageSidebarBorder ? 176.0 : 232.0;
        var current = panel.Visibility == Visibility.Visible ? panel.ActualWidth : 0;
        var target = show ? full : 0;
        panel.BeginAnimation(WidthProperty, null);
        panel.BeginAnimation(OpacityProperty, null);
        panel.Width = target;
        panel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (!IsLoaded || !SystemParameters.ClientAreaAnimation || Math.Abs(current - target) < 1) return;
        if (panel.Child is FrameworkElement content)
        {
            content.Width = full - panel.BorderThickness.Left - panel.BorderThickness.Right;
            content.HorizontalAlignment = panel == PageSidebarBorder ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        }
        panel.Visibility = Visibility.Visible;
        var width = Ease(current, target, 190);
        width.Completed += (_, _) =>
        {
            if (panel.Width == 0) panel.Visibility = Visibility.Collapsed;
        };
        panel.BeginAnimation(WidthProperty, width);
        panel.BeginAnimation(OpacityProperty, Ease(current / full, show ? 1 : 0, 180));
    }

    private void ModeStrip_SizeChanged(object sender, SizeChangedEventArgs e) => MoveModeIndicator(false);

    private void MoveModeIndicator(bool animate)
    {
        var width = ModeStrip.ActualWidth / 2;
        ModeIndicator.Width = width;
        var x = _continuous ? width : 0;
        var previous = ModeSlide.X;
        ModeSlide.BeginAnimation(TranslateTransform.XProperty, null);
        ModeSlide.X = x;
        if (animate && SystemParameters.ClientAreaAnimation)
            ModeSlide.BeginAnimation(TranslateTransform.XProperty, Ease(previous, x, 165));
    }

    private void UpdateModeControls(bool animate)
    {
        CanvasScrollViewer.VerticalScrollBarVisibility = _continuous ? ScrollBarVisibility.Visible : ScrollBarVisibility.Auto;
        AutoAppend.Visibility = _continuous ? Visibility.Visible : Visibility.Collapsed;
        UpdateAppendHint();
        MoveModeIndicator(animate);
    }

    private void Mode_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        var continuous = sender == ContinuousMode;
        if (continuous == _continuous) return;
        StopScrolling();
        _continuous = continuous;
        UpdateModeControls(animate: true);
        if (_isFitToPage) ApplyFitToPage();
        else ResizeDeck(null);
        RevealCurrentPage(animate: false);
        AnimateSheetArrival();
    }

    private void TogglePageMode() => (_continuous ? SingleMode : ContinuousMode).IsChecked = true;

    private void ContinuousMenu_Click(object sender, RoutedEventArgs e) => TogglePageMode();

    private void AutoAppendMenu_Click(object sender, RoutedEventArgs e)
    {
        AutoAppend.IsChecked = AutoAppendMenu.IsChecked;
        UpdateAppendHint();
    }

    private void AutoAppend_Click(object sender, RoutedEventArgs e) => UpdateAppendHint();
}

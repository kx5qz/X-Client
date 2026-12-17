// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System;
using System.ComponentModel;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Wpf.Ui.Common;

namespace Wpf.Ui.Controls;

/// <summary>
/// Custom <see cref="System.Windows.Controls.ScrollViewer"/> with events depending on actions taken by the user.
/// </summary>
[ToolboxItem(true)]
[ToolboxBitmap(typeof(DynamicScrollViewer), "DynamicScrollViewer.bmp")]
[DefaultEvent("ScrollChangedEvent")]
public class DynamicScrollViewer : System.Windows.Controls.ScrollViewer
{
    private readonly EventIdentifier _verticalIdentifier = new();

    private readonly EventIdentifier _horizontalIdentifier = new();

    // Due to the large number of triggered events, we limit the complex logic of DependencyProperty
    private bool _scrollingVertically = false;

    private bool _scrollingHorizontally = false;

    private int _timeout = 1200;

    private double _minimalChange = 40d;

    private const double WheelLineHeight = 100d / 3d;

    private const double WheelSmoothness = 50d;

    private bool _scrollingByWheel = false;

    private double _wheelPosition;

    private double _wheelTarget;

    private TimeSpan _lastWheelFrame;

    /// <summary>
    /// Property for <see cref="IsScrollingVertically"/>.
    /// </summary>
    public static readonly DependencyProperty IsScrollingVerticallyProperty = DependencyProperty.Register(
        nameof(IsScrollingVertically),
        typeof(bool), typeof(DynamicScrollViewer),
        new PropertyMetadata(false, IsScrollingVerticallyProperty_OnChanged));

    /// <summary>
    /// Property for <see cref="IsScrollingHorizontally"/>.
    /// </summary>
    public static readonly DependencyProperty IsScrollingHorizontallyProperty = DependencyProperty.Register(
        nameof(IsScrollingHorizontally),
        typeof(bool), typeof(DynamicScrollViewer), new PropertyMetadata(false, IsScrollingHorizontally_OnChanged));

    /// <summary>
    /// Property for <see cref="MinimalChange"/>.
    /// </summary>
    public static readonly DependencyProperty MinimalChangeProperty = DependencyProperty.Register(
        nameof(MinimalChange),
        typeof(double), typeof(DynamicScrollViewer), new PropertyMetadata(40d, MinimalChangeProperty_OnChanged));

    /// <summary>
    /// Property for <see cref="Timeout"/>.
    /// </summary>
    public static readonly DependencyProperty TimeoutProperty = DependencyProperty.Register(nameof(Timeout),
        typeof(int), typeof(DynamicScrollViewer), new PropertyMetadata(1200, TimeoutProperty_OnChanged));

    /// <summary>
    /// Gets or sets information whether the user was scrolling vertically for the last few seconds.
    /// </summary>
    public bool IsScrollingVertically
    {
        get => (bool)GetValue(IsScrollingVerticallyProperty);
        set => SetValue(IsScrollingVerticallyProperty, value);
    }

    /// <summary>
    /// Gets or sets information whether the user was scrolling horizontally for the last few seconds.
    /// </summary>
    public bool IsScrollingHorizontally
    {
        get => (bool)GetValue(IsScrollingHorizontallyProperty);
        set => SetValue(IsScrollingHorizontallyProperty, value);
    }

    /// <summary>
    /// Gets or sets the value required for the scroll to show automatically.
    /// </summary>
    public double MinimalChange
    {
        get => (double)GetValue(MinimalChangeProperty);
        set => SetValue(MinimalChangeProperty, value);
    }

    /// <summary>
    /// Gets or sets time after which the scroll is to be hidden.
    /// </summary>
    public int Timeout
    {
        get => (int)GetValue(TimeoutProperty);
        set => SetValue(TimeoutProperty, value);
    }

    /// <inheritdoc />
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if (e.Handled || CanContentScroll || ScrollableHeight <= 0)
        {
            base.OnMouseWheel(e);
            return;
        }

        e.Handled = true;

        var lines = SystemParameters.WheelScrollLines;
        var step = lines < 0 ? ViewportHeight : Math.Min(lines * WheelLineHeight, ViewportHeight);
        var change = -e.Delta / (double)Mouse.MouseWheelDeltaForOneLine * step;

        if (!_scrollingByWheel)
            _wheelPosition = _wheelTarget = VerticalOffset;
        else if (change * (_wheelTarget - _wheelPosition) < 0)
            _wheelTarget = _wheelPosition;

        _wheelTarget = Math.Max(0, Math.Min(_wheelTarget + change, ScrollableHeight));

        UpdateVerticalScrollingState();

        if (!SystemParameters.ClientAreaAnimation || RenderCapability.Tier >> 16 == 0)
        {
            ScrollToVerticalOffset(_wheelTarget);
            return;
        }

        if (_scrollingByWheel)
            return;

        _scrollingByWheel = true;
        _lastWheelFrame = TimeSpan.Zero;
        CompositionTarget.Rendering += OnWheelFrame;
    }

    private void OnWheelFrame(object sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;

        if (now == _lastWheelFrame)
            return;

        var elapsed = _lastWheelFrame == TimeSpan.Zero ? 1000d / 60d : (now - _lastWheelFrame).TotalMilliseconds;
        _lastWheelFrame = now;

        _wheelTarget = Math.Min(_wheelTarget, ScrollableHeight);

        var left = (_wheelTarget - _wheelPosition) * Math.Exp(-elapsed / WheelSmoothness);

        if (Math.Abs(left) < 0.5 || !IsVisible)
            StopWheelScrolling();

        _wheelPosition = _scrollingByWheel ? _wheelTarget - left : _wheelTarget;
        ScrollToVerticalOffset(_wheelPosition);
    }

    private void StopWheelScrolling()
    {
        _scrollingByWheel = false;
        CompositionTarget.Rendering -= OnWheelFrame;
    }

    //protected override void OnKeyDown(KeyEventArgs e)
    //{
    //    base.OnKeyDown(e);
    //}

    /// <summary>
    /// OnScrollChanged is an override called whenever scrolling state changes on this <see cref="DynamicScrollViewer"/>.
    /// </summary>
    /// <remarks>
    /// OnScrollChanged fires the ScrollChangedEvent. Overriders of this method should call
    /// base.OnScrollChanged(args) if they want the event to be fired.
    /// </remarks>
    /// <param name="e">ScrollChangedEventArgs containing information about the change in scrolling state.</param>
    protected override void OnScrollChanged(ScrollChangedEventArgs e)
    {
        base.OnScrollChanged(e);

        //#if DEBUG
        //            System.Diagnostics.Debug.WriteLine($"DEBUG | {typeof(DynamicScrollBar)}.{nameof(e.VerticalChange)} - {e.VerticalChange}", "WPFUI");
        //            System.Diagnostics.Debug.WriteLine($"DEBUG | {typeof(DynamicScrollBar)}.{nameof(e.HorizontalChange)} - {e.HorizontalChange}", "WPFUI");
        //#endif

        if (_scrollingByWheel && e.VerticalChange != 0 && Math.Abs(VerticalOffset - _wheelPosition) > 1)
            StopWheelScrolling();

        if (e.HorizontalChange > _minimalChange || e.HorizontalChange < -_minimalChange)
            UpdateHorizontalScrollingState();

        if (e.VerticalChange > _minimalChange || e.VerticalChange < -_minimalChange)
            UpdateVerticalScrollingState();
    }

    private async void UpdateVerticalScrollingState()
    {
        // TODO: Optimize
        // My main assumption here is that each scroll causes a new "event / thread" to be assigned.
        // If more than Timeout has passed since the last event, there is no interaction.
        // We pass this value to the ScrollBar and link it to IsMouseOver.
        // This way we have a dynamic scrollbar that responds to scroll / mouse over.

        var currentEvent = _verticalIdentifier.GetNext();

        if (!_scrollingVertically)
            IsScrollingVertically = true;

        if (_timeout > -1)
            await Task.Delay(_timeout < 10000 ? _timeout : 1000);

        if (_verticalIdentifier.IsEqual(currentEvent) && _scrollingVertically)
            IsScrollingVertically = false;
    }

    private async void UpdateHorizontalScrollingState()
    {
        // TODO: Optimize
        // My main assumption here is that each scroll causes a new "event / thread" to be assigned.
        // If more than Timeout has passed since the last event, there is no interaction.
        // We pass this value to the ScrollBar and link it to IsMouseOver.
        // This way we have a dynamic scrollbar that responds to scroll / mouse over.

        var currentEvent = _horizontalIdentifier.GetNext();

        if (!_scrollingHorizontally)
            IsScrollingHorizontally = true;

        await Task.Delay(Timeout < 10000 ? Timeout : 1000);

        if (_horizontalIdentifier.IsEqual(currentEvent) && _scrollingHorizontally)
            IsScrollingHorizontally = false;
    }

    private static void IsScrollingVerticallyProperty_OnChanged(DependencyObject d,
        DependencyPropertyChangedEventArgs e)
    {
        if (d is not DynamicScrollViewer scroll)
            return;

        scroll._scrollingVertically = scroll.IsScrollingVertically;
    }

    private static void IsScrollingHorizontally_OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not DynamicScrollViewer scroll)
            return;

        scroll._scrollingHorizontally = scroll.IsScrollingHorizontally;
    }

    private static void MinimalChangeProperty_OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not DynamicScrollViewer scroll)
            return;

        scroll._minimalChange = scroll.MinimalChange;
    }

    private static void TimeoutProperty_OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not DynamicScrollViewer scroll)
            return;

        scroll._timeout = scroll.Timeout;
    }
}

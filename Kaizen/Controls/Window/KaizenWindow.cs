using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Lucide.Avalonia;

namespace Kaizen.Controls.Window;

[TemplatePart("PART_TitleBar", typeof(Control))]
[TemplatePart("PART_MinimizeButton", typeof(Avalonia.Controls.Button))]
[TemplatePart("PART_MaximizeButton", typeof(Avalonia.Controls.Button))]
[TemplatePart("PART_CloseButton", typeof(Avalonia.Controls.Button))]
[TemplatePart("PART_ResizeLeft", typeof(Border))]
[TemplatePart("PART_ResizeRight", typeof(Border))]
[TemplatePart("PART_ResizeTop", typeof(Border))]
[TemplatePart("PART_ResizeBottom", typeof(Border))]
[TemplatePart("PART_ResizeTopLeft", typeof(Border))]
[TemplatePart("PART_ResizeTopRight", typeof(Border))]
[TemplatePart("PART_ResizeBottomLeft", typeof(Border))]
[TemplatePart("PART_ResizeBottomRight", typeof(Border))]
public class KaizenWindow : Avalonia.Controls.Window
{
    protected override Type StyleKeyOverride
        => typeof(KaizenWindow);

    public static readonly StyledProperty<bool> IsFullScreenProperty = AvaloniaProperty.Register<KaizenWindow, bool>(
      nameof(IsFullScreen));

    public bool IsFullScreen
    {
        get => GetValue(IsFullScreenProperty);
        set => SetValue(IsFullScreenProperty, value);
    }

    public static readonly StyledProperty<LucideIconKind> MaximizeIconProperty =
    AvaloniaProperty.Register<KaizenWindow, LucideIconKind>(
        nameof(MaximizeIcon), LucideIconKind.Maximize);

    public LucideIconKind MaximizeIcon
    {
        get => GetValue(MaximizeIconProperty);
        set => SetValue(MaximizeIconProperty, value);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        if (e.NameScope.Find("PART_TitleBar") is Control titleBar)
        {
            titleBar.PointerPressed += OnTitleBarPointerPressed;
            titleBar.DoubleTapped += OnTitleBarDoubleTapped;
        }

        if (e.NameScope.Find("PART_MinimizeButton") is Avalonia.Controls.Button minimize)
        {
            minimize.Click += (_, _) =>
                WindowState = WindowState.Minimized;
        }

        if (e.NameScope.Find("PART_MaximizeButton") is Avalonia.Controls.Button maximize)
        {
            maximize.Click += (_, _) =>
                UpdateWindowState();
        }

        if (e.NameScope.Find("PART_CloseButton") is Avalonia.Controls.Button close)
        {
            close.Click += (_, _) => Close();
        }

        AddResizeGrip(e, "PART_ResizeLeft", WindowEdge.West);
        AddResizeGrip(e, "PART_ResizeRight", WindowEdge.East);
        AddResizeGrip(e, "PART_ResizeTop", WindowEdge.North);
        AddResizeGrip(e, "PART_ResizeBottom", WindowEdge.South);

        AddResizeGrip(e, "PART_ResizeTopLeft", WindowEdge.NorthWest);
        AddResizeGrip(e, "PART_ResizeTopRight", WindowEdge.NorthEast);
        AddResizeGrip(e, "PART_ResizeBottomLeft", WindowEdge.SouthWest);
        AddResizeGrip(e, "PART_ResizeBottomRight", WindowEdge.SouthEast);
    }

    private void AddResizeGrip(
        TemplateAppliedEventArgs e,
        string name,
        WindowEdge edge)
    {
        if (e.NameScope.Find(name) is not Control grip)
            return;

        grip.PointerPressed += (_, args) =>
        {
            if (!CanResize)
                return;

            if (WindowState == WindowState.Maximized ||
                WindowState == WindowState.FullScreen)
                return;

            var point = args.GetCurrentPoint(grip);

            if (!point.Properties.IsLeftButtonPressed)
                return;

            BeginResizeDrag(edge, args);

            args.Handled = true;
        };
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == WindowStateProperty)
            MaximizeIcon = WindowState == WindowState.Maximized ? LucideIconKind.Minimize : LucideIconKind.Maximize;

    }

    private void OnTitleBarPointerPressed(
        object? sender,
        PointerPressedEventArgs e)
    {
        var point = e.GetCurrentPoint(this);

        if (!point.Properties.IsLeftButtonPressed)
            return;

        if (WindowState == WindowState.FullScreen)
            return;

        BeginMoveDrag(e);

        e.Handled = true;
    }

    private void OnTitleBarDoubleTapped(
        object? sender,
        TappedEventArgs e)
    {
        if (!CanResize || !CanMaximize)
            return;

        if (WindowState == WindowState.FullScreen)
            return;

        UpdateWindowState();
    }

    private void UpdateWindowState()
    {

        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }
}

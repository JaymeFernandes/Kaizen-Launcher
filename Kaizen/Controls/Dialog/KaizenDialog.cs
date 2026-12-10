using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Kaizen.Controls.Dialog;

public class KaizenDialog : ContentControl
{
    public static readonly StyledProperty<object?> TitleProperty =
        AvaloniaProperty.Register<KaizenDialog, object?>(
            nameof(Title));
    
    public static readonly StyledProperty<object> FooterProperty =
        AvaloniaProperty.Register<KaizenDialog, object>(
            nameof(Footer));
    
    public static readonly StyledProperty<bool> IsOpenProperty =
        AvaloniaProperty.Register<KaizenDialog, bool>(
            nameof(IsOpen));
    
    public static readonly StyledProperty<double> CardWidthProperty =
        AvaloniaProperty.Register<KaizenDialog, double>(
            nameof(CardWidth));
    
    public static readonly StyledProperty<double> CardHeightProperty =
        AvaloniaProperty.Register<KaizenDialog, double>(
            nameof(CardHeight));
    
    protected override Type StyleKeyOverride => typeof(KaizenDialog);
    
    public object? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }
    
    public object Footer
    {
        get => GetValue(FooterProperty);
        set => SetValue(FooterProperty, value);
    }
    
    public bool IsOpen
    {
        get => GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }
    
    public double CardWidth
    {
        get => GetValue(CardWidthProperty);
        set => SetValue(CardWidthProperty, value);
    }
    
    public double CardHeight
    {
        get => GetValue(CardHeightProperty);
        set => SetValue(CardHeightProperty, value);
    }

    

    private Border _scrim;
    
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        _scrim = e.NameScope.Find<Border>("PART_Scrim");
        var close = e.NameScope.Find<Button>("PART_CloseButton");

        if (_scrim is not null)
            _scrim.AddHandler(PointerPressedEvent, OnScrimPressed, RoutingStrategies.Tunnel);

        if (close is not null)
            close.AddHandler(Button.ClickEvent, (_, _) => SetCurrentValue(IsOpenProperty, false));
        
        ApplyOpenState();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == IsOpenProperty)
            ApplyOpenState();
    }
    
    private void ApplyOpenState()
    {
        if (_scrim is null)
            return;

        var open = IsOpen;
        _scrim.Opacity = open ? 1 : 0;
        _scrim.IsHitTestVisible = open;

        if (open)
            Dispatcher.UIThread.Post(() => _scrim?.Focus(), DispatcherPriority.Input);
    }

    private void OnScrimPressed(object? sender, PointerPressedEventArgs e)
    {
        if (ReferenceEquals(e.Source, sender))
            SetCurrentValue(IsOpenProperty, false);
    }
}

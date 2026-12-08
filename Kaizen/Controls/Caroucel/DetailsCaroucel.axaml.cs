using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Kaizen.ViewModels.App.Components.Caroucel;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;

namespace Kaizen.Controls.Caroucel;

public partial class DetailsCaroucel : UserControl, IActivatableView
{
    public DetailsCaroucelViewModel ViewModel { get; } = new();

    public static readonly StyledProperty<IEnumerable<string>> ItemsSourceProperty = AvaloniaProperty.Register<DetailsCaroucel, IEnumerable<string>>(
      nameof(ItemsSource));

    public IEnumerable<string> ItemsSource
    {
        get => GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    public DetailsCaroucel()
    {
        InitializeComponent();

        this.WhenActivated(disponsables =>
        {
            this.GetObservable(ItemsSourceProperty)
                .Subscribe(items =>
                {
                    ViewModel.Images.Clear();

                    if (items is null)
                        return;

                    foreach (var image in items)
                        ViewModel.Images.Add(new(image));

                    ViewModel.Index = 0;

                    ViewModel.Images.DisposeWith(disponsables);
                }).DisposeWith(disponsables);
        });
    }

    private void OnThumbnailScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (sender is not ScrollViewer scroll)
            return;

        ViewModel.CanScroll = scroll.ScrollBarMaximum.X > 0;
    }

}

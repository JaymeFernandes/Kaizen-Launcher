using System;
using Avalonia.Controls;
using Kaizen.ViewModels.Layouts;
using ReactiveUI.Avalonia;
using Splat;

namespace Kaizen.Views.Layouts;

public partial class HomeLayout : ReactiveUserControl<HomeLayoutViewModel>
{
    public HomeLayout()
    {
        if (Design.IsDesignMode)
        {
            Content = new TextBlock()
            {
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                Text = "Desing"
            };

        }

        ViewModel = AppLocator.Current.GetService<HomeLayoutViewModel>()!;

        InitializeComponent();
    }
}
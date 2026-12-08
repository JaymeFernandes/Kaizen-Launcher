using System;
using System.Collections.ObjectModel;
using System.Windows.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Kaizen.ViewModels.App;
using Kaizen.Views.Layouts;
using ReactiveUI;
using ReactiveUI.Avalonia;

namespace Kaizen.Views.App;

[ViewLayout(typeof(HomeLayout))]
public partial class FeedPage : ReactiveUserControl<FeedPageViewModel>
{
    public FeedPage()
    {
        InitializeComponent();
    }
}



using Kaizen.ViewModels.App;
using Kaizen.Views.Layouts;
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
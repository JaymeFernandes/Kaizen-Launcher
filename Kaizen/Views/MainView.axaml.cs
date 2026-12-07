using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Kaizen.ViewModels;
using Kaizen.ViewModels.App;
using ReactiveUI;
using ReactiveUI.Avalonia;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;

namespace Kaizen.Views;

public partial class MainView : ReactiveUserControl<MainViewModel>, IActivatableView
{
    public MainView()
    {
        this.WhenActivated(disponsables =>
        {
            ViewModel.Router.Navigate.Execute(new FeedPageViewModel(ViewModel))
                .Subscribe()
                .DisposeWith(disponsables);
        });

        InitializeComponent();
    }
}
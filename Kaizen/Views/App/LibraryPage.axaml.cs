using Kaizen.ViewModels.App;
using Kaizen.Views.Layouts;
using ReactiveUI;
using ReactiveUI.Avalonia;
using ReactiveUI.Primitives;

namespace Kaizen.Views.App;

[ViewLayout(typeof(HomeLayout))]
public partial class LibraryPage : ReactiveUserControl<LibraryPageViewModel>
{
    public LibraryPage()
    {
        this.WhenActivated(disponsables =>
        {
            ViewModel.InitializeCommand
                .Execute()
                .Subscribe()
                .DisposeWith(disponsables);
        });
        
        InitializeComponent();
    }
}
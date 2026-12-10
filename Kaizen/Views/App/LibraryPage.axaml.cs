using Avalonia.Controls;
using Avalonia.Controls.Primitives;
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
        if (Design.IsDesignMode)
        {
            InitializeComponent();
            return;
        }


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
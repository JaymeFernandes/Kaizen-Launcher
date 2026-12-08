using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Kaizen.ViewModels.App.Browser;
using ReactiveUI;
using ReactiveUI.Avalonia;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;

namespace Kaizen.Views.App.Browser;

public partial class BrowserPage : ReactiveUserControl<BrowserPageViewModel>, IActivatableView
{
    public BrowserPage()
    {
        InitializeComponent();

        this.WhenActivated(disponsables =>
        {
            var action = new ActionDisposable(() =>
            {
                ViewModel.Content.Stop();
                ViewModel.Content = null;
            });

            action.DisposeWith(disponsables);
        });
    }
}

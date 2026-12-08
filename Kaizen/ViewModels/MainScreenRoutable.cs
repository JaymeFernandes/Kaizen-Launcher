using System.Threading.Tasks;
using Kaizen.Core.Interfaces.ViewHost;
using ReactiveUI;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;

namespace Kaizen.ViewModels;

public partial class MainScreenRoutable : ViewModelBase, IMainScreenRoutableViewModel
{
    public IMainScreen HostScreen { get; private set; }

    public string? UrlPathSegment => null;

    IScreen IRoutableViewModel.HostScreen => HostScreen;

    public MainScreenRoutable(IMainScreen screen)
    {
        HostScreen = screen;
    }

    [ReactiveCommand]
    private async Task RoolBackAsync()
    {
        if (HostScreen.Router.NavigationStack.Count > 0)
            await HostScreen.Router.NavigateBack.Execute();
    }
}

using Kaizen.Core.Interfaces.ViewHost;
using ReactiveUI;

namespace Kaizen.ViewModels;

public class MainScreenRoutable : ViewModelBase, IMainScreenRoutableViewModel
{
    public IMainScreen HostScreen { get; private set; }

    public string? UrlPathSegment => null;

    IScreen IRoutableViewModel.HostScreen => HostScreen;

    public MainScreenRoutable(IMainScreen screen)
    {
        HostScreen = screen;
    }
}

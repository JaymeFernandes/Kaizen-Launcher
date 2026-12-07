using Kaizen.Core.Interfaces.ViewHost;
using ReactiveUI;

namespace Kaizen.ViewModels.App;

public partial class FeedPageViewModel : MainScreenRoutable, IActivatableViewModel
{
    public FeedPageViewModel(IMainScreen screen) : base(screen)
    {
        
    }

    public ViewModelActivator Activator { get; } = new();
}

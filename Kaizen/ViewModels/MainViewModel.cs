using Kaizen.Core.Interfaces.ViewHost;
using ReactiveUI;

namespace Kaizen.ViewModels;

public class MainViewModel : ViewModelBase, IMainScreen, IActivatableViewModel
{
    private object? _modal;

    public object? Modal
    {
        get => _modal;
        set => this.RaiseAndSetIfChanged(ref _modal, value);
    }

    public RoutingState Router { get; } = new RoutingState();

    public ViewModelActivator Activator => new();
}


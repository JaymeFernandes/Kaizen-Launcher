using System.Threading.Tasks;
using Kaizen.Core.Interfaces.ViewHost;
using Kaizen.ViewModels.App;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;

namespace Kaizen.ViewModels.Layouts;

public partial class HomeLayoutViewModel : MainScreenRoutable
{
    private ObservableAsPropertyHelper<bool>? _enabledRollbackHelper;
    public bool EnabledRollBack => _enabledRollbackHelper?.Value ?? false;


    private bool _disabled = false;

    private bool _isFeedPageOpen = true;
    public bool IsFeedPageOpen
    {
        get => _isFeedPageOpen;
        set => this.RaiseAndSetIfChanged(ref _isFeedPageOpen, value);
    }

    private bool _isLibraryPageOpen;
    public bool IsLibraryPageOpen
    {
        get => _isLibraryPageOpen;
        set => this.RaiseAndSetIfChanged(ref _isLibraryPageOpen, value);
    }

    public HomeLayoutViewModel(IMainScreen screen) : base(screen)
    {
        _enabledRollbackHelper = this.WhenAnyValue(x => x.HostScreen.Router.NavigationStack)
            .SelectMany(stack => stack.ObserveCollectionChanges()
                .Select(_ => stack.Count > 1))
            .StartWith(HostScreen.Router.NavigationStack.Count > 1)
            .DistinctUntilChanged()
            .ToProperty(this, x => x.EnabledRollBack);
    }

    [ReactiveCommand]
    private async Task RoolBackAsync()
        => await HostScreen.Router.NavigateBack.Execute();

    [ReactiveCommand]
    private async Task OpenFeedPageAsync()
    {
        if (_disabled || IsFeedPageOpen)
            return;

        _disabled = true;

        UndelectAllItems();
        IsFeedPageOpen = true;

        HostScreen.Router.NavigationStack[0] = new FeedPageViewModel(HostScreen);

        while (HostScreen.Router.NavigationStack.Count > 1)
        {
            HostScreen.Router.NavigationStack.RemoveAt(1);
        }

        _disabled = false;
    }

    [ReactiveCommand]
    private async Task OpenLibraryPageAsync()
    {
        if (_disabled || IsLibraryPageOpen)
            return;

        _disabled = true;

        UndelectAllItems();
        IsLibraryPageOpen = true;

        HostScreen.Router.NavigationStack[0] = new LibraryPageViewModel(HostScreen);

        while (HostScreen.Router.NavigationStack.Count > 1)
        {
            HostScreen.Router.NavigationStack.RemoveAt(1);
        }

        _disabled = false;
    }

    private void UndelectAllItems()
    {
        IsLibraryPageOpen = false;
        IsFeedPageOpen = false;
    }

}
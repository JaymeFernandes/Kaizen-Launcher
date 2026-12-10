using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Kaizen.Core.Interfaces.Apps;
using Kaizen.Core.Interfaces.ViewHost;
using Kaizen.Core.Models.Apps;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;
using ShadowUI;
using Splat;

namespace Kaizen.ViewModels.App;

public partial class LibraryPageViewModel : MainScreenRoutable, IActivatableViewModel
{
    [Reactive] private PageLayoutBase _currentLayout;

    [Reactive] private bool _isOpenModalAddGame;

    private ObservableAsPropertyHelper<HorizontalAlignment>? _libraryhorizontalAligmentHelper;
    public HorizontalAlignment LibraryHorizontalAlignment => _libraryhorizontalAligmentHelper?.Value ?? HorizontalAlignment.Stretch;

    private readonly IGameManager _manager;

    public ReadOnlyObservableCollection<LocalGameObject> LocalApplications { get; set; }

    public LibraryPageViewModel(IMainScreen screen) : base(screen)
    {
        _manager = AppLocator.Current.GetService<IGameManager>()!;

        LocalApplications = new(_manager.Games);

        _libraryhorizontalAligmentHelper = LocalApplications
                 .ObserveCollectionChanges()
                 .Select(x => LocalApplications.Count > 5 ? HorizontalAlignment.Center : HorizontalAlignment.Stretch)
                 .ToProperty(this, x => x.LibraryHorizontalAlignment);

        SetupRx();
    }

    public ViewModelActivator Activator { get; } = new();

    public PageLayoutBase[] Layouts { get; private set; }

    protected override void SetupRx()
    {
        Layouts =
        [
            new PageGridLayout(LocalApplications),
            new PageDetailsLayout(LocalApplications),
            new PageGameLayout(LocalApplications)
        ];

        CurrentLayout = Layouts[0];
    }

    [ReactiveCommand]
    private async Task InitializeAsync()
    {
        await _manager.RefreshAsync();
    }

    [ReactiveCommand]
    private void AddGame()
        => IsOpenModalAddGame = true;

}

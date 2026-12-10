using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia.Media;
using Avalonia.Svg.Skia;
using ReactiveUI.Primitives.Signals;
using Kaizen.Core.Interfaces.ViewHost;
using Kaizen.ViewModels.App.Browser;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives;
using System.Linq;
using Kaizen.Collactions;

namespace Kaizen.ViewModels.App;

public partial class FeedPageViewModel : MainScreenRoutable, IActivatableViewModel
{
    public ObservableCollection<StoreCollection> Collections { get; } = new();

    public FeedPageViewModel(IMainScreen screen) : base(screen)
    {
        this.WhenActivated(disponsables =>
        {
            Collections.Add(GetDefaultStores());
            Collections.Add(GetDefaultStoreMods());

            var action = new ActionDisposable(() =>
            {
                var items = Collections.ToArray();

                Collections.Clear();
                
                foreach (var item in items)
                    item.Dispose();
            });

            action.DisposeWith(disponsables);
        });
    }

    private StoreCollection GetDefaultStores()
    {
        var collection = new StoreCollection()
        {
            Title = "Lojas",
            Items =
            [
                new StoreItem
                {
                    Name = "Epic Games",
                    Image = new SvgImage
                    {
                        Source = SvgSource.Load(
                            "avares://Kaizen/Assets/Stores/epic.svg",
                            baseUri: null)
                    },
                    Command = OpenEpicGamesCommand
                },
                new StoreItem
                {
                    Name = "Gog",
                    Image = new SvgImage
                    {
                        Source = SvgSource.Load(
                            "avares://Kaizen/Assets/Stores/gog.svg",
                            baseUri: null)
                    },
                    Backgroud = Brush.Parse("#c99aff")
                },
                new StoreItem
                {
                    Name = "Itchio",
                    Image = new SvgImage
                    {
                        Source = SvgSource.Load(
                            "avares://Kaizen/Assets/Stores/itchio.svg",
                            baseUri: null)
                    },
                    Backgroud = Brush.Parse("#df5a70")
                },
                new StoreItem
                {
                    Name = "Luna",
                    Image = new SvgImage
                    {
                        Source = SvgSource.Load(
                            "avares://Kaizen/Assets/Stores/luna.svg",
                            baseUri: null)
                    },
                    Backgroud = Brush.Parse("#e9e6ea")
                }
            ]
        };


        return collection;
    }

    private StoreCollection GetDefaultStoreMods()
    {
        var collection = new StoreCollection()
        {
            Title = "Mods",
            Items =
            [
                new StoreItem
                {
                    Name = "Nexus Mods",
                    Image = new SvgImage
                    {
                        Source = SvgSource.Load(
                            "avares://Kaizen/Assets/Stores/nexus.svg",
                            baseUri: null)
                    },
                    Backgroud = Brush.Parse("#fb923c")
                }
            ]
        };

        return collection;
    }

    [ReactiveCommand]
    private async Task OpenEpicGames()
        => await HostScreen.Router.Navigate.Execute(new BrowserPageViewModel(HostScreen));

    public ViewModelActivator Activator { get; } = new();
}

public class StoreCollection : IDisposable
{
    public string Title { get; set; }

    public DisponseObservableCollection<StoreItem> Items { get; set; } = new();

    public void Dispose()
    {
        Items.Dispose();
    }
}

public class StoreItem : IDisposable
{
    public ICommand? Command { get; set; }

    public string Name { get; set; }

    public IBrush Backgroud { get; set; } = Brushes.Transparent;

    public IImage Image { get; set; }

    public void Dispose()
    {
        if (Image is IDisposable disposable)
            disposable?.Dispose();

        Image = null;
    }

}

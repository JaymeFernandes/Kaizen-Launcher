using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using Kaizen.Core.Interfaces.ViewHost;
using Kaizen.Core.Models.Apps;
using Kaizen.ViewModels.App.Details;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;
using Splat;

namespace Kaizen.ViewModels.App.Components.Buttons;

public partial class LibraryCardGridViewModel : ViewModelBase
{
    private readonly IMainScreen _screen;
    
    [Reactive]
    private LocalGameObject? _game = new();

    [Reactive]
    private Bitmap? _bitmap;

    private ObservableAsPropertyHelper<string>? _imageHelper;
    public string Image => _imageHelper?.Value ?? "";
    
    public LibraryCardGridViewModel()
    {
        _screen = AppLocator.GetService<IMainScreen>()!;
        
        _imageHelper = this.WhenAnyValue(x => x.Game)
            .Select(x =>
            {
                var value = x == null
                    ? string.Empty
                    : string.IsNullOrWhiteSpace(x.LibraryCapsule)
                        ? x.Hero ?? ""
                        : x.LibraryCapsule;

                return value;
            })
            .ToProperty(this, x => x.Image);
    }

    [ReactiveCommand]
    private async Task OpenDetailsAsync(LocalGameObject game)
    {
         await _screen.Router.Navigate.Execute(new DetailsPageViewModel(_screen, game));
    }
}

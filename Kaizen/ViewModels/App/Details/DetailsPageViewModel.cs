using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using Kaizen.Core.Interfaces.ViewHost;
using Kaizen.Core.Models.Apps;
using ProMarkdown.Services;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;
using ReverseMarkdown;

namespace Kaizen.ViewModels.App.Details;

public partial class DetailsPageViewModel : MainScreenRoutable, IActivatableViewModel
{
    [Reactive] private LocalGameObject _game;

    [Reactive] private string _details;

    [Reactive] private bool _loading;

    [Reactive] private Bitmap? _heroBitmap;
    [Reactive] private Bitmap? _logoBitmap;

    private ObservableAsPropertyHelper<double>? _scoreHelper;
    public double Score => _scoreHelper?.Value ?? 0;

    public ViewModelActivator Activator { get; } = new();

    public StarUI[] Stars { get; } =
    [
        new StarUI(),
        new StarUI(),
        new StarUI(),
        new StarUI(),
        new StarUI(),
        new StarUI()
    ];

    private static readonly IMarkdownPlugin[] Plugins =
    [

    ];

    public DetailsPageViewModel(IMainScreen screen, LocalGameObject game) : base(screen)
    {
        Game = game;

        _scoreHelper = this.WhenAnyValue(x => x.Game)
            .Select(x => Math.Min(x.Score, 6))
            .ToProperty(this, x => x.Score);

        this.WhenActivated(disponsables =>
        {
            this.WhenAnyValue(x => x.Score)
                .InvokeCommand(UpdateStarsCommand)
                .DisposeWith(disponsables);

            this.WhenAnyValue(x => x.Game)
                .Select(x => x.Description)
                .InvokeCommand(UpdateDescriptionCommand)
                .DisposeWith(disponsables);

            using var heroStream = File.OpenRead(Game.Hero);
            //using var logoStream = File.OpenRead(Game.Logo);

            HeroBitmap = Bitmap.DecodeToWidth(heroStream, 1920);
            //LogoBitmap = Bitmap.DecodeToWidth(logoStream, 500);
            
            HeroBitmap.DisposeWith(disponsables);
            //LogoBitmap.DisposeWith(disponsables);
        });
    }

    [ReactiveCommand]
    private async Task UpdateStars(double score)
    {
        var stars = Math.Round(score);

        for (int i = 0; i < 6; i++)
            Stars[i].IsEnabled = (i + 1) <= stars;
    }


    [ReactiveCommand]
    private async Task UpdateDescription(string description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            Details = string.Empty;
            return;
        }

        var config = new Config();

        config.Preprocess.Remove(
            "iframe, video, audio, source, " +
            "picture, canvas, svg, object, embed, " +
            "script, style, noscript, mark"
        );

        config.Html.ExcludeSelectors.Add("img");

        var converter = new Converter(config);

        Details = IsHtml(description)
            ? converter.Convert(description)
            : description;
    }

    private static bool IsHtml(string content)
    {
        return Regex.IsMatch(
            content,
            @"<\s*/?\s*[a-zA-Z][^>]*>"
        );
    }
}

public partial class StarUI : ReactiveObject
{
    [Reactive]
    private bool _isEnabled;
}

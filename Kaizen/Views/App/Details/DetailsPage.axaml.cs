using System;
using Avalonia.Controls;
using Kaizen.Core.Models.Apps;
using Kaizen.ViewModels.App.Details;
using Kaizen.Views.Layouts;
using ProMarkdown.Plugin.Alerts;
using ProMarkdown.Plugin.SyntaxHighlighting;
using ProMarkdown.Services;
using ReactiveUI.Avalonia;

namespace Kaizen.Views.App.Details;

[ViewLayout(typeof(HomeLayout))]
public partial class DetailsPage : ReactiveUserControl<DetailsPageViewModel>
{
    private static readonly IMarkdownPlugin[] Plugins =
    [
        new SyntaxHighlightingMarkdownPlugin(),
        new AlertsMarkdownPlugin()
    ];

    private static readonly IMarkdownRenderController SharedRenderController =
        MarkdownRenderingServices.CreateController(Plugins);

    private static readonly IMarkdownEditingService SharedEditingService =
        MarkdownRenderingServices.CreateEditingService(Plugins);

    public DetailsPage()
    {
        if (Design.IsDesignMode)
        {
            ViewModel = new(null, new LocalGameObject
            {
                Id = "3357650",
                Name = "PRAGMATA",
                Shop = "steam",
                Description = "A new science fiction action adventure from Capcom, set on the lunar surface.",
                Images =
                [
                    "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/3357650/library_600x900.jpg"
                ],
                Hero = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/3357650/library_hero.jpg",
                Logo = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/3357650/405574ce52d96aaad729fa0fe926db98078e8efb/logo_2x.png",
                LibraryCapsule = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/3357650/2c65f388cb3ac6631c8a38ff1a59903263fc70e9/library_capsule.jpg",
                Publisher = ["CAPCOM"],
                Score = 4.7,
                Languages = [],
                Location = "/home/jayme/Games/PRAGMATA",
                CollectionId = 1,
                Favority = true,
                PlayTimeInMiliseconds = 720000000,
                LastTimePlayed = DateTime.Now.AddHours(-3),
                AddedToLibraryAt = DateTime.Now.AddDays(-15),
                ExecutablePath = "/home/jayme/Games/PRAGMATA/game.exe"
            });


        }

        InitializeComponent();

        MarkdownViewer.RenderController = SharedRenderController;
        MarkdownViewer.EditingService = SharedEditingService;
    }
}
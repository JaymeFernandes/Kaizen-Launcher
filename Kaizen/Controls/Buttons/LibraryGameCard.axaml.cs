using System;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Kaizen.Core.Models.Apps;
using Kaizen.ViewModels.App.Components.Buttons;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;

namespace Kaizen.Controls.Buttons;

public partial class LibraryGameCard : UserControl, IActivatableView
{
    public LibraryGameCardViewModel ViewModel { get; }

    public static readonly StyledProperty<LocalGameObject?> GameObjectProperty =
        AvaloniaProperty.Register<LibraryGameCard, LocalGameObject?>(
            nameof(GameObject));

    public LocalGameObject? GameObject
    {
        get => GetValue(GameObjectProperty);
        set => SetValue(GameObjectProperty, value);
    }

    public LibraryGameCard()
    {
        ViewModel = new LibraryGameCardViewModel();

        InitializeComponent();

        this.WhenActivated(disponsables =>
            {
                this.GetObservable(GameObjectProperty)
                    .Subscribe(game =>
                    {
                        if (game is not null)
                        {
                            ViewModel.Game = game;

                            using var stream = File.OpenRead(ViewModel.Game.Hero);
                            ViewModel.Bitmap = Bitmap.DecodeToWidth(stream, 500);

                            ViewModel.Bitmap.DisposeWith(disponsables);
                        }

                    }).DisposeWith(disponsables);
            });

        if (Design.IsDesignMode)
        {
            ViewModel.Game = new LocalGameObject
            {
                Id = "3357650",
                Name = "PRAGMATA",
                Shop = "steam",
                Description = "A new science fiction action adventure from Capcom, set on the lunar surface.",
                Hero = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/3357650/library_hero.jpg",
                Logo = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/3357650/405574ce52d96aaad729fa0fe926db98078e8efb/logo_2x.png",
                LibraryCapsule = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/3357650/2c65f388cb3ac6631c8a38ff1a59903263fc70e9/library_capsule.jpg",
                Publisher = ["CAPCOM"],
                Languages = [],
                Location = "/home/jayme/Games/PRAGMATA",
                CollectionId = 1,
                Favority = true,
                PlayTimeInMiliseconds = 720000000,
                LastTimePlayed = DateTime.Now.AddHours(-3),
                AddedToLibraryAt = DateTime.Now.AddDays(-15),
                ExecutablePath = "/home/jayme/Games/PRAGMATA/game.exe"
            };
        }
    }
}

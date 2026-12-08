using System.Collections.ObjectModel;
using Kaizen.Core.Interfaces.Apps;
using Kaizen.Core.Models.Apps;
using MemoryPack;

namespace Kaizen.Application.Services;

public class LocalGameManager : IGameManager
{
    private static string GamePath = Path.Combine(KaizenDir.Local, "apps");
    private static string GameConfigPath = Path.Combine(GamePath, "config");

    private readonly HttpClient _client;

    public LocalGameManager(HttpClient client)
    {
        _client = client;
    }

    public ObservableCollection<LocalGameObject> Games { get; } = new();

    public ObservableCollection<GameCollection> Collections => throw new NotImplementedException();



    public async Task<bool> CreateGameAsync(LocalGameObject game)
    {
        Initialize();

        var prefixGamePath = Path.Combine(GamePath, $"{game.Id}.bin" ?? throw new NullReferenceException());

        if (File.Exists(prefixGamePath))
            return false;

        var imagesPath = Path.Combine(GameConfigPath, game.Id, "images");

        Directory.CreateDirectory(imagesPath);


        if (!string.IsNullOrWhiteSpace(game.Hero) && game.Hero.StartsWith("https://"))
        {
            var path = Path.Combine(imagesPath, "hero.png");

            await DownloadImageAsync(game.Hero, path);

            game.Hero = path;
        }


        if (!string.IsNullOrWhiteSpace(game.Logo) && game.Logo.StartsWith("https://"))
        {
            var path = Path.Combine(imagesPath, "logo.png");

            await DownloadImageAsync(game.Logo, path);

            game.Logo = path;
        }


        if (!string.IsNullOrWhiteSpace(game.LibraryCapsule) && game.LibraryCapsule.StartsWith("https://"))
        {
            var path = Path.Combine(imagesPath, "capsule.png");

            await DownloadImageAsync(game.LibraryCapsule, path);

            game.LibraryCapsule = path;
        }



        if (game.Images is { Count: > 0 } images)
        {
            var items = images.ToArray();

            await Parallel.ForEachAsync(
                images.Select((url, index) => (url, index)),
                new ParallelOptions
                {
                    MaxDegreeOfParallelism = 8
                },
                async (item, token) =>
                {
                    var destination = Path.Combine(
                        imagesPath,
                        $"{item.index}.jpg");

                    await DownloadImageAsync(
                        item.url,
                        destination,
                        token);

                    items[item.index] = destination;
                });

            game.Images = items;
        }

        var file = MemoryPackSerializer.Serialize(game);

        await File.WriteAllBytesAsync(prefixGamePath, file);

        Games.Add(game);

        return File.Exists(prefixGamePath);
    }

    public Task<bool> DeleteGameAsync(string id)
    {
        Initialize();

        var prefixGamePath = Path.Combine(GamePath, id);

        if (!File.Exists(prefixGamePath))
            throw new InvalidOperationException();

        File.Delete(prefixGamePath);

        return Task.FromResult(!File.Exists(prefixGamePath));
    }

    public async Task RefreshAsync()
    {
        Initialize();

        var files = Directory.GetFiles(GamePath, "*.bin");

        Games.Clear();

        foreach (var file in files)
        {
            if (!File.Exists(file))
                continue;

            var game = MemoryPackSerializer.Deserialize<LocalGameObject>(
                await File.ReadAllBytesAsync(file));

            if (game == null)
            {
                File.Delete(file);
                continue;
            }

            await UpdateGameAsync(game);

            Games.Add(game);
        }
    }

    public async Task<bool> UpdateGameAsync(LocalGameObject game)
    {
        Initialize();

        var prefixGamePath = Path.Combine(GamePath, $"{game.Id}.bin");
        var imagesPath = Path.Combine(GameConfigPath, game.Id, "images");

        Directory.CreateDirectory(imagesPath);

        var updated = false;

        if (game.Hero?.StartsWith("https://") == true)
        {
            game.Hero = Path.Combine(imagesPath, "hero.png");
            await DownloadImageAsync(
                game.Hero,
                game.Hero);
            updated = true;
        }

        if (game.Logo?.StartsWith("https://") == true)
        {
            var url = game.Logo;
            var path = Path.Combine(imagesPath, "logo.png");

            await DownloadImageAsync(url, path);

            game.Logo = path;
            updated = true;
        }

        if (game.LibraryCapsule?.StartsWith("https://") == true)
        {
            var url = game.LibraryCapsule;
            var path = Path.Combine(imagesPath, "capsule.png");

            await DownloadImageAsync(url, path);

            game.LibraryCapsule = path;
            updated = true;
        }

        if (game.Images is { Count: > 0 } images)
        {
            var items = images.ToArray();

            await Parallel.ForEachAsync(
                items.Select((url, index) => (url, index))
                    .Where(x => x.url.StartsWith("https://")),
                new ParallelOptions { MaxDegreeOfParallelism = 8 },
                async (item, token) =>
                {
                    var destination = Path.Combine(
                        imagesPath,
                        $"{item.index}.jpg");

                    await DownloadImageAsync(
                        item.url,
                        destination,
                        token);

                    items[item.index] = destination;
                });

            if (!items.SequenceEqual(images))
            {
                game.Images = items;
                updated = true;
            }
        }

        if (!updated)
            return false;

        var file = MemoryPackSerializer.Serialize(game);
        await File.WriteAllBytesAsync(prefixGamePath, file);

        return true;
    }

    private void Initialize()
    {
        if (!Directory.Exists(GameConfigPath))
            Directory.CreateDirectory(GameConfigPath);
    }

    private async Task DownloadImageAsync(
        string url,
        string destination,
        CancellationToken cancellationToken = default)
    {
        using var response = await _client.GetAsync(
            url,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        response.EnsureSuccessStatusCode();

        await using var source = await response.Content.ReadAsStreamAsync(
            cancellationToken);

        await using var destinationStream = new FileStream(
            destination,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            options: FileOptions.Asynchronous | FileOptions.SequentialScan);

        await source.CopyToAsync(
            destinationStream,
            81920,
            cancellationToken);
    }
}

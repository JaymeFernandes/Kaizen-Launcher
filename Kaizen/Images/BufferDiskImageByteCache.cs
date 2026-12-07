using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AsyncImageLoader.Core.Caching;

namespace Kaizen.Images;

public class BufferDiskImageByteCache : IImageByteCache
{
    private readonly object _gate = new();

    private readonly string _directory;
    private readonly Dictionary<string, Entry> _entries = new();

    private long _currentSizeBuffer;
    private readonly long _maxSize;

    /// <summary>
    ///     Inicializa uma nova instância de <see cref="BufferDiskImageByteCache" /> com diretório e tamanho limite especificados.
    /// </summary>
    /// <param name="directory">Caminho do diretório no disco onde as imagens serão salvas.</param>
    /// <param name="maxMbSize">Tamanho máximo permitido para o cache em megabytes.</param>
    public BufferDiskImageByteCache(
        string directory = "Cache/Images",
        long maxMbSize = 100)
    {
        _directory = !string.IsNullOrWhiteSpace(directory)
            ? Path.GetFullPath(directory)
            : throw new ArgumentException(
                "Cache directory cannot be empty.",
                nameof(directory));

        if (maxMbSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxMbSize));

        _maxSize = maxMbSize * 1024L * 1024L;

        Initialize();
    }

    public async Task<Stream?> GetAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        string path = GetPath(key);

        if (!File.Exists(path))
            return null;

        try
        {
            MemoryStream stream = new(
                await File.ReadAllBytesAsync(path, cancellationToken)
                    .ConfigureAwait(false),
                writable: false);

            lock (_gate)
            {
                if (_entries.TryGetValue(path, out Entry? entry))
                    entry.LastAccess = DateTime.UtcNow;
            }

            return stream;
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    public async Task SetAsync(
        string key,
        Stream data,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(data);

        Directory.CreateDirectory(_directory);

        string path = GetPath(key);
        string temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";

        try
        {
            await using (FileStream file = new(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                81920,
                FileOptions.SequentialScan | FileOptions.Asynchronous))
            {
                await data.CopyToAsync(file, cancellationToken)
                    .ConfigureAwait(false);
            }

            File.Move(temporaryPath, path, overwrite: true);

            FileInfo info = new(path);

            lock (_gate)
            {
                // A mesma imagem já existia.
                // Remove o tamanho antigo antes de substituir.
                if (_entries.TryGetValue(path, out Entry? existing))
                    _currentSizeBuffer -= existing.Size;

                Entry entry = new()
                {
                    Path = path,
                    Size = info.Length,
                    LastAccess = DateTime.UtcNow
                };

                _entries[path] = entry;
                _currentSizeBuffer += entry.Size;
            }

            EvictIfNeeded();
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }

    public Task RemoveAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        string path = GetPath(key);

        lock (_gate)
        {
            if (_entries.Remove(path, out Entry? entry))
                _currentSizeBuffer -= entry.Size;
        }

        if (File.Exists(path))
            File.Delete(path);

        return Task.CompletedTask;
    }

    public void Clear()
    {
        if (Directory.Exists(_directory))
        {
            foreach (string path in Directory.EnumerateFiles(_directory))
            {
                File.Delete(path);
            }
        }

        lock (_gate)
        {
            _entries.Clear();
            _currentSizeBuffer = 0;
        }
    }

    private string GetPath(string key)
    {
        if (string.IsNullOrEmpty(key))
            throw new ArgumentException(
                "Cache key cannot be empty.",
                nameof(key));

        return Path.Combine(
            _directory,
            Convert.ToHexString(
                SHA256.HashData(
                    Encoding.UTF8.GetBytes(key))));
    }

    private void Initialize()
    {
        var dirInfo = Directory.CreateDirectory(_directory);

        lock (_gate)
        {
            var directoryInfo = new DirectoryInfo(_directory);
            foreach (FileInfo info in directoryInfo.EnumerateFiles())
            {
                if (info.Name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                    continue;

                Entry entry = new()
                {
                    Path = info.FullName,
                    Size = info.Length,
                    LastAccess = info.LastAccessTimeUtc
                };

                _entries[info.FullName] = entry;
                _currentSizeBuffer += entry.Size;
            }
        }

        EvictIfNeeded();
    }

    private void EvictIfNeeded()
    {
        List<string> paths = new();

        lock (_gate)
        {
            if (_currentSizeBuffer <= _maxSize)
                return;

            var candidates = _entries.Values
                .OrderBy(e => e.LastAccess)
                .ToList();

            foreach (var oldest in candidates)
            {
                if (_currentSizeBuffer <= _maxSize)
                    break;

                _entries.Remove(oldest.Path);
                _currentSizeBuffer -= oldest.Size;
                paths.Add(oldest.Path);
            }
        }

        foreach (string path in paths)
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    private sealed class Entry
    {
        public required string Path { get; init; }

        public long Size { get; init; }

        public DateTime LastAccess { get; set; }
    }
}

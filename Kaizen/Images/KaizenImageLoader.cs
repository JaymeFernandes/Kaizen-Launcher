using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using AsyncImageLoader;
using AsyncImageLoader.Core.Caching;
using AsyncImageLoader.Core.Decoding;
using AsyncImageLoader.Core.Pipeline;
using AsyncImageLoader.Core.Transport;
using Avalonia.Media.Imaging;
using Kaizen.Application.Services;

namespace Kaizen.Images;

public static class KaizenImageLoader
{
    private static HttpClient _client = new HttpClient()
    {
        Timeout = Timeout.InfiniteTimeSpan
    };

    private static readonly IImageByteCache _buffer = new BufferDiskImageByteCache(Path.Combine(KaizenDir.Cache, "Blobs"), 100);

    private static IImageMemoryCache _bannerCache = new MemoryImageCache(new MemoryImageCacheOptions()
    {
        SlidingExpiration = TimeSpan.FromMinutes(10),
        AbsoluteExpiration = TimeSpan.FromMinutes(20),
        MaxItems = 8
    });

    private static IImageMemoryCache _memoryCache = new MemoryImageCache(new MemoryImageCacheOptions()
    {
        SlidingExpiration = TimeSpan.FromMinutes(1),
        AbsoluteExpiration = TimeSpan.FromMinutes(5),
        MaxItems = 40
    });

    public static readonly IAsyncImageLoader Banner = ImageLoaderPipelineBuilder
        .Uncached()
        .UseMemoryCache(_bannerCache)
        .UseByteCache(_buffer)
        .UseTransport(new HttpImageTransport(_client))
        .UseDecoder(new CustomBitmapDecode(1920))
        .Build();

    public static readonly IAsyncImageLoader Poster = ImageLoaderPipelineBuilder
        .Uncached()
        .UseHttpClient(_client)
        .UseMemoryCache(_memoryCache)
        .UseByteCache(_buffer)
        .UseTransport(new HttpImageTransport(_client))
        .UseDecoder(new CustomBitmapDecode(300))
        .Build();

    public static readonly IAsyncImageLoader Landscape = ImageLoaderPipelineBuilder
        .Uncached()
        .UseHttpClient(_client)
        .UseMemoryCache(_memoryCache)
        .UseByteCache(_buffer)
        .UseTransport(new HttpImageTransport(_client))
        .UseDecoder(new CustomBitmapDecode(300))
        .Build();

    private sealed class CustomBitmapDecode : IBitmapDecoder
    {
        private readonly int _width;

        public CustomBitmapDecode(int width)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
            _width = width;
        }

        public async Task<Bitmap> DecodeAsync(
            Stream stream,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stream);
            cancellationToken.ThrowIfCancellationRequested();

            if (stream.CanSeek)
                return Bitmap.DecodeToWidth(stream, _width);

            using var buffered = new MemoryStream();

            await stream.CopyToAsync(buffered, cancellationToken)
                .ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();
            buffered.Position = 0;

            return Bitmap.DecodeToWidth(buffered, _width);
        }
    }
}



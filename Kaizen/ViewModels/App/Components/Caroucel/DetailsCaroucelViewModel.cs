using System;
using System.IO;
using Avalonia.Media.Imaging;
using Kaizen.Collactions;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace Kaizen.ViewModels.App.Components.Caroucel;

public partial class DetailsCaroucelViewModel : ViewModelBase
{
    public DisponseObservableCollection<DetailsCaroucelItem> Images { get; } = new();

    [Reactive] private bool _canScroll = false;
    [Reactive] private int _internalImageWidht;

    [Reactive] private DetailsCaroucelItem _selectedItem;
    [Reactive] private int _index = 0;

    [ReactiveCommand]
    private void Next()
        => Index = Index + 1 > (Images.Count - 1) ? 0 : Index + 1;

    [ReactiveCommand]
    private void Previus()
        => Index = Index - 1 < 0 ? Images.Count - 1 : Index - 1;
}

public partial class DetailsCaroucelItem : ReactiveObject, IDisposable
{
    [Reactive] private bool _isSelected = false;
    
    public Bitmap Image { get; set; }
    public Bitmap SmallImage { get; set; }

    public DetailsCaroucelItem(string image)
    {
        Image = new Bitmap(image);
        using var stream = File.OpenRead(image);
        SmallImage = Bitmap.DecodeToWidth(stream, 200);
    }

    public void Dispose()
    {
        Image.Dispose();
        SmallImage.Dispose();
    }
}

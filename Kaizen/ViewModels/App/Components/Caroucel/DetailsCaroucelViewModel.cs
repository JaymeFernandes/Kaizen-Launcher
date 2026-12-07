using System.Collections.ObjectModel;
using Avalonia.Controls;
using ReactiveUI.SourceGenerators;

namespace Kaizen.ViewModels.App.Components.Caroucel;

public partial class DetailsCaroucelViewModel : ViewModelBase
{
    public ObservableCollection<string> Images { get; } = new();

    [Reactive] private bool _canScroll = false;
    [Reactive] private int _internalImageWidht;

    [Reactive] private int _index = 0;

    [ReactiveCommand]
    private void Next()
        => Index = Index + 1 > (Images.Count - 1) ? 0 : Index + 1;
    
    [ReactiveCommand]
    private void Previus()
        => Index = Index - 1 < 0 ? Images.Count - 1 : Index - 1;
}

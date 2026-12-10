using System;
using Avalonia.Controls;
using Kaizen.Core.Interfaces.ViewHost;
using Microsoft.VisualBasic;
using ReactiveUI.Binding;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;

namespace Kaizen.ViewModels.App.Browser;

public partial class BrowserPageViewModel : MainScreenRoutable
{
    
    
    [Reactive] private Uri _url;
    [Reactive] private NativeWebView _content;

    public BrowserPageViewModel(IMainScreen screen) : base(screen)
    {
        Url = new Uri("https://store.epicgames.com/?lang=en-US");
        Content = new NativeWebView
        {
            Source = Url
        };
    }
}

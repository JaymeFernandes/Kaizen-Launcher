using Avalonia;
using Avalonia.Styling;
using Kaizen.Application.Services;
using Kaizen.Core.Interfaces.Apps;
using Kaizen.Core.Interfaces.ViewHost;
using Kaizen.Extensions;
using Kaizen.ViewModels;
using Kaizen.Views.App;
using Kaizen.Views.App.Browser;
using Kaizen.Views.App.Details;
using Microsoft.Extensions.DependencyInjection;
using ReactiveUI.Avalonia.Splat;
using System;

namespace Kaizen;

sealed class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args) => BuildAvaloniaApp()
        .StartWithClassicDesktopLifetime(args);

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .UseReactiveUIWithMicrosoftDependencyResolver(
                services =>
                {

                    services.AddHttpClient();
                    
                    services.AddSingleton<IGameManager, LocalGameManager>();
                    services.AddSingleton<IMainScreen, MainViewModel>();

                    services.AddReactivePage<FeedPage>();
                    services.AddReactivePage<BrowserPage>();
                    services.AddReactivePage<LibraryPage>();
                    services.AddReactivePage<DetailsPage>();
                },
                withResolver: sp =>
                {

                }
            )
            .WithInterFont()
            .LogToTrace();
}

using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Kaizen.Core.Interfaces.ViewHost;
using Kaizen.Views;
using Splat;

namespace Kaizen;

public partial class App : Avalonia.Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow
            {
                DataContext = AppLocator.Current.GetService<IMainScreen>(),
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
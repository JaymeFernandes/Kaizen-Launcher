using System.Collections.ObjectModel;
using Kaizen.Core.Models.Apps;
using Lucide.Avalonia;

namespace Kaizen.ViewModels.App;

public abstract class PageLayoutBase
{
    public ReadOnlyObservableCollection<LocalGameObject> Applications { get; }

    public abstract LucideIconKind Icon { get; }
    public abstract string Name { get; }

    protected PageLayoutBase(ReadOnlyObservableCollection<LocalGameObject> source)
    {
        Applications = source;
    }
}

public class PageGridLayout(ReadOnlyObservableCollection<LocalGameObject> source) : PageLayoutBase(source)
{
    public override LucideIconKind Icon => LucideIconKind.LayoutGrid;

    public override string Name => "Grid";
}

public class PageDetailsLayout(ReadOnlyObservableCollection<LocalGameObject> source) : PageLayoutBase(source)
{
    public override LucideIconKind Icon => LucideIconKind.ListCollapse;

    public override string Name => "Details";
}

public class PageGameLayout(ReadOnlyObservableCollection<LocalGameObject> source) : PageLayoutBase(source)
{
    public override LucideIconKind Icon => LucideIconKind.Gamepad;

    public override string Name => "Gamer";
}




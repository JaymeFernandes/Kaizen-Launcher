using System.Collections.ObjectModel;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;

namespace Kaizen;

public partial class KaizenTheme : Style
{
    public static readonly ObservableCollection<ThemeDefinition> Themes = new();

    public KaizenTheme()
    {
        AvaloniaXamlLoader.Load(this);
    }
}

public class ThemeDefinition
{
    public string Key { get; set; }
    public ThemeVariant? Value { get; }

    public ThemeDefinition(string key, ThemeVariant? variant)
    {
        Key = key;
        Value = variant;
    }
}

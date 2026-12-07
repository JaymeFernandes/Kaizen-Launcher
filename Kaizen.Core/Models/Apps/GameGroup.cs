using Microsoft.VisualBasic;

namespace Kaizen.Core.Models.Apps;

[MemoryPackable]
public partial class GameCollection
{
    public ICollection<GameGroup>? Groups { get; set; }
}

[MemoryPackable]
public partial class GameGroup
{
    public int id { get; set; }
    public string? Name { get; set; }
    
    public DateTime Create { get; set; }
    public DateTime Updated { get; set; }
}

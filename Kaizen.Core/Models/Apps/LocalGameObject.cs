using Kaizen.SDK.Models;

namespace Kaizen.Core.Models.Apps;

[MemoryPackable]
public partial class LocalGameObject : GameObject
{
    public int CollectionId { get; set; } = -1;
    
    public bool Favority { get; set; }
    
    public long PlayTimeInMiliseconds { get; set; }
    
    public DateTime? LastTimePlayed { get; set; }
    
    public DateTime? AddedToLibraryAt { get; set; }
    
    public string? ExecutablePath { get; set; }
}


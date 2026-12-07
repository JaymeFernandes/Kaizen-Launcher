using System.Collections.ObjectModel;
using Kaizen.Core.Models.Apps;

namespace Kaizen.Core.Interfaces.Apps;

public interface IGameManager : IGameCollectionManager
{
    ObservableCollection<LocalGameObject> Games { get; }
    
    
    Task RefreshAsync();

    Task<bool> DeleteGameAsync(string id);
    
    Task<bool> CreateGameAsync(LocalGameObject game);

    Task<bool> UpdateGameAsync(LocalGameObject game);
}

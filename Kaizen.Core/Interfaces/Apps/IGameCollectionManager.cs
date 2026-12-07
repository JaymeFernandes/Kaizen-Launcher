using System.Collections.ObjectModel;
using Kaizen.Core.Models.Apps;

namespace Kaizen.Core.Interfaces.Apps;

public interface IGameCollectionManager
{
    ObservableCollection<GameCollection> Collections { get; }
}

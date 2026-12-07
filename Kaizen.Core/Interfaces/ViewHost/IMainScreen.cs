using ReactiveUI;

namespace Kaizen.Core.Interfaces.ViewHost;

public interface IMainScreen : IScreen
{
    object? Modal { get; set; }
}

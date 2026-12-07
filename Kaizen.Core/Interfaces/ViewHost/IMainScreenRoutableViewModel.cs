using ReactiveUI;

namespace Kaizen.Core.Interfaces.ViewHost;

public interface IMainScreenRoutableViewModel : IRoutableViewModel
{
    new IMainScreen HostScreen { get; }
}

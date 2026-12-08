using System;
using System.Collections.ObjectModel;
using System.Linq;

namespace Kaizen.Collactions;

public class DisponseObservableCollection<T> : ObservableCollection<T>, IDisposable
    where T : class, IDisposable
{
    public void Dispose()
    {
        var items = Items.ToArray();

        Clear();

        foreach (var item in items)
            item.Dispose();
    }
}

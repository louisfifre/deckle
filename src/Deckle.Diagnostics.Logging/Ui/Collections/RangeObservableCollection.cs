using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace Deckle.Diagnostics.Logging.Ui.Collections;

public sealed class RangeObservableCollection<T> : ObservableCollection<T>
{
    public void ReplaceAll(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        List<T> snapshot = [.. items];

        CheckReentrancy();
        Items.Clear();
        foreach (T item in snapshot) Items.Add(item);

        OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(
            NotifyCollectionChangedAction.Reset));
    }
}

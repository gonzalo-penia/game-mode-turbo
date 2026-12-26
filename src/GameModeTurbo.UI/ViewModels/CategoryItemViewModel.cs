using System.Collections.ObjectModel;

namespace GameModeTurbo.UI.ViewModels;

public sealed class CategoryItemViewModel : ObservableObject
{
    private readonly Action<CategoryItemViewModel>? _onEnabledChanged;
    private bool _isEnabled;
    private int _runningCount;

    public CategoryItemViewModel(
        string name,
        bool isEnabled,
        IEnumerable<string> processes,
        Action<CategoryItemViewModel>? onEnabledChanged = null)
    {
        Name = name;
        _isEnabled = isEnabled;
        Processes = new ObservableCollection<string>(processes);
        _onEnabledChanged = onEnabledChanged;
    }

    public string Name { get; }

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (SetProperty(ref _isEnabled, value))
            {
                _onEnabledChanged?.Invoke(this);
            }
        }
    }

    public int RunningCount
    {
        get => _runningCount;
        set
        {
            if (SetProperty(ref _runningCount, value))
            {
                OnPropertyChanged(nameof(RunningSummary));
            }
        }
    }

    public string RunningSummary => _runningCount == 1 ? "1 activo" : $"{_runningCount} activos";

    public ObservableCollection<string> Processes { get; }
}

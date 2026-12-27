using GameModeTurbo.Core.Models;

namespace GameModeTurbo.UI.ViewModels;

public sealed class ServiceItemViewModel : ObservableObject
{
    private readonly Action<ServiceItemViewModel>? _onSelectedChanged;
    private bool _isSelected;
    private WindowsServiceState _currentState = WindowsServiceState.Unknown;

    public ServiceItemViewModel(
        string serviceName,
        string displayName,
        string description,
        bool isOptionalDefaultOff,
        bool isSelected,
        Action<ServiceItemViewModel>? onSelectedChanged = null)
    {
        ServiceName = serviceName;
        DisplayName = displayName;
        Description = description;
        IsOptionalDefaultOff = isOptionalDefaultOff;
        _isSelected = isSelected;
        _onSelectedChanged = onSelectedChanged;
    }

    public string ServiceName { get; }

    public string DisplayName { get; }

    public string Description { get; }

    public bool IsOptionalDefaultOff { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value))
            {
                _onSelectedChanged?.Invoke(this);
            }
        }
    }

    public WindowsServiceState CurrentState
    {
        get => _currentState;
        set
        {
            if (SetProperty(ref _currentState, value))
            {
                OnPropertyChanged(nameof(StateLabel));
                OnPropertyChanged(nameof(StateColorHex));
            }
        }
    }

    public string StateLabel => _currentState switch
    {
        WindowsServiceState.Running => "En ejecución",
        WindowsServiceState.Stopped => "Detenido",
        WindowsServiceState.StartPending => "Iniciando",
        WindowsServiceState.StopPending => "Deteniendo",
        WindowsServiceState.Paused => "Pausado",
        WindowsServiceState.NotFound => "No encontrado",
        WindowsServiceState.AccessDenied => "Sin acceso",
        _ => "Desconocido"
    };

    public string StateColorHex => _currentState switch
    {
        WindowsServiceState.Running => "#34D399",
        WindowsServiceState.Stopped => "#5E5873",
        WindowsServiceState.StartPending or WindowsServiceState.StopPending or WindowsServiceState.Paused => "#FBBF24",
        WindowsServiceState.AccessDenied => "#F472B6",
        _ => "#9B95B0"
    };

    public static IReadOnlyList<ServiceItemViewModel> CreateCatalog(
        IEnumerable<string> enabledServices,
        Action<ServiceItemViewModel>? onSelectedChanged = null)
    {
        var enabledSet = new HashSet<string>(enabledServices, StringComparer.OrdinalIgnoreCase);

        return
        [
            new ServiceItemViewModel(
                "WSearch",
                "Windows Search",
                "Indexación de archivos en segundo plano",
                isOptionalDefaultOff: false,
                isSelected: enabledSet.Contains("WSearch"),
                onSelectedChanged),
            new ServiceItemViewModel(
                "wuauserv",
                "Windows Update",
                "Búsqueda y descarga de actualizaciones",
                isOptionalDefaultOff: false,
                isSelected: enabledSet.Contains("wuauserv"),
                onSelectedChanged),
            new ServiceItemViewModel(
                "Spooler",
                "Cola de impresión",
                "Gestión de trabajos de impresoras",
                isOptionalDefaultOff: false,
                isSelected: enabledSet.Contains("Spooler"),
                onSelectedChanged),
            new ServiceItemViewModel(
                "DiagTrack",
                "Telemetría de Windows",
                "Experiencias del usuario conectadas y telemetría",
                isOptionalDefaultOff: false,
                isSelected: enabledSet.Contains("DiagTrack"),
                onSelectedChanged),
            new ServiceItemViewModel(
                "SysMain",
                "SysMain / Superfetch",
                "Precarga de apps — opcional, desactivado por defecto",
                isOptionalDefaultOff: true,
                isSelected: enabledSet.Contains("SysMain"),
                onSelectedChanged)
        ];
    }
}

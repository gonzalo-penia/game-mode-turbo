using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using GameModeTurbo.Core.Engine;
using GameModeTurbo.Core.Models;
using GameModeTurbo.Core.Persistence;
using GameModeTurbo.Core.Security;
using GameModeTurbo.UI.Services;
using GameModeTurbo.UI.ViewModels;

namespace GameModeTurbo.UI;

public partial class MainWindow : Window
{
    private const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaBorderColor = 34;
    private const int DwmwaCaptionColor = 35;
    private const int DwmwaTextColor = 36;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private readonly string _baseDirectory;
    private readonly JsonConfigStore _configStore;
    private readonly TurboEngine _engine;
    private readonly AppConfig _config;
    private readonly ObservableCollection<CategoryItemViewModel> _categories = [];
    private readonly IReadOnlyList<ServiceItemViewModel> _services;
    private bool _isInitializing = true;

    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => ApplyDarkTitleBar();

        _baseDirectory = AppContext.BaseDirectory;
        _configStore = new JsonConfigStore(Path.Combine(_baseDirectory, "config.json"));
        _engine = TurboEngine.CreateDefault(_baseDirectory);
        _config = _configStore.Load();

        _services = ServiceItemViewModel.CreateCatalog(_config.EnabledServices, OnServiceSelectionChanged);
        ServicesItemsControl.ItemsSource = _services;

        LoadCategories();
        LoadGuardrailsLists();
        SelectProfileTile(_config.ActiveProfile);
        LoadProcessOptions();
        LoadPowerPlans();
        RefreshPermissionBanner();
        RefreshStatusBadge();
        RefreshMetrics();
        SwitchView("Dashboard");

        _isInitializing = false;

        var adminMode = _engine.IsRunningAsAdministrator()
            ? "Administrador (completo: procesos, servicios y energía)"
            : "Estándar (limitado: solo procesos de usuario)";

        WriteLog("INFO", "GameModeTurbo v1.1.0 listo.");
        WriteLog("PERMISOS", $"Modo de ejecución: {adminMode}.");
        WriteLog("GUARDRAIL", $"Protección Zero-Touch Anti-Cheat activa: {ProtectedGuardrails.ImmutableProtectedProcesses.Count} procesos protegidos y {ProtectedGuardrails.AllowedStoppableServices.Count} servicios en allowlist estricta.");
    }

    private void ApplyDarkTitleBar()
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero)
            {
                return;
            }

            var useDarkMode = 1;
            if (DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref useDarkMode, sizeof(int)) != 0)
            {
                _ = DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkModeBefore20H1, ref useDarkMode, sizeof(int));
            }

            // BGR colors for Noir Violet title bar
            var captionColor = 0x000A0707; // #07070A
            var borderColor = 0x00361F23;  // #231F36
            var textColor = 0x00B0959B;    // #9B95B0
            _ = DwmSetWindowAttribute(hwnd, DwmwaCaptionColor, ref captionColor, sizeof(int));
            _ = DwmSetWindowAttribute(hwnd, DwmwaBorderColor, ref borderColor, sizeof(int));
            _ = DwmSetWindowAttribute(hwnd, DwmwaTextColor, ref textColor, sizeof(int));
        }
        catch
        {
            // Degradación limpia en versiones antiguas de Windows.
        }
    }

    private void NavButton_Checked(object sender, RoutedEventArgs e)
    {
        if (_isInitializing || sender is not RadioButton button || button.Tag is not string viewKey)
        {
            return;
        }

        SwitchView(viewKey);
    }

    private void SwitchView(string viewKey)
    {
        if (DashboardView is null || ProcessesView is null || ServicesView is null || LogsView is null || SecurityView is null)
        {
            return;
        }

        DashboardView.Visibility = viewKey == "Dashboard" ? Visibility.Visible : Visibility.Collapsed;
        ProcessesView.Visibility = viewKey == "Processes" ? Visibility.Visible : Visibility.Collapsed;
        ServicesView.Visibility = viewKey == "Services" ? Visibility.Visible : Visibility.Collapsed;
        LogsView.Visibility = viewKey == "Logs" ? Visibility.Visible : Visibility.Collapsed;
        SecurityView.Visibility = viewKey == "Security" ? Visibility.Visible : Visibility.Collapsed;

        UIElement activeView = viewKey switch
        {
            "Processes" => ProcessesView,
            "Services" => ServicesView,
            "Logs" => LogsView,
            "Security" => SecurityView,
            _ => DashboardView
        };

        AnimateViewEnter(activeView);

        (PageTitleText.Text, PageSubtitleText.Text) = viewKey switch
        {
            "Processes" => ("Procesos", "Apps de usuario que se cerrarán antes de jugar"),
            "Services" => ("Servicios y Energía", "Pausa reversible de servicios y plan powercfg"),
            "Logs" => ("Registro", "Historial de simulaciones, activaciones y restauraciones"),
            "Security" => ("Seguridad", "Guardrails inmutables Zero-Touch Anti-Cheat"),
            _ => ("Panel Principal", "Optimización minimalista, segura y reversible")
        };
    }

    private void AnimateViewEnter(UIElement view)
    {
        if (_isInitializing || !SystemParameters.ClientAreaAnimation)
        {
            view.Opacity = 1;
            if (view.RenderTransform is TranslateTransform resetTransform)
            {
                resetTransform.Y = 0;
            }
            return;
        }

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(220);

        view.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = ease });

        if (view.RenderTransform is TranslateTransform transform)
        {
            transform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(6, 0, duration) { EasingFunction = ease });
        }
    }

    private void AnimateRamProgressBar(double targetValue)
    {
        if (_isInitializing || !SystemParameters.ClientAreaAnimation)
        {
            RamUsageBar.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty, null);
            RamUsageBar.Value = targetValue;
            return;
        }

        var animation = new DoubleAnimation(targetValue, TimeSpan.FromMilliseconds(250))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        RamUsageBar.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty, animation);
    }

    private void PlayInputErrorShake()
    {
        if (!SystemParameters.ClientAreaAnimation)
        {
            return;
        }

        var animation = new DoubleAnimationUsingKeyFrames();
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(-5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(40))));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(85))));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(-3, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(130))));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(3, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(175))));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(240))));

        AddProcessShakeTransform.BeginAnimation(TranslateTransform.XProperty, animation);
    }

    private void GoToLogsButton_Click(object sender, RoutedEventArgs e)
    {
        NavLogsButton.IsChecked = true;
    }

    private void LoadCategories()
    {
        _categories.Clear();
        foreach (var (name, processes) in _config.ProcessCategories)
        {
            var isEnabled = !_config.CategoryEnabled.TryGetValue(name, out var flag) || flag;
            _categories.Add(new CategoryItemViewModel(name, isEnabled, processes, OnCategoryEnabledChanged));
        }

        CategoriesListBox.ItemsSource = _categories;
        if (_categories.Count > 0)
        {
            CategoriesListBox.SelectedIndex = 0;
        }
    }

    private void LoadGuardrailsLists()
    {
        var protectedProcesses = ProtectedGuardrails.ImmutableProtectedProcesses
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var protectedServices = ProtectedGuardrails.ImmutableProtectedServices
            .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var allowedServices = ProtectedGuardrails.AllowedStoppableServices
            .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
            .ToList();

        ProtectedProcessesTitleText.Text = $"Procesos protegidos ({protectedProcesses.Count})";
        ProtectedProcessesListBox.ItemsSource = protectedProcesses;

        ProtectedServicesTitleText.Text = $"Servicios protegidos ({protectedServices.Count})";
        ProtectedServicesListBox.ItemsSource = protectedServices;

        AllowedServicesTitleText.Text = $"Allowlist de servicios ({allowedServices.Count})";
        AllowedServicesListBox.ItemsSource = allowedServices;
    }

    private void LoadProcessOptions()
    {
        EnableProcessClosingCheckBox.IsChecked = _config.EnableProcessClosing;
        ForceKillCheckBox.IsChecked = _config.ForceKillAfterGracefulTimeout;
        TimeoutTextBox.Text = _config.GracefulCloseTimeoutMs.ToString();
        EnableServiceOptimizationCheckBox.IsChecked = _config.EnableServiceOptimization;
        EnablePowerPlanSwitchCheckBox.IsChecked = _config.EnablePowerPlanSwitch;
    }

    private void LoadPowerPlans()
    {
        var plans = _engine.GetAvailablePowerPlans();
        PowerPlanComboBox.ItemsSource = plans;

        var selected = plans.FirstOrDefault(p =>
                string.Equals(p.Name, _config.TargetPowerPlanName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(p.Guid, _config.TargetPowerPlanName, StringComparison.OrdinalIgnoreCase))
            ?? plans.FirstOrDefault(p => p.IsActive)
            ?? plans.FirstOrDefault();

        if (selected is not null)
        {
            PowerPlanComboBox.SelectedItem = selected;
        }
    }

    private void RefreshPermissionBanner()
    {
        var isAdmin = _engine.IsRunningAsAdministrator();
        if (isAdmin)
        {
            PermissionBadgeText.Text = "Administrador";
            PermissionBadgeText.Foreground = new SolidColorBrush(Color.FromRgb(0xA7, 0xF3, 0xD0));
            PermissionBadgeDot.Fill = new SolidColorBrush(Color.FromRgb(0x34, 0xD3, 0x99));
            ElevateAdminButton.Visibility = Visibility.Collapsed;
            AdminWarningBanner.Visibility = Visibility.Collapsed;
        }
        else
        {
            PermissionBadgeText.Text = "Modo limitado";
            PermissionBadgeText.Foreground = new SolidColorBrush(Color.FromRgb(0xFD, 0xE6, 0x8A));
            PermissionBadgeDot.Fill = new SolidColorBrush(Color.FromRgb(0xFB, 0xBF, 0x24));
            ElevateAdminButton.Visibility = Visibility.Visible;
            AdminWarningBanner.Visibility = Visibility.Visible;
        }
    }

    private void RefreshStatusBadge()
    {
        var state = _engine.GetCurrentState();
        if (state.IsTurboActive)
        {
            StatusBadgeText.Text = $"TURBO ACTIVO · {state.AppliedProfile.ToString().ToUpperInvariant()}";
            StatusBadgeText.Foreground = new SolidColorBrush(Color.FromRgb(0xC4, 0xB5, 0xFD));
            StatusBadgeBorder.Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x12, 0x33));
            StatusBadgeBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(0x7C, 0x3A, 0xED));
            SidebarStatusText.Text = $"Turbo · {state.AppliedProfile}";
            SidebarStatusDot.Fill = new SolidColorBrush(Color.FromRgb(0xA7, 0x8B, 0xFA));
        }
        else
        {
            StatusBadgeText.Text = "NORMAL";
            StatusBadgeText.Foreground = new SolidColorBrush(Color.FromRgb(0x6E, 0xE7, 0xB7));
            StatusBadgeBorder.Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x1D, 0x17));
            StatusBadgeBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(0x1E, 0x46, 0x39));
            SidebarStatusText.Text = "Normal — Listo";
            SidebarStatusDot.Fill = new SolidColorBrush(Color.FromRgb(0x34, 0xD3, 0x99));
        }
    }

    private void RefreshMetrics()
    {
        var ram = _engine.GetMemorySnapshot();
        if (ram.TotalPhysicalBytes > 0)
        {
            var availGb = ram.AvailableMegabytes / 1024d;
            var totalGb = ram.TotalMegabytes / 1024d;
            var usedPct = (ram.UsedPhysicalBytes / (double)ram.TotalPhysicalBytes) * 100d;
            RamMetricText.Text = $"{availGb:0.0} / {totalGb:0.0} GB";
            AnimateRamProgressBar(Math.Clamp(usedPct, 0, 100));
        }

        var activePlan = _engine.GetActivePowerPlan();
        PowerPlanMetricText.Text = activePlan?.Name ?? "Desconocido";
        PowerPlanTargetHintText.Text = _config.EnablePowerPlanSwitch
            ? $"Destino: {_config.TargetPowerPlanName}"
            : "Cambio automático desactivado";

        var running = _engine.GetCandidateRunningProcesses();
        var runningCountsByName = running
            .GroupBy(p => ProtectedGuardrails.NormalizeProcessName(p.Name), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        foreach (var category in _categories)
        {
            var count = 0;
            foreach (var procName in category.Processes)
            {
                var norm = ProtectedGuardrails.NormalizeProcessName(procName);
                if (ProtectedGuardrails.IsProcessProtectedForProfile(norm, _config.ActiveProfile))
                {
                    continue;
                }

                if (runningCountsByName.TryGetValue(norm, out var matches))
                {
                    count += matches;
                }
            }

            category.RunningCount = count;
        }

        var totalTargetActive = _engine.CountMatchingRunningProcesses(_config);
        ProcessMetricText.Text = totalTargetActive == 1 ? "1 activo" : $"{totalTargetActive} activos";

        var runningSelectedServices = 0;
        foreach (var svc in _services)
        {
            var state = _engine.GetServiceState(svc.ServiceName);
            svc.CurrentState = state;
            if (svc.IsSelected && state == WindowsServiceState.Running)
            {
                runningSelectedServices++;
            }
        }

        var turboState = _engine.GetCurrentState();
        if (turboState.IsTurboActive && turboState.StoppedServices.Count > 0)
        {
            ServicesMetricTitleText.Text = "SERVICIOS PAUSADOS";
            ServicesMetricText.Text = turboState.StoppedServices.Count == 1
                ? "1 pausado"
                : $"{turboState.StoppedServices.Count} pausados";
        }
        else
        {
            ServicesMetricTitleText.Text = "SERVICIOS ALLOWLIST";
            ServicesMetricText.Text = runningSelectedServices == 1
                ? "1 en ejecución"
                : $"{runningSelectedServices} en ejecución";
        }
    }

    private void SelectProfileTile(GameProfileType profile)
    {
        switch (profile)
        {
            case GameProfileType.CounterStrike2:
                ProfileCs2Tile.IsChecked = true;
                break;
            case GameProfileType.Custom:
                ProfileCustomTile.IsChecked = true;
                break;
            default:
                ProfileValorantTile.IsChecked = true;
                break;
        }
    }

    private void ProfileTile_Checked(object sender, RoutedEventArgs e)
    {
        if (_isInitializing || sender is not RadioButton tile || tile.Tag is not string tag)
        {
            return;
        }

        if (!Enum.TryParse<GameProfileType>(tag, out var profile))
        {
            return;
        }

        _config.ActiveProfile = profile;
        SaveConfigSilently();
        RefreshMetrics();
    }

    private void SaveConfigSilently()
    {
        if (_isInitializing)
        {
            return;
        }

        _configStore.Save(_config);
    }

    private void OnCategoryEnabledChanged(CategoryItemViewModel category)
    {
        _config.CategoryEnabled[category.Name] = category.IsEnabled;
        SaveConfigSilently();
        if (!_isInitializing)
        {
            RefreshMetrics();
        }
    }

    private void OnServiceSelectionChanged(ServiceItemViewModel service)
    {
        var selected = _services
            .Where(s => s.IsSelected)
            .Select(s => s.ServiceName)
            .ToList();

        _config.EnabledServices = selected;
        SaveConfigSilently();
        if (!_isInitializing)
        {
            RefreshMetrics();
        }
    }

    private void CategoriesListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SelectedCategoryTitleText is null || CategoryProcessesListBox is null)
        {
            return;
        }

        if (CategoriesListBox.SelectedItem is CategoryItemViewModel category)
        {
            SelectedCategoryTitleText.Text = $"PROCESOS EN '{category.Name.ToUpperInvariant()}' ({category.Processes.Count})";
            CategoryProcessesListBox.ItemsSource = category.Processes;
            if (ProcessValidationText is not null)
            {
                ProcessValidationText.Text = string.Empty;
            }
        }
    }

    private void AddProcessButton_Click(object sender, RoutedEventArgs e)
    {
        TryAddProcessToSelectedCategory();
    }

    private void AddProcessTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            TryAddProcessToSelectedCategory();
        }
    }

    private void TryAddProcessToSelectedCategory()
    {
        ProcessValidationText.Text = string.Empty;

        if (CategoriesListBox.SelectedItem is not CategoryItemViewModel category)
        {
            ProcessValidationText.Text = "Seleccioná primero una categoría.";
            PlayInputErrorShake();
            return;
        }

        var normalized = ProtectedGuardrails.NormalizeProcessName(AddProcessTextBox.Text);
        if (string.IsNullOrEmpty(normalized))
        {
            ProcessValidationText.Text = "Ingresá un nombre de proceso válido.";
            PlayInputErrorShake();
            return;
        }

        if (ProtectedGuardrails.IsProcessProtected(normalized))
        {
            var msg = $"Bloqueado: '{normalized}' pertenece a la denylist inmutable (Windows/Anti-Cheat/Juego/Driver).";
            ProcessValidationText.Text = msg;
            WriteLog("GUARDRAIL", msg);
            PlayInputErrorShake();
            return;
        }

        if (ProtectedGuardrails.IsProcessProtectedForProfile(normalized, _config.ActiveProfile))
        {
            var msg = $"Bloqueado: '{normalized}' es el launcher requerido por el perfil activo '{_config.ActiveProfile}'.";
            ProcessValidationText.Text = msg;
            WriteLog("GUARDRAIL", msg);
            PlayInputErrorShake();
            return;
        }

        if (category.Processes.Any(p => string.Equals(ProtectedGuardrails.NormalizeProcessName(p), normalized, StringComparison.OrdinalIgnoreCase)))
        {
            ProcessValidationText.Text = $"'{normalized}' ya está en la categoría '{category.Name}'.";
            PlayInputErrorShake();
            return;
        }

        category.Processes.Add(normalized);
        _config.ProcessCategories[category.Name] = [.. category.Processes];
        SelectedCategoryTitleText.Text = $"PROCESOS EN '{category.Name.ToUpperInvariant()}' ({category.Processes.Count})";
        AddProcessTextBox.Clear();
        SaveConfigSilently();
        RefreshMetrics();
        WriteLog("CONFIG", $"Proceso '{normalized}' agregado a '{category.Name}'.");
    }

    private void RemoveProcessButton_Click(object sender, RoutedEventArgs e)
    {
        if (CategoriesListBox.SelectedItem is not CategoryItemViewModel category ||
            CategoryProcessesListBox.SelectedItem is not string selectedProcess)
        {
            return;
        }

        category.Processes.Remove(selectedProcess);
        _config.ProcessCategories[category.Name] = [.. category.Processes];
        SelectedCategoryTitleText.Text = $"PROCESOS EN '{category.Name.ToUpperInvariant()}' ({category.Processes.Count})";
        SaveConfigSilently();
        RefreshMetrics();
        WriteLog("CONFIG", $"Proceso '{selectedProcess}' quitado de '{category.Name}'.");
    }

    private void ProcessOptionChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing)
        {
            return;
        }

        _config.EnableProcessClosing = EnableProcessClosingCheckBox.IsChecked == true;
        _config.ForceKillAfterGracefulTimeout = ForceKillCheckBox.IsChecked == true;
        SaveConfigSilently();
    }

    private void TimeoutTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_isInitializing)
        {
            return;
        }

        if (int.TryParse(TimeoutTextBox.Text.Trim(), out var parsed))
        {
            var clamped = Math.Clamp(parsed, 250, 30000);
            _config.GracefulCloseTimeoutMs = clamped;
            TimeoutTextBox.Text = clamped.ToString();
            SaveConfigSilently();
        }
        else
        {
            TimeoutTextBox.Text = _config.GracefulCloseTimeoutMs.ToString();
        }
    }

    private void ServiceOrPowerOptionChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing)
        {
            return;
        }

        _config.EnableServiceOptimization = EnableServiceOptimizationCheckBox.IsChecked == true;
        _config.EnablePowerPlanSwitch = EnablePowerPlanSwitchCheckBox.IsChecked == true;
        SaveConfigSilently();
        RefreshMetrics();
    }

    private void PowerPlanComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || PowerPlanComboBox.SelectedItem is not PowerPlanInfo selectedPlan)
        {
            return;
        }

        _config.TargetPowerPlanName = selectedPlan.Name;
        SaveConfigSilently();
        RefreshMetrics();
    }

    private void RefreshPowerPlansButton_Click(object sender, RoutedEventArgs e)
    {
        var previousInitializing = _isInitializing;
        _isInitializing = true;
        try
        {
            LoadPowerPlans();
        }
        finally
        {
            _isInitializing = previousInitializing;
        }

        RefreshMetrics();
        WriteLog("ENERGÍA", "Lista de planes de energía actualizada.");
    }

    private void RefreshMetricsButton_Click(object sender, RoutedEventArgs e)
    {
        RefreshMetrics();
        WriteLog("INFO", "Métricas del sistema actualizadas.");
    }

    private void ElevateAdminButton_Click(object sender, RoutedEventArgs e)
    {
        if (UacElevationService.TryRestartElevated(out var error))
        {
            Application.Current.Shutdown();
        }
        else if (!string.IsNullOrWhiteSpace(error))
        {
            WriteLog("PERMISOS", error);
        }
    }

    private void SaveConfigButton_Click(object sender, RoutedEventArgs e)
    {
        _configStore.Save(_config);
        WriteLog("CONFIG", "Configuración guardada en config.json.");
    }

    private void OpenLogsFolderButton_Click(object sender, RoutedEventArgs e)
    {
        var logsDir = Path.Combine(_baseDirectory, "logs");
        Directory.CreateDirectory(logsDir);
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = logsDir,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            WriteLog("ERROR", $"No se pudo abrir la carpeta de logs: {ex.Message}");
        }
    }

    private void ClearLogButton_Click(object sender, RoutedEventArgs e)
    {
        LogTextBox.Clear();
        DashboardLogTextBox.Clear();
    }

    private void SetActionControlsEnabled(bool isEnabled)
    {
        DryRunButton.IsEnabled = isEnabled;
        ActivateButton.IsEnabled = isEnabled;
        RestoreButton.IsEnabled = isEnabled;
        ProfileValorantTile.IsEnabled = isEnabled;
        ProfileCs2Tile.IsEnabled = isEnabled;
        ProfileCustomTile.IsEnabled = isEnabled;
        RefreshMetricsButton.IsEnabled = isEnabled;
    }

    private void AppendEngineLogs(IEnumerable<ActionLogEntry> entries)
    {
        foreach (var entry in entries)
        {
            var tag = entry.IsDryRun ? $"DRY-RUN/{entry.Category}" : entry.Category;
            WriteLog(tag, entry.Message);
        }
    }

    private async void DryRunButton_Click(object sender, RoutedEventArgs e)
    {
        SetActionControlsEnabled(false);
        try
        {
            var result = await _engine.SimulateAsync(_config);
            AppendEngineLogs(result.Logs);
            RamDeltaText.Text = "Simulación";
            RamDeltaText.Foreground = new SolidColorBrush(Color.FromRgb(0xA7, 0x8B, 0xFA));
        }
        catch (Exception ex)
        {
            WriteLog("ERROR", $"Error durante la simulación: {ex.Message}");
        }
        finally
        {
            SetActionControlsEnabled(true);
            RefreshStatusBadge();
            RefreshMetrics();
        }
    }

    private async void ActivateButton_Click(object sender, RoutedEventArgs e)
    {
        SetActionControlsEnabled(false);
        try
        {
            _configStore.Save(_config);
            var result = await _engine.ActivateAsync(_config);
            AppendEngineLogs(result.Logs);

            if (result.MemoryBefore is not null && result.MemoryAfter is not null)
            {
                var deltaMb = result.MemoryAfter.AvailableMegabytes - result.MemoryBefore.AvailableMegabytes;
                RamDeltaText.Text = $"{deltaMb:+0;-0;0} MB";
                RamDeltaText.Foreground = deltaMb >= 0
                    ? new SolidColorBrush(Color.FromRgb(0x34, 0xD3, 0x99))
                    : new SolidColorBrush(Color.FromRgb(0xFB, 0xBF, 0x24));
            }
        }
        catch (Exception ex)
        {
            WriteLog("ERROR", $"Error al activar Modo Turbo: {ex.Message}");
        }
        finally
        {
            SetActionControlsEnabled(true);
            RefreshStatusBadge();
            RefreshMetrics();
        }
    }

    private async void RestoreButton_Click(object sender, RoutedEventArgs e)
    {
        SetActionControlsEnabled(false);
        try
        {
            var result = await _engine.RestoreAsync();
            AppendEngineLogs(result.Logs);
            RamDeltaText.Text = string.Empty;
        }
        catch (Exception ex)
        {
            WriteLog("ERROR", $"Error al restaurar estado: {ex.Message}");
        }
        finally
        {
            SetActionControlsEnabled(true);
            RefreshStatusBadge();
            RefreshMetrics();
        }
    }

    private void WriteLog(string category, string message)
    {
        var timestamp = DateTime.Now.ToString("HH:mm:ss");
        var line = $"[{timestamp}] [{category}] {message}{Environment.NewLine}";
        LogTextBox.AppendText(line);
        LogTextBox.ScrollToEnd();
        DashboardLogTextBox.AppendText(line);
        DashboardLogTextBox.ScrollToEnd();
    }
}

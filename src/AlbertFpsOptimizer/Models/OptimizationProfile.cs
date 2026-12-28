using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace AlbertFpsOptimizer.Models;

public enum OptimizationProfileType
{
    BalancedSafe,
    CompetitiveMaxFps,
    Custom
}

public sealed class OptimizationOptions : INotifyPropertyChanged
{
    private OptimizationProfileType _profile = OptimizationProfileType.CompetitiveMaxFps;
    private bool _suppressProfileSwitch;

    private bool _cleanSafeCacheAndShaders = true;
    private bool _highPerformanceGpuPreference = true;
    private bool _disableFullscreenOptimizationsAndDpi = true;
    private bool _enableGameModeAndDisableGameDvr = true;
    private bool _configureHighCpuAndIoPriority = true;
    private bool _optimizeMmcssGamingScheduler = true;
    private bool _activateHighPerformancePowerPlan = true;
    private bool _purgeStandbyMemoryBeforePlay = true;
    private bool _optimizeNetworkAndFlushDns = true;
    private bool _enableHagsIfSupported;
    private bool _createWindowsRestorePoint = true;

    public OptimizationProfileType Profile
    {
        get => _profile;
        set
        {
            if (_profile != value)
            {
                _profile = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsBalancedProfile));
                OnPropertyChanged(nameof(IsCompetitiveProfile));
                OnPropertyChanged(nameof(IsCustomProfile));
            }
        }
    }

    public bool IsBalancedProfile
    {
        get => _profile == OptimizationProfileType.BalancedSafe;
        set
        {
            if (value) ApplyBalancedPreset();
        }
    }

    public bool IsCompetitiveProfile
    {
        get => _profile == OptimizationProfileType.CompetitiveMaxFps;
        set
        {
            if (value) ApplyCompetitivePreset();
        }
    }

    public bool IsCustomProfile
    {
        get => _profile == OptimizationProfileType.Custom;
        set
        {
            if (value) Profile = OptimizationProfileType.Custom;
        }
    }

    public bool CleanSafeCacheAndShaders
    {
        get => _cleanSafeCacheAndShaders;
        set => SetTweakOption(ref _cleanSafeCacheAndShaders, value);
    }

    public bool HighPerformanceGpuPreference
    {
        get => _highPerformanceGpuPreference;
        set => SetTweakOption(ref _highPerformanceGpuPreference, value);
    }

    public bool DisableFullscreenOptimizationsAndDpi
    {
        get => _disableFullscreenOptimizationsAndDpi;
        set => SetTweakOption(ref _disableFullscreenOptimizationsAndDpi, value);
    }

    public bool EnableGameModeAndDisableGameDvr
    {
        get => _enableGameModeAndDisableGameDvr;
        set => SetTweakOption(ref _enableGameModeAndDisableGameDvr, value);
    }

    public bool ConfigureHighCpuAndIoPriority
    {
        get => _configureHighCpuAndIoPriority;
        set => SetTweakOption(ref _configureHighCpuAndIoPriority, value);
    }

    public bool OptimizeMmcssGamingScheduler
    {
        get => _optimizeMmcssGamingScheduler;
        set => SetTweakOption(ref _optimizeMmcssGamingScheduler, value);
    }

    public bool ActivateHighPerformancePowerPlan
    {
        get => _activateHighPerformancePowerPlan;
        set => SetTweakOption(ref _activateHighPerformancePowerPlan, value);
    }

    public bool PurgeStandbyMemoryBeforePlay
    {
        get => _purgeStandbyMemoryBeforePlay;
        set => SetTweakOption(ref _purgeStandbyMemoryBeforePlay, value);
    }

    public bool OptimizeNetworkAndFlushDns
    {
        get => _optimizeNetworkAndFlushDns;
        set => SetTweakOption(ref _optimizeNetworkAndFlushDns, value);
    }

    public bool EnableHagsIfSupported
    {
        get => _enableHagsIfSupported;
        set
        {
            if (_enableHagsIfSupported != value)
            {
                _enableHagsIfSupported = value;
                OnPropertyChanged();
            }
        }
    }

    public bool CreateWindowsRestorePoint
    {
        get => _createWindowsRestorePoint;
        set
        {
            if (_createWindowsRestorePoint != value)
            {
                _createWindowsRestorePoint = value;
                OnPropertyChanged();
            }
        }
    }

    public void ApplyBalancedPreset()
    {
        _suppressProfileSwitch = true;
        try
        {
            CleanSafeCacheAndShaders = true;
            HighPerformanceGpuPreference = true;
            DisableFullscreenOptimizationsAndDpi = true;
            EnableGameModeAndDisableGameDvr = true;
            ConfigureHighCpuAndIoPriority = false;
            OptimizeMmcssGamingScheduler = false;
            ActivateHighPerformancePowerPlan = false;
            PurgeStandbyMemoryBeforePlay = false;
            OptimizeNetworkAndFlushDns = false;
            Profile = OptimizationProfileType.BalancedSafe;
        }
        finally
        {
            _suppressProfileSwitch = false;
        }
    }

    public void ApplyCompetitivePreset()
    {
        _suppressProfileSwitch = true;
        try
        {
            CleanSafeCacheAndShaders = true;
            HighPerformanceGpuPreference = true;
            DisableFullscreenOptimizationsAndDpi = true;
            EnableGameModeAndDisableGameDvr = true;
            ConfigureHighCpuAndIoPriority = true;
            OptimizeMmcssGamingScheduler = true;
            ActivateHighPerformancePowerPlan = true;
            PurgeStandbyMemoryBeforePlay = true;
            OptimizeNetworkAndFlushDns = true;
            Profile = OptimizationProfileType.CompetitiveMaxFps;
        }
        finally
        {
            _suppressProfileSwitch = false;
        }
    }

    private void SetTweakOption(ref bool field, bool value, [CallerMemberName] string? propertyName = null)
    {
        if (field != value)
        {
            field = value;
            OnPropertyChanged(propertyName);
            if (!_suppressProfileSwitch)
            {
                Profile = OptimizationProfileType.Custom;
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

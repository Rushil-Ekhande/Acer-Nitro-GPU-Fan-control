using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using NitroFanControl.App.Models;
using NitroFanControl.App.Services;

namespace NitroFanControl.App;

public partial class MainWindow : Window, IDisposable
{
    private readonly ActivityLog _log;
    private readonly AcerNitroPlatform _platform;
    private readonly DispatcherTimer _pollTimer;
    private FanPreset? _activePreset;
    private int _consecutiveTelemetryFailures;
    private bool _disposed;

    public MainWindow()
    {
        InitializeComponent();

        _log = new ActivityLog();
        _platform = new AcerNitroPlatform(_log);
        _pollTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2)
        };

        _pollTimer.Tick += PollTimer_Tick;
        _log.EntryAdded += OnLogEntryAdded;

        Loaded += OnLoaded;
        Closing += OnClosing;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _pollTimer.Stop();
        _pollTimer.Tick -= PollTimer_Tick;
        _log.EntryAdded -= OnLogEntryAdded;
        Loaded -= OnLoaded;
        Closing -= OnClosing;
        _disposed = true;
    }

    public void TryEmergencyRollback(string reason)
    {
        try
        {
            if (_platform.CanWrite)
            {
                _platform.RestoreAutomatic();
                _activePreset = null;
                _log.Write($"Emergency rollback executed: {reason}.");
            }
        }
        catch (Exception exception)
        {
            _log.Write($"Emergency rollback failed: {exception.Message}");
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        FingerprintTextBlock.Text =
            $"{_platform.Fingerprint.Vendor} | {_platform.Fingerprint.Model} | BIOS {_platform.Fingerprint.BiosVersion}";

        if (!_platform.Fingerprint.IsExactModelMatch)
        {
            UpdateStatus(
                "Unsupported laptop fingerprint",
                "This build is hard-gated to Acer Nitro AN515-45. Diagnostics will remain visible, but write controls are disabled.",
                (SolidColorBrush)FindResource("DangerBrush"));
            SafetyTextBlock.Text = "Read-only model gate";
            ActivePresetTextBlock.Text = "Blocked";
            DisablePresetButtons();
            RefreshTelemetry();
            return;
        }

        if (!_platform.Fingerprint.IsAdministrator)
        {
            UpdateStatus(
                "Administrator access required",
                "The published executable requests elevation automatically. The current process is not elevated, so write controls are disabled.",
                (SolidColorBrush)FindResource("WarningBrush"));
            SafetyTextBlock.Text = "Awaiting elevation";
            ActivePresetTextBlock.Text = "Read-only";
            DisablePresetButtons();
            RefreshTelemetry();
            return;
        }

        UpdateStatus(
            "Control path armed",
            "Exact laptop model and Acer gaming WMI methods detected. The app will fall back to fan-only presets if this BIOS rejects thermal profile control.",
            (SolidColorBrush)FindResource("SuccessBrush"));

        RefreshTelemetry();
        _pollTimer.Start();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        Dispose();
    }

    private void PollTimer_Tick(object? sender, EventArgs e)
    {
        RefreshTelemetry();
    }

    private void QuietButton_Click(object sender, RoutedEventArgs e)
    {
        ApplyPreset(FanPreset.Quiet);
    }

    private void BalancedButton_Click(object sender, RoutedEventArgs e)
    {
        ApplyPreset(FanPreset.Balanced);
    }

    private void PerformanceButton_Click(object sender, RoutedEventArgs e)
    {
        ApplyPreset(FanPreset.Performance);
    }

    private void MaxCoolingButton_Click(object sender, RoutedEventArgs e)
    {
        ApplyPreset(FanPreset.MaxCooling);
    }

    private void RestoreAutoButton_Click(object sender, RoutedEventArgs e)
    {
        ApplyPreset(FanPreset.RestoreAutomatic);
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        RefreshTelemetry();
    }

    private void ApplyPreset(FanPreset preset)
    {
        if (!_platform.CanWrite)
        {
            return;
        }

        try
        {
            _platform.ApplyPreset(preset);
            _activePreset = preset == FanPreset.RestoreAutomatic ? null : preset;
            ActivePresetTextBlock.Text = preset.GetLabel();
            ModeNarrativeTextBlock.Text = _platform.GetPresetNarrative(preset);
            SafetyTextBlock.Text = "Protection armed";
            _consecutiveTelemetryFailures = 0;

            UpdateStatus(
                $"Preset applied: {preset.GetLabel()}",
                _platform.GetPresetNarrative(preset),
                (SolidColorBrush)FindResource("SuccessBrush"));

            HighlightActivePreset();
            RefreshTelemetry();
        }
        catch (Exception exception)
        {
            UpdateStatus(
                "Preset application failed",
                exception.Message,
                (SolidColorBrush)FindResource("DangerBrush"));
            _log.Write($"Preset apply failed: {exception.Message}");
        }
    }

    private void RefreshTelemetry()
    {
        try
        {
            TelemetrySnapshot snapshot = _platform.ReadTelemetry();
            _consecutiveTelemetryFailures = 0;

            CpuTempTextBlock.Text = snapshot.CpuTemperatureCelsius.HasValue
                ? $"{snapshot.CpuTemperatureCelsius.Value} °C"
                : "-- °C";
            GpuTempTextBlock.Text = snapshot.GpuTemperatureCelsius.HasValue
                ? $"{snapshot.GpuTemperatureCelsius.Value} °C"
                : "-- °C";
            CpuRpmTextBlock.Text = snapshot.CpuFanRpm.HasValue
                ? $"{snapshot.CpuFanRpm.Value:N0} rpm"
                : "-- rpm";
            GpuRpmTextBlock.Text = snapshot.GpuFanRpm.HasValue
                ? $"{snapshot.GpuFanRpm.Value:N0} rpm"
                : "-- rpm";

            CpuFanPercentTextBlock.Text = $"Fan target: {FormatPercent(snapshot.CpuFanPercent)}";
            GpuFanPercentTextBlock.Text = $"Fan target: {FormatPercent(snapshot.GpuFanPercent)}";
            CpuModeTextBlock.Text = $"Mode: {snapshot.CpuFanModeLabel}";
            GpuModeTextBlock.Text = $"Mode: {snapshot.GpuFanModeLabel}";
            ProfileTextBlock.Text = snapshot.PlatformProfileLabel;
            PowerTextBlock.Text = snapshot.OnAcPower ? "AC power" : "Battery";
            LastUpdatedTextBlock.Text = snapshot.Timestamp.ToLocalTime().ToString("HH:mm:ss");

            if (!_platform.SupportsPlatformProfiles && _platform.CanWrite && _activePreset is null)
            {
                ModeNarrativeTextBlock.Text = "This BIOS does not expose Acer thermal profiles. Fan-only presets remain available.";
            }

            if (!snapshot.SensorsHealthy)
            {
                SafetyTextBlock.Text = "Telemetry degraded";
                UpdateStatus(
                    "Telemetry sanity check failed",
                    "One or more Acer sensors returned implausible data. Protection will revert if the condition persists.",
                    (SolidColorBrush)FindResource("WarningBrush"));
            }
            else if (_platform.CanWrite)
            {
                SafetyTextBlock.Text = _platform.SupportsPlatformProfiles ? "Protection armed" : "Fan-only control";
            }
        }
        catch (Exception exception)
        {
            _consecutiveTelemetryFailures++;
            SafetyTextBlock.Text = "Telemetry lost";
            UpdateStatus(
                "Telemetry read failed",
                exception.Message,
                (SolidColorBrush)FindResource("DangerBrush"));

            if (_consecutiveTelemetryFailures >= 3 && _platform.CanWrite)
            {
                TryEmergencyRollback("Three consecutive telemetry failures");
                ActivePresetTextBlock.Text = "OEM Auto";
                ModeNarrativeTextBlock.Text = "Protection restored Acer automatic fan behavior after telemetry loss.";
                HighlightActivePreset();
            }
        }
    }

    private void UpdateStatus(string title, string detail, Brush indicator)
    {
        StatusTitleTextBlock.Text = title;
        StatusDetailTextBlock.Text = detail;
        StatusIndicatorDot.Background = indicator;
    }

    private void DisablePresetButtons()
    {
        QuietButton.IsEnabled = false;
        BalancedButton.IsEnabled = false;
        PerformanceButton.IsEnabled = false;
        MaxCoolingButton.IsEnabled = false;
        RestoreAutoButton.IsEnabled = false;
    }

    private void HighlightActivePreset()
    {
        ResetButtonAppearance(QuietButton);
        ResetButtonAppearance(BalancedButton);
        ResetButtonAppearance(PerformanceButton);
        ResetButtonAppearance(MaxCoolingButton);
        ResetButtonAppearance(RestoreAutoButton);

        switch (_activePreset)
        {
            case FanPreset.Quiet:
                SetButtonActive(QuietButton);
                break;
            case FanPreset.Balanced:
                SetButtonActive(BalancedButton);
                break;
            case FanPreset.Performance:
                SetButtonActive(PerformanceButton);
                break;
            case FanPreset.MaxCooling:
                SetButtonActive(MaxCoolingButton);
                break;
            default:
                SetButtonActive(RestoreAutoButton);
                break;
        }
    }

    private void SetButtonActive(System.Windows.Controls.Button button)
    {
        button.Background = (Brush)FindResource("PrimaryBrush");
        button.BorderBrush = (Brush)FindResource("PrimaryBrush");
        button.Foreground = Brushes.Black;
    }

    private static void ResetButtonAppearance(System.Windows.Controls.Button button)
    {
        button.ClearValue(BackgroundProperty);
        button.ClearValue(BorderBrushProperty);
        button.ClearValue(ForegroundProperty);
    }

    private void OnLogEntryAdded(string entry)
    {
        Dispatcher.Invoke(() =>
        {
            LogTextBox.Text = string.Concat(entry, Environment.NewLine, LogTextBox.Text);
        });
    }

    private static string FormatPercent(byte? value)
    {
        return value.HasValue ? $"{value.Value}%" : "-- %";
    }
}
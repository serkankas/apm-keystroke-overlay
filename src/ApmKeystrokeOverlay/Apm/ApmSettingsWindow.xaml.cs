using System.Globalization;
using System.Windows;
using ApmKeystrokeOverlay.Input;

namespace ApmKeystrokeOverlay.Apm;

/// <summary>
/// Exposes the "which input types count as an action" decision from 01_discussion.md, which had
/// no UI until this was flagged as missing during MVP testing. Mutates the same ApmSettings
/// instance the running ApmAggregator holds, so changes apply live (no restart needed).
/// </summary>
public partial class ApmSettingsWindow : Window
{
    private readonly ApmSettings _settings;
    private readonly string _settingsPath;
    private bool _suppressEvents;

    public ApmSettingsWindow(ApmSettings settings, string settingsPath)
    {
        InitializeComponent();
        _settings = settings;
        _settingsPath = settingsPath;

        _suppressEvents = true;
        KeyDownCheck.IsChecked = _settings.CountedKinds.Contains(InputEventKind.KeyDown);
        KeyUpCheck.IsChecked = _settings.CountedKinds.Contains(InputEventKind.KeyUp);
        MouseDownCheck.IsChecked = _settings.CountedKinds.Contains(InputEventKind.MouseButtonDown);
        MouseUpCheck.IsChecked = _settings.CountedKinds.Contains(InputEventKind.MouseButtonUp);
        ScrollCheck.IsChecked = _settings.CountedKinds.Contains(InputEventKind.MouseScroll);
        WindowSecondsBox.Text = _settings.WindowSeconds.ToString(CultureInfo.InvariantCulture);
        _suppressEvents = false;
    }

    private void Kind_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressEvents)
        {
            return;
        }

        SetKind(InputEventKind.KeyDown, KeyDownCheck.IsChecked == true);
        SetKind(InputEventKind.KeyUp, KeyUpCheck.IsChecked == true);
        SetKind(InputEventKind.MouseButtonDown, MouseDownCheck.IsChecked == true);
        SetKind(InputEventKind.MouseButtonUp, MouseUpCheck.IsChecked == true);
        SetKind(InputEventKind.MouseScroll, ScrollCheck.IsChecked == true);
    }

    private void SetKind(InputEventKind kind, bool enabled)
    {
        if (enabled)
        {
            _settings.CountedKinds.Add(kind);
        }
        else
        {
            _settings.CountedKinds.Remove(kind);
        }
    }

    private void WindowSeconds_Changed(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        if (_suppressEvents)
        {
            return;
        }
        if (double.TryParse(WindowSecondsBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var seconds) && seconds > 0)
        {
            _settings.WindowSeconds = seconds;
        }
    }

    private void SaveAndClose_Click(object sender, RoutedEventArgs e)
    {
        ApmSettingsStore.Save(_settings, _settingsPath);
        StatusText.Text = $"Kaydedildi: {DateTime.Now:HH:mm:ss}";
        Close();
    }
}

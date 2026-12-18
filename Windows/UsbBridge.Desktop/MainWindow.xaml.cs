using System;
using System.Windows;
using System.Windows.Interop;
using UsbBridge.Desktop.Input;\nusing UsbBridge.Desktop.Models;\nusing UsbBridge.Desktop.Profiles;

namespace UsbBridge.Desktop;

public partial class MainWindow : Window
{
    private readonly RawInputCapture _capture = new();\n    private readonly GameProfileStore _profileStore = new();\n    private GameProfile _activeProfile = new();
    private int _eventCount;

    public MainWindow()
    {
        InitializeComponent();
        _capture.EventReceived += OnInputEvent;
        Closed += (_, _) => _capture.Dispose();\n        Loaded += async (_, _) => await LoadProfileAsync();
    }

    private async Task LoadProfileAsync()\n    {\n        try\n        {\n            var profiles = await _profileStore.LoadAsync();\n            _activeProfile = profiles[0];\n            ProfileName.Text = _activeProfile.Name;\n            SensitivityX.Value = _activeProfile.MouseSensitivityX;\n            SensitivityY.Value = _activeProfile.MouseSensitivityY;\n            InvertY.IsChecked = _activeProfile.InvertMouseY;\n        }\n        catch (Exception ex)\n        {\n            MessageBox.Show($"Could not load game profile: {ex.Message}", "USB Bridge", MessageBoxButton.OK, MessageBoxImage.Warning);\n        }\n    }\n\n    private async void SaveProfile_Click(object sender, RoutedEventArgs e)\n    {\n        try\n        {\n            _activeProfile = _activeProfile with\n            {\n                Name = string.IsNullOrWhiteSpace(ProfileName.Text) ? "Default" : ProfileName.Text.Trim(),\n                MouseSensitivityX = SensitivityX.Value,\n                MouseSensitivityY = SensitivityY.Value,\n                InvertMouseY = InvertY.IsChecked == true\n            };\n            await _profileStore.SaveAsync(new[] { _activeProfile });\n            CaptureDescription.Text = $"Profile saved · {_activeProfile.Name}";\n        }\n        catch (Exception ex)\n        {\n            MessageBox.Show($"Could not save profile: {ex.Message}", "USB Bridge", MessageBoxButton.OK, MessageBoxImage.Error);\n        }\n    }\n\n    private void StartCapture_Click(object sender, RoutedEventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (!_capture.Start(hwnd))
        {
            MessageBox.Show("Windows could not register Raw Input for this window. Try restarting the app.",
                "USB Bridge", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        CaptureStatus.Text = "● CAPTURE ACTIVE";
        CaptureStatus.Foreground = System.Windows.Media.Brushes.LightGreen;
        CaptureDescription.Text = "Listening to mouse and keyboard while this window is in the foreground.";
        MouseStatus.Text = "Raw mouse stream active";
        KeyboardStatus.Text = "Raw keyboard stream active";
        MouseStatus.Foreground = KeyboardStatus.Foreground = System.Windows.Media.Brushes.LightGreen;
        StartButton.IsEnabled = false;
        StopButton.IsEnabled = true;
    }

    private void StopCapture_Click(object sender, RoutedEventArgs e)
    {
        _capture.Stop();
        CaptureStatus.Text = "● CAPTURE OFF";
        CaptureStatus.Foreground = System.Windows.Media.Brushes.Orange;
        CaptureDescription.Text = "Capture stopped. No input events are being collected.";
        MouseStatus.Text = KeyboardStatus.Text = "Stopped";
        MouseStatus.Foreground = KeyboardStatus.Foreground = System.Windows.Media.Brushes.Orange;
        StartButton.IsEnabled = true;
        StopButton.IsEnabled = false;
    }

    private void OnInputEvent(string value)
    {
        Dispatcher.BeginInvoke(() =>
        {
            EventLog.AppendText($"[{DateTime.Now:HH:mm:ss.fff}] {value}{Environment.NewLine}");
            if (EventLog.LineCount > 300) EventLog.Text = EventLog.Text[(EventLog.Text.IndexOf(Environment.NewLine, StringComparison.Ordinal) + Environment.NewLine.Length)..];
            EventLog.ScrollToEnd();
            _eventCount++;
            EventCount.Text = $"  {_eventCount:N0} EVENTS";
        });
    }

    private void ClearLog_Click(object sender, RoutedEventArgs e)
    {
        EventLog.Clear();
        _eventCount = 0;
        EventCount.Text = "  0 EVENTS";
    }
}
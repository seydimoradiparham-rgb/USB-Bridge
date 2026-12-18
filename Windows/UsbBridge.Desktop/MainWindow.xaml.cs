using System;
using System.Windows;
using System.Windows.Interop;
using UsbBridge.Desktop.Input;

namespace UsbBridge.Desktop;

public partial class MainWindow : Window
{
    private readonly RawInputCapture _capture = new();
    private int _eventCount;

    public MainWindow()
    {
        InitializeComponent();
        _capture.EventReceived += OnInputEvent;
        Closed += (_, _) => _capture.Dispose();
    }

    private void StartCapture_Click(object sender, RoutedEventArgs e)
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
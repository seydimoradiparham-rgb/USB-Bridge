using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Threading.Channels;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using UsbBridge.Desktop.Input;
using UsbBridge.Desktop.Models;
using UsbBridge.Desktop.Profiles;
using UsbBridge.Desktop.Protocol;

namespace UsbBridge.Desktop;

public partial class MainWindow : Window
{
    private readonly RawInputCapture _capture = new();
    private readonly GameProfileStore _profileStore = new();
    private GameProfile _activeProfile = new();
    private GameProfile _standardProfile = new();
    private bool _isDexMode;
    private WinUsbDeviceSession? _usbSession;
    private StreamInputTransport? _usbTransport;
    private AoaHidController? _aoaHid;
    private int _aoaProtocolVersion;
    private int _eventCount;
    private long _controlSequence;
    private bool _disconnecting;
    private readonly Channel<BridgeInputEvent> _inputQueue = Channel.CreateUnbounded<BridgeInputEvent>(new UnboundedChannelOptions { SingleReader = true, SingleWriter = true });
    private readonly CancellationTokenSource _inputPumpShutdown = new();

    public MainWindow()
    {
        InitializeComponent();
        _capture.EventReceived += OnInputEvent;
        _capture.InputReceived += OnCapturedInput;
        _ = ProcessInputQueueAsync();
        Closed += async (_, _) =>
        {
            _capture.Dispose();
            _inputQueue.Writer.TryComplete();
            await DisconnectUsbAsync();
            _inputPumpShutdown.Cancel();
        };
        Loaded += async (_, _) =>
        {
            await LoadProfileAsync();
            await ScanUsbDevicesAsync();
        };
    }

    private async Task LoadProfileAsync()
    {
        try
        {
            var profiles = await _profileStore.LoadAsync();
            _activeProfile = profiles[0];
            _standardProfile = _activeProfile;
            ProfileName.Text = _activeProfile.Name;
            SensitivityX.Value = _activeProfile.MouseSensitivityX;
            SensitivityY.Value = _activeProfile.MouseSensitivityY;
            InvertY.IsChecked = _activeProfile.InvertMouseY;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not load game profile: {ex.Message}", "USB Bridge",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void SaveProfile_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _activeProfile = _activeProfile with
            {
                Name = string.IsNullOrWhiteSpace(ProfileName.Text) ? "Default" : ProfileName.Text.Trim(),
                MouseSensitivityX = SensitivityX.Value,
                MouseSensitivityY = SensitivityY.Value,
                InvertMouseY = InvertY.IsChecked == true
            };
            if (!_isDexMode) _standardProfile = _activeProfile;
            await _profileStore.SaveAsync(new[] { _standardProfile });
            CaptureDescription.Text = $"Profile saved · {_activeProfile.Name}";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not save profile: {ex.Message}", "USB Bridge",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DexMode_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;

        _isDexMode = DexModeToggle.IsChecked == true;
        if (_isDexMode)
        {
            // DeX is a Samsung display environment, not a separate USB protocol.
            // Keep the same system HID transport and apply an independent desktop pointer profile.
            _activeProfile = _activeProfile with
            {
                Name = "Samsung DeX",
                MouseSensitivityX = 1.0,
                MouseSensitivityY = 1.0,
                InvertMouseY = false
            };
            ProfileName.Text = "Samsung DeX";
            SensitivityX.Value = 1.0;
            SensitivityY.Value = 1.0;
            InvertY.IsChecked = false;
            DexModeDescription.Text = "On · Desktop pointer preset active. Connect DeX on the phone separately; USB HID stays the same.";
            OnInputEvent("Samsung DeX profile enabled · standard AOA HID connection unchanged");
        }
        else
        {
            _activeProfile = _standardProfile;
            ProfileName.Text = _standardProfile.Name;
            SensitivityX.Value = _standardProfile.MouseSensitivityX;
            SensitivityY.Value = _standardProfile.MouseSensitivityY;
            InvertY.IsChecked = _standardProfile.InvertMouseY;
            DexModeDescription.Text = "Off · Standard Android input mode remains independent of DeX.";
            OnInputEvent("Samsung DeX profile disabled · restored standard Android profile");
        }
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
        CaptureStatus.Foreground = Brushes.LightGreen;
        CaptureDescription.Text = "Background capture is active: PC keyboard input is forwarded to the phone. Stop capture before entering passwords or private text.";
        MouseStatus.Text = "Raw mouse stream active";
        KeyboardStatus.Text = "Raw keyboard stream active";
        MouseStatus.Foreground = KeyboardStatus.Foreground = Brushes.LightGreen;
        StartButton.IsEnabled = false;
        StopButton.IsEnabled = true;
    }

    private void StopCapture_Click(object sender, RoutedEventArgs e)
    {
        _capture.Stop();
        CaptureStatus.Text = "● CAPTURE OFF";
        CaptureStatus.Foreground = Brushes.Orange;
        CaptureDescription.Text = "Capture stopped. No input events are being collected.";
        MouseStatus.Text = KeyboardStatus.Text = "Stopped";
        MouseStatus.Foreground = KeyboardStatus.Foreground = Brushes.Orange;
        StartButton.IsEnabled = true;
        StopButton.IsEnabled = false;
    }

    private async void Connect_Click(object sender, RoutedEventArgs e)
    {
        ConnectButton.IsEnabled = false;
        BridgeStatus.Text = "در حال شناسایی گوشی و آماده‌سازی اتصال USB…";
        try
        {
            // AOA negotiation must use Samsung's WinUSB ADB interface only.
            // The generic USB device interface is not necessarily WinUSB-backed and
            // can mask the real handshake error with WinUsb_Initialize failures.
            var hostInterfaces = await Task.Run(() => WinUsbDeviceEnumerator.EnumeratePresentUsbInterfaces(includeGenericUsbInterfaces: false));
            var candidates = hostInterfaces
                .Where(d => d.VendorId == 0x04E8 && d.ProductId != AoaHandshake.AccessoryProductId &&
                            d.ProductId != AoaHandshake.AccessoryAdbProductId).ToList();
            if (candidates.Count == 0)
                throw new InvalidOperationException("گوشی سامسونگ پیدا نشد. کابل دیتا را وصل کن و قفل گوشی را باز نگه دار.");

            Exception? lastError = null;
            var negotiated = false;
            foreach (var candidate in candidates)
            {
                try
                {
                    BridgeStatus.Text = "در حال فعال‌سازی حالت USB Accessory…";
                    var result = await Task.Run(async () =>
                    {
                        using var session = WinUsbDeviceSession.Open(candidate.DevicePath);
                        return await AoaHandshake.NegotiateAsync(session.ControlChannel,
                            new AoaIdentity("USB Bridge", "USB Bridge HID", "Keyboard and mouse input",
                                "1.0", "https://github.com/seydimoradiparham-rgb/USB-Bridge", "USB-BRIDGE-001"));
                    });
                    _aoaProtocolVersion = result.ProtocolVersion;
                    negotiated = true;
                    break;
                }
                catch (Exception ex) { lastError = ex; }
            }
            if (!negotiated)
                throw new InvalidOperationException("ویندوز به رابط USB گوشی دسترسی WinUSB ندارد. اتصال HID بدون دسترسی به این رابط ممکن نیست. " +
                    (lastError?.Message ?? "درایور USB سازگار پیدا نشد."));

            UsbInterfacePath? accessory = null;
            for (var attempt = 0; attempt < 15 && accessory is null; attempt++)
            {
                await Task.Delay(700);
                var devices = await Task.Run(() => WinUsbDeviceEnumerator.EnumeratePresentUsbInterfaces());
                accessory = devices.FirstOrDefault(d => d.VendorId == AoaHandshake.GoogleVendorId &&
                    d.ProductId is AoaHandshake.AccessoryProductId or AoaHandshake.AccessoryAdbProductId);
            }
            if (accessory is null)
                throw new TimeoutException("گوشی وارد حالت Accessory نشد یا رابط آن با WinUSB در دسترس نیست.");

            await DisconnectUsbAsync();
            _usbSession = await Task.Run(() => WinUsbDeviceSession.Open(accessory.DevicePath));
            _aoaHid = new AoaHidController(_usbSession.ControlChannel);
            await _aoaHid.RegisterAsync(_aoaProtocolVersion);
            var hwnd = new WindowInteropHelper(this).Handle;
            if (!_capture.Start(hwnd))
                throw new InvalidOperationException("ثبت ورودی موس و کیبورد در ویندوز ناموفق بود.");

            BridgeStatus.Text = "متصل شد · موس و کیبورد فعال‌اند";
            BridgeStatus.Foreground = Brushes.LightGreen;
            DisconnectButton.IsEnabled = true;
            OnInputEvent("AOA HID connected · mouse and keyboard capture active");
        }
        catch (Exception ex)
        {
            await DisconnectUsbAsync();
            _capture.Stop();
            BridgeStatus.Text = ex.Message;
            BridgeStatus.Foreground = Brushes.Orange;
            ConnectButton.IsEnabled = true;
        }
    }

    private async void Disconnect_Click(object sender, RoutedEventArgs e)
    {
        _capture.Stop();
        await DisconnectUsbAsync();
        BridgeStatus.Text = "اتصال قطع شد";
        BridgeStatus.Foreground = Brushes.LightGray;
        ConnectButton.IsEnabled = true;
        DisconnectButton.IsEnabled = false;
    }

    private async void ScanUsb_Click(object sender, RoutedEventArgs e) => await ScanUsbDevicesAsync();

    private async Task ScanUsbDevicesAsync()
    {
        try
        {
            UsbStatus.Text = "Scanning connected USB interfaces…";
            var devices = await Task.Run(() => WinUsbDeviceEnumerator.EnumeratePresentUsbInterfaces());
            UsbDeviceList.ItemsSource = devices;
            if (devices.Count > 0) UsbDeviceList.SelectedIndex = 0;
            UsbStatus.Text = devices.Count == 0
                ? "No USB interfaces found"
                : $"{devices.Count} USB interface(s) found · select the phone interface";
            OnInputEvent("USB scan completed · " + devices.Count + " interface(s)");
        }
        catch (Exception ex)
        {
            UsbStatus.Text = "USB scan failed · " + ex.Message;
            OnInputEvent("USB scan error · " + ex.Message);
        }
    }

    private async void StartAoa_Click(object sender, RoutedEventArgs e)
    {
        if (UsbDeviceList.SelectedItem is not UsbInterfacePath selected)
        {
            MessageBox.Show("Scan USB and select a device interface first.", "USB Bridge",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            UsbStatus.Text = "Opening selected interface and negotiating AOA…";
            var result = await Task.Run(async () =>
            {
                using var session = WinUsbDeviceSession.Open(selected.DevicePath);
                return await AoaHandshake.NegotiateAsync(session.ControlChannel,
                    new AoaIdentity("USB Bridge", "USB Bridge Android Companion",
                        "Windows keyboard and mouse bridge", "1.0", "https://github.com/seydimoradiparham-rgb/USB-Bridge",
                        "USB-BRIDGE-001"));
            });

            _aoaProtocolVersion = result.ProtocolVersion;
            UsbStatus.Text = $"AOA v{result.ProtocolVersion} accepted · phone is re-enumerating · scan again";
            OnInputEvent($"AOA handshake accepted · protocol v{result.ProtocolVersion}");
            MessageBox.Show("The AOA handshake completed. Android should now re-enumerate in accessory mode. Scan USB again and select VID 18D1 / PID 2D00 or 2D01.",
                "USB Bridge", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            UsbStatus.Text = "AOA failed · " + ex.Message;
            OnInputEvent("AOA error · " + ex.Message);
            MessageBox.Show("Could not start Android accessory mode. The selected interface may not be bound to WinUSB.\n\n" + ex.Message,
                "USB Bridge", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void OpenAccessory_Click(object sender, RoutedEventArgs e)
    {
        if (UsbDeviceList.SelectedItem is not UsbInterfacePath selected)
        {
            MessageBox.Show("Scan USB and select the Android accessory interface first.", "USB Bridge",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (selected.VendorId != AoaHandshake.GoogleVendorId ||
            selected.ProductId is not (AoaHandshake.AccessoryProductId or AoaHandshake.AccessoryAdbProductId))
        {
            MessageBox.Show("The selected interface does not identify as an Android Open Accessory device (VID 18D1, PID 2D00 or 2D01).",
                "USB Bridge", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            await DisconnectUsbAsync();
            UsbStatus.Text = "Opening Android accessory bulk endpoints…";
            _usbSession = await Task.Run(() => WinUsbDeviceSession.Open(selected.DevicePath));
            _aoaHid = new AoaHidController(_usbSession.ControlChannel);
            await _aoaHid.RegisterAsync(_aoaProtocolVersion);
            UsbStatus.Text = $"AOA HID active · system keyboard + mouse · {selected.VendorId:X4}:{selected.ProductId:X4}";
            OnInputEvent("AOA HID registered · Android system input is ready for mouse and keyboard");
        }
        catch (Exception ex)
        {
            await DisconnectUsbAsync();
            UsbStatus.Text = "Accessory open failed · " + ex.Message;
            OnInputEvent("USB accessory error · " + ex.Message);
            MessageBox.Show("Could not register the AOA HID keyboard/mouse. Confirm WinUSB access and AOA protocol v2+ support.\n\n" + ex.Message,
                "USB Bridge", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnCapturedInput(BridgeInputEvent inputEvent)
    {
        // Never start one USB task per raw mouse packet. The single consumer below
        // batches adjacent motion reports and preserves key/button transitions.
        if (_aoaHid is not null)
            _inputQueue.Writer.TryWrite(inputEvent);
    }

    private async Task ProcessInputQueueAsync()
    {
        BridgeInputEvent? pending = null;
        try
        {
            while (!_inputPumpShutdown.IsCancellationRequested)
            {
                var current = pending ?? await _inputQueue.Reader.ReadAsync(_inputPumpShutdown.Token);
                pending = null;

                if (current is BridgeInputEvent.MouseMove firstMove)
                {
                    double dx = firstMove.DeltaX;
                    double dy = firstMove.DeltaY;
                    while (_inputQueue.Reader.TryRead(out var next))
                    {
                        if (next is BridgeInputEvent.MouseMove move)
                        {
                            dx += move.DeltaX;
                            dy += move.DeltaY;
                        }
                        else
                        {
                            pending = next;
                            break;
                        }
                    }

                    current = new BridgeInputEvent.MouseMove(firstMove.Sequence, firstMove.TimestampMicros,
                        Math.Clamp(dx, int.MinValue, int.MaxValue),
                        Math.Clamp(dy, int.MinValue, int.MaxValue));
                }

                var hid = _aoaHid;
                if (hid is null) continue;
                try
                {
                    await hid.SendAsync(current, _activeProfile, _inputPumpShutdown.Token);
                }
                catch (OperationCanceledException) when (_inputPumpShutdown.IsCancellationRequested) { break; }
                catch (Exception ex)
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        UsbStatus.Text = "USB send failed · " + ex.Message;
                        OnInputEvent("USB TX error · " + ex.Message);
                    }));
                }
            }
        }
        catch (OperationCanceledException) when (_inputPumpShutdown.IsCancellationRequested) { }
        catch (ChannelClosedException) { }
    }

    private void OnPhoneMessage(ProtocolEnvelope envelope)
    {
        var payloadSummary = string.Empty;
        if (envelope.Type == "hello" && envelope.Payload.ValueKind == JsonValueKind.Object)
        {
            var platform = envelope.Payload.TryGetProperty("platform", out var platformValue)
                ? platformValue.GetString() ?? "unknown" : "unknown";
            var transport = envelope.Payload.TryGetProperty("transport", out var transportValue)
                ? transportValue.GetString() ?? "unknown" : "unknown";
            payloadSummary = $" · {platform} / {transport}";
        }

        Dispatcher.BeginInvoke(new Action(() =>
            OnInputEvent($"PHONE RX · {envelope.Type} · seq {envelope.Sequence}{payloadSummary}")));

        if (envelope.Type == "hello")
            _ = SendHostControlMessageAsync("hello_ack", new { platform = "windows", protocolVersion = 1 });
        else if (envelope.Type == "ping")
            _ = SendHostControlMessageAsync("pong", new { echoSequence = envelope.Sequence });
    }

    private async Task SendHostControlMessageAsync(string type, object payload)
    {
        var transport = _usbTransport;
        if (transport is null) return;

        var timestampMicros = (long)(Stopwatch.GetTimestamp() * (1_000_000.0 / Stopwatch.Frequency));
        var envelope = new ProtocolEnvelope(1, type, Interlocked.Increment(ref _controlSequence),
            timestampMicros, JsonSerializer.SerializeToElement(payload));
        try
        {
            await transport.SendAsync(envelope);
            Dispatcher.BeginInvoke(new Action(() => OnInputEvent($"PHONE TX · {type}")));
        }
        catch (Exception ex)
        {
            Dispatcher.BeginInvoke(new Action(() => OnInputEvent($"PHONE TX error · {ex.Message}")));
        }
    }

    private void OnTransportClosed(Exception? error)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (error is not null) OnInputEvent("USB transport closed · " + error.Message);
            if (!_disconnecting) UsbStatus.Text = "Accessory transport closed · reconnect required";
        }));
    }

    private async Task DisconnectUsbAsync()
    {
        if (_disconnecting) return;
        _disconnecting = true;
        try
        {
            var hid = _aoaHid;
            _aoaHid = null;
            if (hid is not null)
            {
                try { await hid.DisposeAsync(); }
                catch (Exception ex) { OnInputEvent("AOA HID close warning · " + ex.Message); }
            }

            var transport = _usbTransport;
            _usbTransport = null;
            if (transport is not null)
            {
                transport.MessageReceived -= OnPhoneMessage;
                transport.Closed -= OnTransportClosed;
                try { await transport.DisposeAsync(); }
                catch (Exception ex) { OnInputEvent("USB transport close warning · " + ex.Message); }
            }

            _usbSession?.Dispose();
            _usbSession = null;
        }
        finally
        {
            _disconnecting = false;
        }
    }

    private void OnInputEvent(string value)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            EventLog.AppendText($"[{DateTime.Now:HH:mm:ss.fff}] {value}{Environment.NewLine}");
            if (EventLog.LineCount > 300)
            {
                var firstLineEnd = EventLog.Text.IndexOf(Environment.NewLine, StringComparison.Ordinal);
                if (firstLineEnd >= 0)
                    EventLog.Text = EventLog.Text[(firstLineEnd + Environment.NewLine.Length)..];
            }
            EventLog.ScrollToEnd();
            _eventCount++;
            EventCount.Text = $"  {_eventCount:N0} EVENTS";
        }));
    }

    private void ClearLog_Click(object sender, RoutedEventArgs e)
    {
        EventLog.Clear();
        _eventCount = 0;
        EventCount.Text = "  0 EVENTS";
    }
}

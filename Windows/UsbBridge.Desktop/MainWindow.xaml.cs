using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;

namespace UsbBridge.Desktop;

public partial class MainWindow : Window
{
    private static readonly HttpClient Http = CreateClient();
    private string? _tools;
    private Process? _mirror;
    private bool _busy;

    public MainWindow() { InitializeComponent(); Closed += (_, _) => StopMirror(); }

    private static HttpClient CreateClient()
    {
        var c = new HttpClient();
        c.DefaultRequestHeaders.UserAgent.ParseAdd("USB-Bridge-Windows");
        return c;
    }

    private async void Connect_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        _busy = true; ConnectButton.IsEnabled = false;
        try
        {
            SetStatus("در حال آماده‌سازی ابزار اتصال…", false);
            _tools = await EnsureScrcpyAsync();
            var adb = Path.Combine(_tools, "adb.exe");
            var devices = await RunCaptureAsync(adb, "start-server");
            devices = await RunCaptureAsync(adb, "devices");
            if (!devices.Split('\n').Any(x => x.Contains("\tdevice")))
            {
                SetStatus("گوشی شناسایی نشد؛ USB debugging را فعال و اجازه اتصال را روی گوشی تأیید کن.", false);
                MessageBox.Show("گوشی با ADB شناسایی نشد.\n\n۱) Developer options و USB debugging را فعال کن.\n۲) کابل دیتا را وصل کن.\n۳) پیام Allow USB debugging را روی گوشی تأیید کن.\n۴) دوباره اتصال را بزن.", "USB Bridge");
                return;
            }

            var args = "--window-title \"USB Bridge · Android\" --max-size " +
                (QualityBox.SelectedIndex == 0 ? "1280" : QualityBox.SelectedIndex == 2 ? "0" : "1920") +
                (FullscreenOption.IsChecked == true ? " --fullscreen" : "") +
                (StayAwakeOption.IsChecked == true ? " --stay-awake" : "") +
                (TurnScreenOffOption.IsChecked == true ? " --turn-screen-off" : "");
            _mirror = Process.Start(new ProcessStartInfo(Path.Combine(_tools, "scrcpy.exe"), args) { UseShellExecute = false, WorkingDirectory = _tools });
            if (_mirror is null) throw new InvalidOperationException("scrcpy did not start.");
            _mirror.EnableRaisingEvents = true;
            _mirror.Exited += (_, _) => Dispatcher.Invoke(() => { _mirror = null; SetStatus("نمایش بسته شد.", false); ConnectButton.IsEnabled = true; DisconnectButton.IsEnabled = false; });
            SetStatus("گوشی متصل است؛ پنجره نمایش باز شد.", true);
            DisconnectButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            SetStatus("اتصال ناموفق بود: " + ex.Message, false);
            MessageBox.Show("اتصال برقرار نشد:\n" + ex.Message, "USB Bridge", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { _busy = false; ConnectButton.IsEnabled = true; }
    }

    private async Task<string> EnsureScrcpyAsync()
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "USBBridge", "tools");
        Directory.CreateDirectory(root);
        if (File.Exists(Path.Combine(root, "scrcpy.exe")) && File.Exists(Path.Combine(root, "adb.exe"))) return root;

        using var json = JsonDocument.Parse(await Http.GetStringAsync("https://api.github.com/repos/Genymobile/scrcpy/releases/latest"));
        var assets = json.RootElement.GetProperty("assets").EnumerateArray();
        var asset = assets.FirstOrDefault(a => a.GetProperty("name").GetString()!.StartsWith("scrcpy-win64-", StringComparison.OrdinalIgnoreCase)
                                                && a.GetProperty("name").GetString()!.EndsWith(".zip", StringComparison.OrdinalIgnoreCase));
        if (asset.ValueKind == JsonValueKind.Undefined) throw new InvalidOperationException("نسخه ویندوز scrcpy پیدا نشد.");
        var url = asset.GetProperty("browser_download_url").GetString()!;
        var zip = Path.Combine(root, "scrcpy.zip");
        SetStatus("در حال دریافت ابزار نمایش از منبع رسمی…", false);
        await File.WriteAllBytesAsync(zip, await Http.GetByteArrayAsync(url));
        var unpack = Path.Combine(root, "unpack");
        if (Directory.Exists(unpack)) Directory.Delete(unpack, true);
        ZipFile.ExtractToDirectory(zip, unpack);
        var folder = Directory.GetDirectories(unpack).FirstOrDefault() ?? unpack;
        foreach (var file in Directory.GetFiles(folder)) File.Copy(file, Path.Combine(root, Path.GetFileName(file)), true);
        Directory.Delete(unpack, true); File.Delete(zip);
        if (!File.Exists(Path.Combine(root, "scrcpy.exe")) || !File.Exists(Path.Combine(root, "adb.exe")))
            throw new InvalidOperationException("فایل‌های scrcpy کامل دریافت نشدند.");
        return root;
    }

    private static async Task<string> RunCaptureAsync(string exe, string args)
    {
        using var p = new Process { StartInfo = new ProcessStartInfo(exe, args) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true } };
        p.Start();
        var output = await p.StandardOutput.ReadToEndAsync();
        var error = await p.StandardError.ReadToEndAsync();
        await p.WaitForExitAsync();
        if (p.ExitCode != 0) throw new InvalidOperationException(string.IsNullOrWhiteSpace(error) ? output : error);
        return output + error;
    }

    private void Disconnect_Click(object sender, RoutedEventArgs e) => StopMirror();
    private void StopMirror()
    {
        try { if (_mirror is { HasExited: false }) _mirror.Kill(true); } catch { }
        _mirror = null; DisconnectButton.IsEnabled = false; ConnectButton.IsEnabled = true;
        SetStatus("اتصال قطع شد.", false);
    }
    private void SetStatus(string message, bool connected)
    {
        ConnectionState.Text = message;
        StatusBadge.Text = connected ? "● CONNECTED" : "● NOT CONNECTED";
        StatusBadge.Foreground = connected ? System.Windows.Media.Brushes.LightGreen : System.Windows.Media.Brushes.SandyBrown;
        Subtitle.Text = message;
    }
}
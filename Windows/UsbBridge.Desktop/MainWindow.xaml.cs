using System.Windows;

namespace UsbBridge.Desktop;

public partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

    private void Connect_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show("Connection transport is not implemented yet. This build is a UI prototype.", "USB Bridge", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}

using System.Windows;
using ESP32Factory.App.ViewModels;

namespace ESP32Factory.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainWindowViewModel();
    }

    private void OpenSerialMonitor_Click(object sender, RoutedEventArgs e)
    {
        var viewModel = DataContext as MainWindowViewModel;
        var monitor = new SerialMonitorWindow(viewModel?.SelectedPort) { Owner = this };
        monitor.Show();
    }
}

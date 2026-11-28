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
}

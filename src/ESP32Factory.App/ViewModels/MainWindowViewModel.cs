using System.Collections.ObjectModel;
using System.IO;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Microsoft.Win32;
using ESP32Factory.App.Commands;
using ESP32Factory.App.Services;
using ESP32Factory.Core.Models;
using ESP32Factory.Core.Services;

namespace ESP32Factory.App.ViewModels;

public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    private BoardProfile _selectedBoard = BoardCatalog.All[0];
    private int _selectedFlashSize = 4;
    private string? _selectedPort;
    private string _status = "Готово к работе";
    private string _selectedSketch = "Скетч не выбран";
    private string _selectedBin = "BIN-файл не выбран";
    private string _selectedLayout = "Basic";

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<BoardProfile> Boards { get; } = new(BoardCatalog.All);
    public ObservableCollection<int> FlashSizes { get; } = [4];
    public ObservableCollection<string> Layouts { get; } = ["Basic", "Extended"];
    public ObservableCollection<string> Ports { get; } = [];
    public ObservableCollection<string> Logs { get; } = [];

    public BoardProfile SelectedBoard
    {
        get => _selectedBoard;
        set
        {
            if (!Set(ref _selectedBoard, value)) return;
            FlashSizes.Clear();
            foreach (var size in value.FlashSizesMb) FlashSizes.Add(size);
            SelectedFlashSize = value.FlashSizesMb[0];
            OnPropertyChanged(nameof(BoardStatus));
            OnPropertyChanged(nameof(CanUseOperations));
            Log($"Выбрана плата: {value.Name}.");
        }
    }

    public int SelectedFlashSize
    {
        get => _selectedFlashSize;
        set => Set(ref _selectedFlashSize, value);
    }

    public string? SelectedPort
    {
        get => _selectedPort;
        set => Set(ref _selectedPort, value);
    }

    public string Status
    {
        get => _status;
        set => Set(ref _status, value);
    }

    public string SelectedSketch
    {
        get => _selectedSketch;
        set => Set(ref _selectedSketch, value);
    }

    public string SelectedBin
    {
        get => _selectedBin;
        set => Set(ref _selectedBin, value);
    }

    public string SelectedLayout
    {
        get => _selectedLayout;
        set => Set(ref _selectedLayout, value);
    }

    public string BoardStatus => SelectedBoard.Status;
    // Flashing buttons remain disabled until a matching, tested toolchain is wired in.
    public bool CanUseOperations => false;

    public ICommand RefreshPortsCommand { get; }
    public ICommand SelectSketchCommand { get; }
    public ICommand SelectBinCommand { get; }
    public ICommand BuildFlashCommand { get; }
    public ICommand FlashBinCommand { get; }
    public ICommand FactoryResetCommand { get; }

    public MainWindowViewModel()
    {
        RefreshPortsCommand = new RelayCommand(RefreshPorts);
        SelectSketchCommand = new RelayCommand(SelectSketch);
        SelectBinCommand = new RelayCommand(SelectBin);
        BuildFlashCommand = new RelayCommand(() => Log("Операция пока недоступна: движок сборки и прошивки ещё не подключён."));
        FlashBinCommand = new RelayCommand(() => Log("Операция пока недоступна: движок записи BIN ещё не подключён."));
        FactoryResetCommand = new RelayCommand(() => Log("Factory Reset станет доступен после подготовки и проверки отдельных Factory-образов."));
        RefreshPorts();
        Log("ESP32 Factory Desktop запущен. Интерфейс и базовые проверки добавлены.");
        Log("Прошивочные операции пока заблокированы до подключения и тестирования движка.");
    }

    private void SelectSketch()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Выберите основной файл скетча",
            Filter = "Arduino sketch (*.ino)|*.ino",
            CheckFileExists = true
        };
        if (dialog.ShowDialog() != true) return;

        SelectedSketch = Path.GetDirectoryName(dialog.FileName) ?? dialog.FileName;
        Log($"Выбран каталог скетча: {SelectedSketch}");
    }

    private void SelectBin()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Выберите app-only BIN",
            Filter = "Firmware image (*.bin)|*.bin",
            CheckFileExists = true
        };
        if (dialog.ShowDialog() != true) return;

        SelectedBin = dialog.FileName;
        Log($"Выбран BIN: {SelectedBin}");
    }

    private void RefreshPorts()
    {
        Ports.Clear();
        foreach (var port in SerialPortService.GetPortNames()) Ports.Add(port);
        if (SelectedPort is null || !Ports.Contains(SelectedPort))
            SelectedPort = Ports.FirstOrDefault();
        Status = Ports.Count == 0 ? "Платы не обнаружены" : $"Найдено портов: {Ports.Count}";
        Log(Ports.Count == 0 ? "COM-порты не найдены." : $"Обнаружены порты: {string.Join(", ", Ports)}.");
    }

    private void Log(string message)
    {
        Logs.Insert(0, $"[{DateTime.Now:HH:mm:ss}] {message}");
        while (Logs.Count > 250) Logs.RemoveAt(Logs.Count - 1);
    }

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using ESP32Factory.App.Commands;
using ESP32Factory.App.Services;
using ESP32Factory.Core.Models;
using ESP32Factory.Core.Services;

namespace ESP32Factory.App.ViewModels;

public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    private readonly ExternalProcessRunner _processRunner = new();
    private ToolchainPaths _toolchain = ToolchainLocator.Locate();
    private readonly string _appRoot = AppContext.BaseDirectory;
    private readonly string _workRoot = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ESP32Factory", "work");

    private BoardProfile _selectedBoard = BoardCatalog.All[0];
    private int _selectedFlashSize = 4;
    private string? _selectedPort;
    private string _status = "Готово к работе";
    private string _selectedSketch = "Скетч не выбран";
    private string _selectedBin = "BIN-файл не выбран";
    private string _selectedLayout = "Basic";
    private string _toolchainProgress = "Установка инструментов ещё не запускалась.";
    private string? _sketchDirectory;
    private string? _binPath;
    private CancellationTokenSource? _operationCancellation;
    private bool _isBusy;
    private string _deviceStatus = "Плата не подключена";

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
            OnPropertyChanged(nameof(StorageStatus));
            RefreshCommandStates();
            SaveSettings();
            Log($"Выбрана плата: {value.Name}.");
        }
    }

    public int SelectedFlashSize
    {
        get => _selectedFlashSize;
        set
        {
            if (!Set(ref _selectedFlashSize, value)) return;
            RefreshCommandStates();
            OnPropertyChanged(nameof(BoardStatus));
            OnPropertyChanged(nameof(StorageStatus));
            SaveSettings();
        }
    }

    public string? SelectedPort
    {
        get => _selectedPort;
        set
        {
            if (!Set(ref _selectedPort, value)) return;
            RefreshCommandStates();
            SaveSettings();
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (!Set(ref _isBusy, value)) return;
            OnPropertyChanged(nameof(CanCancelOperation));
            (CancelOperationCommand as RelayCommand)?.RaiseCanExecuteChanged();
            RefreshCommandStates();
        }
    }

    public bool CanCancelOperation => IsBusy;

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
        set
        {
            if (!Set(ref _selectedLayout, value)) return;
            OnPropertyChanged(nameof(StorageStatus));
            RefreshCommandStates();
            SaveSettings();
        }
    }

    public string BoardStatus => SelectedBoard.Status;

    public string DeviceStatus { get => _deviceStatus; private set => Set(ref _deviceStatus, value); }

    public bool CanConnect => !IsBusy && !string.IsNullOrWhiteSpace(SelectedPort) && _toolchain.Esptool is not null;

    public string StorageStatus
    {
        get
        {
            try
            {
                var csvPath = BoardCatalog.GetPartitionCsvPath(
                    _appRoot, SelectedBoard.Id, SelectedFlashSize, SelectedLayout);
                if (!File.Exists(csvPath))
                    return "Таблица разделов не найдена.";
                var validation = PartitionTableValidator.Validate(
                    File.ReadAllText(csvPath), BoardCatalog.GetFlashSizeBytes(SelectedFlashSize));
                if (!validation.IsValid)
                    return "Ошибка разметки: " + string.Join("; ", validation.Errors);
                var otaMb = validation.OtaSlotSize is long size
                    ? (size / 1024d / 1024d).ToString("0.##")
                    : "не определён";
                return $"OTA-раздел: {otaMb} МБ";
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
            {
                return $"Разметка недоступна: {ex.Message}";
            }
        }
    }

    public string ToolchainProgress
    {
        get => _toolchainProgress;
        private set => Set(ref _toolchainProgress, value);
    }

    public string ToolchainStatus =>
        _toolchain.CanBuild && _toolchain.CanFlash
            ? "Arduino CLI + ESP32 Core 2.0.9 + esptool готовы"
            : $"Toolchain не готов: " +
              $"{(_toolchain.ArduinoCli is null ? "нет Arduino CLI; " : "")}" +
              $"{(_toolchain.Esp32CoreDirectory is null ? "нет ESP32 Core 2.0.9; " : "")}" +
              $"{(_toolchain.Esptool is null ? "нет esptool; " : "")}" +
              $"{(_toolchain.BootApp0 is null ? "нет boot_app0.bin" : "")}";

    public bool CanBuildFlash =>
        SelectedBoard.IsReady &&
        !string.IsNullOrWhiteSpace(_sketchDirectory) &&
        Directory.Exists(_sketchDirectory) &&
        !string.IsNullOrWhiteSpace(SelectedPort) &&
        _toolchain.CanBuild &&
        File.Exists(BoardCatalog.GetPartitionCsvPath(_appRoot, SelectedBoard.Id, SelectedFlashSize, SelectedLayout));

    public bool CanFlashBin =>
        SelectedBoard.IsReady &&
        !string.IsNullOrWhiteSpace(_binPath) &&
        File.Exists(_binPath) &&
        !string.IsNullOrWhiteSpace(SelectedPort) &&
        _toolchain.CanFlash &&
        File.Exists(BoardCatalog.GetPartitionCsvPath(_appRoot, SelectedBoard.Id, SelectedFlashSize, SelectedLayout));

    public bool CanFactoryReset
    {
        get
        {
            var imageName = BoardCatalog.GetFactoryImageFileName(SelectedBoard.Id, SelectedFlashSize, SelectedLayout);
            return SelectedBoard.IsReady &&
                   imageName is not null &&
                   File.Exists(Path.Combine(_appRoot, imageName)) &&
                   !string.IsNullOrWhiteSpace(SelectedPort) &&
                   _toolchain.Esptool is not null;
        }
    }

    public ICommand InstallToolchainCommand { get; }
    public ICommand CancelOperationCommand { get; }
    public ICommand RefreshPortsCommand { get; }
    public ICommand ConnectCommand { get; }
    public ICommand SelectSketchCommand { get; }
    public ICommand SelectBinCommand { get; }
    public ICommand BuildFlashCommand { get; }
    public ICommand FlashBinCommand { get; }
    public ICommand FactoryResetCommand { get; }

    public MainWindowViewModel()
    {
        var settings = AppSettingsStore.Load();
        _selectedBoard = BoardCatalog.All.FirstOrDefault(x => x.Id == settings.BoardId) ?? BoardCatalog.All[0];
        _selectedFlashSize = _selectedBoard.FlashSizesMb.Contains(settings.FlashSizeMb)
            ? settings.FlashSizeMb
            : _selectedBoard.FlashSizesMb[0];
        _selectedLayout = settings.Layout is "Basic" or "Extended" ? settings.Layout : "Basic";
        _sketchDirectory = Directory.Exists(settings.SketchDirectory) ? settings.SketchDirectory : null;
        _binPath = File.Exists(settings.BinPath) ? settings.BinPath : null;
        _selectedSketch = _sketchDirectory ?? "Скетч не выбран";
        _selectedBin = _binPath ?? "BIN-файл не выбран";

        InstallToolchainCommand = new AsyncRelayCommand(InstallToolchainAsync, () => !IsBusy);
        CancelOperationCommand = new RelayCommand(CancelOperation, () => IsBusy);
        RefreshPortsCommand = new RelayCommand(RefreshPorts);
        ConnectCommand = new AsyncRelayCommand(ConnectAsync, () => CanConnect);
        SelectSketchCommand = new RelayCommand(SelectSketch);
        SelectBinCommand = new RelayCommand(SelectBin);
        BuildFlashCommand = new AsyncRelayCommand(BuildFlashAsync, () => !IsBusy && CanBuildFlash);
        FlashBinCommand = new AsyncRelayCommand(FlashBinAsync, () => !IsBusy && CanFlashBin);
        FactoryResetCommand = new AsyncRelayCommand(FactoryResetAsync, () => !IsBusy && CanFactoryReset);
        FlashSizes.Clear();
        foreach (var size in _selectedBoard.FlashSizesMb) FlashSizes.Add(size);
        RefreshPorts();
        if (!string.IsNullOrWhiteSpace(settings.ComPort) && Ports.Contains(settings.ComPort))
            SelectedPort = settings.ComPort;
        Log("ESP32 Factory Desktop запущен.");
        Log("Настройки предыдущего сеанса восстановлены.");
        Log(ToolchainStatus + ".");
        Log("Поддерживаются профили ESP32, ESP32-C3 и ESP32-S3. Доступность действий зависит от файлов toolchain и Factory-образов.");
    }

    private async Task ConnectAsync()
    {
        if (!CanConnect || SelectedPort is null || _toolchain.Esptool is null) return;
        var token = BeginOperation();
        try
        {
            Status = "Определение платы";
            DeviceStatus = $"Подключение к {SelectedPort}...";
            var detector = new DeviceDetectionService(_processRunner);
            var progress = new Progress<string>(message =>
            {
                DeviceStatus = message;
                Log(message);
            });
            var detected = await detector.DetectAsync(_toolchain.Esptool, _toolchain.Espefuse, SelectedPort, progress, token);

            var profile = BoardCatalog.GetRequired(detected.BoardId);
            SelectedBoard = profile;
            if (detected.FlashSizeMb is int flashSize && profile.FlashSizesMb.Contains(flashSize))
            {
                SelectedFlashSize = flashSize;
                DeviceStatus = $"Подключено: {detected.Summary}. Профиль выбран автоматически.\\n{FormatEfuseSummary(detected.EfuseSummary)}";
            }
            else if (detected.FlashSizeMb is int unsupported)
            {
                DeviceStatus = $"Чип {detected.Chip} обнаружен, но Flash {unsupported} MB не поддерживается текущим профилем.\\n{FormatEfuseSummary(detected.EfuseSummary)}";
            }
            else
            {
                DeviceStatus = $"Чип {detected.Chip} обнаружен. Объём Flash не удалось определить — оставлено прежнее значение.\\n{FormatEfuseSummary(detected.EfuseSummary)}";
            }

            Status = "Плата подключена";
            Log($"Устройство: {detected.Chip}; Flash: {(detected.FlashSizeMb?.ToString() ?? "не определена")} MB; порт {SelectedPort}.");
            Log("Результат eFuse (только чтение): " + FormatEfuseSummary(detected.EfuseSummary));
            Log("PSRAM автоматически не подтверждалась; её профиль будет определяться отдельной диагностикой.");
            RefreshCommandStates();
        }
        catch (OperationCanceledException)
        {
            Status = "Подключение отменено";
            DeviceStatus = "Подключение отменено.";
            Log("Определение платы отменено.");
        }
        catch (Exception ex)
        {
            Status = "Не удалось подключиться";
            DeviceStatus = ex.Message;
            Log($"ОШИБКА ПОДКЛЮЧЕНИЯ: {ex.Message}");
            MessageBox.Show(ex.Message, "ESP32 Factory — подключение",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { EndOperation(); }
    }

    private static string FormatEfuseSummary(string summary)
    {
        var compact = string.Join(" ", summary.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return compact.Length <= 900 ? $"eFuse: {compact}" : $"eFuse: {compact[..900]}…";
    }

    private async Task InstallToolchainAsync()
    {
        if (IsBusy) return;
        var token = BeginOperation();
        try
        {
            Status = "Установка инструментов";
            ToolchainProgress = "Подготовка каталогов и проверка Arduino CLI...";
            Log("Начата подготовка автономного toolchain.");
            var provisioner = new ToolchainProvisioner(_processRunner);
            var progress = new Progress<string>(message =>
            {
                ToolchainProgress = message;
                Log(message);
            });
            _toolchain = await provisioner.ProvisionAsync(progress, token);
            OnPropertyChanged(nameof(ToolchainStatus));
            RefreshCommandStates();
            Status = "Инструменты готовы";
            ToolchainProgress = "Arduino CLI, ESP32 Core, esptool и библиотеки проверены.";
            Log("Toolchain установлен и проверен.");
        }
        catch (OperationCanceledException)
        {
            Status = "Установка инструментов отменена";
            ToolchainProgress = "Операция отменена пользователем.";
            Log("Установка toolchain отменена.");
        }
        catch (Exception ex)
        {
            Status = "Ошибка установки инструментов";
            ToolchainProgress = $"Ошибка: {ex.Message}";
            Log($"ОШИБКА TOOLCHAIN: {ex}");
            MessageBox.Show(ex.Message, "ESP32 Factory — установка инструментов",
                MessageBoxButton.OK, MessageBoxImage.Error);
            OnPropertyChanged(nameof(ToolchainStatus));
            RefreshCommandStates();
        }
        finally { EndOperation(); }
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

        _sketchDirectory = Path.GetDirectoryName(dialog.FileName);
        SelectedSketch = _sketchDirectory ?? dialog.FileName;
        Log($"Выбран каталог скетча: {_sketchDirectory}");
        RefreshCommandStates();
        SaveSettings();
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

        _binPath = dialog.FileName;
        SelectedBin = dialog.FileName;
        Log($"Выбран BIN: {_binPath}");
        RefreshCommandStates();
        SaveSettings();
    }

    private void RefreshPorts()
    {
        Ports.Clear();
        foreach (var port in SerialPortService.GetPortNames()) Ports.Add(port);
        if (SelectedPort is null || !Ports.Contains(SelectedPort))
            SelectedPort = Ports.FirstOrDefault();
        Status = Ports.Count == 0 ? "Платы не обнаружены" : $"Найдено портов: {Ports.Count}";
        Log(Ports.Count == 0 ? "COM-порты не найдены." : $"Обнаружены порты: {string.Join(", ", Ports)}.");
        RefreshCommandStates();
    }

    private async Task BuildFlashAsync()
    {
        if (IsBusy || !CanBuildFlash || !_toolchain.CanBuild || _toolchain.ArduinoCli is null || _sketchDirectory is null || SelectedPort is null)
            return;
        var token = BeginOperation();

        try
        {
            Status = "Проверка зависимостей скетча";
            var dependencyRoots = new List<string>();
            if (_toolchain.Esp32CoreDirectory is not null)
                dependencyRoots.Add(_toolchain.Esp32CoreDirectory);
            dependencyRoots.Add(Path.Combine(_appRoot, "libraries"));
            if (_toolchain.ArduinoConfigFile is not null)
            {
                var configRoot = Path.GetDirectoryName(_toolchain.ArduinoConfigFile);
                if (!string.IsNullOrWhiteSpace(configRoot))
                    dependencyRoots.Add(Path.Combine(configRoot, "user", "libraries"));
            }

            var missingHeaders = SketchDependencyScanner.FindMissingHeaders(_sketchDirectory, dependencyRoots);
            if (missingHeaders.Count > 0)
            {
                var details = string.Join(Environment.NewLine,
                    missingHeaders.Select(x => $"• {x.Header} (подключён в {x.ReferencedBy})"));
                throw new InvalidOperationException(
                    "Не найдены заголовки зависимостей скетча:" + Environment.NewLine +
                    details + Environment.NewLine + Environment.NewLine +
                    "Установите соответствующие библиотеки в каталог libraries и повторите сборку. " +
                    "Это предварительная проверка; окончательную совместимость подтверждает компилятор.");
            }

            Log("Предварительная проверка заголовков пройдена.");
            Status = "Подготовка скетча";
            Directory.CreateDirectory(_workRoot);
            var partitionCsv = BoardCatalog.GetPartitionCsvPath(_appRoot, SelectedBoard.Id, SelectedFlashSize, SelectedLayout);
            var stagingRoot = Path.Combine(_workRoot, "staging");
            var staged = SketchStagingService.Stage(
                _sketchDirectory, stagingRoot, partitionCsv, BoardCatalog.GetFlashSizeBytes(SelectedFlashSize));
            if (!staged.IsValid || staged.StagedDirectory is null)
                throw new InvalidOperationException(string.Join(Environment.NewLine, staged.Errors));

            var buildDirectory = Path.Combine(_workRoot, "build", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(buildDirectory);

            Status = "Компиляция";
            Log($"Сборка {SelectedBoard.Name}, Flash {SelectedFlashSize} MB, {SelectedLayout}.");
            var progress = new Progress<string>(Log);
            var compile = ArduinoCliCommandBuilder.BuildCompile(
                _toolchain.ArduinoCli, SelectedBoard.Fqbn + $":FlashSize={SelectedFlashSize}M",
                staged.StagedDirectory, buildDirectory, _toolchain.ArduinoConfigFile);
            var compileResult = await _processRunner.RunAsync(compile, progress, token);
            if (!compileResult.Succeeded)
                throw new InvalidOperationException($"Arduino CLI завершился с кодом {compileResult.ExitCode}. Проверьте журнал.");

            Status = "Прошивка";
            var upload = ArduinoCliCommandBuilder.BuildUpload(
                _toolchain.ArduinoCli, SelectedBoard.Fqbn + $":FlashSize={SelectedFlashSize}M",
                staged.StagedDirectory, buildDirectory, SelectedPort, _toolchain.ArduinoConfigFile);
            var uploadResult = await _processRunner.RunAsync(upload, progress, token);
            if (!uploadResult.Succeeded)
                throw new InvalidOperationException($"Загрузка завершилась с кодом {uploadResult.ExitCode}. Проверьте подключение и BOOT-режим.");

            Status = "Сборка и прошивка завершены";
            Log("Успешно: скетч собран и загружен.");
        }
        catch (OperationCanceledException)
        {
            Status = "Операция отменена";
            Log("Сборка/прошивка отменена пользователем.");
        }
        catch (Exception ex)
        {
            Status = "Ошибка сборки/прошивки";
            Log($"ОШИБКА: {ex.Message}");
            MessageBox.Show(ex.Message, "ESP32 Factory", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { EndOperation(); }
    }

    private async Task FlashBinAsync()
    {
        if (IsBusy || !CanFlashBin || _toolchain.Esptool is null || _toolchain.BootApp0 is null ||
            _binPath is null || SelectedPort is null)
            return;
        var token = BeginOperation();

        try
        {
            var csv = File.ReadAllText(BoardCatalog.GetPartitionCsvPath(
                _appRoot, SelectedBoard.Id, SelectedFlashSize, SelectedLayout));
            var partitions = PartitionTableValidator.Validate(csv, BoardCatalog.GetFlashSizeBytes(SelectedFlashSize));
            if (!partitions.IsValid || partitions.OtaSlotSize is null)
                throw new InvalidOperationException("Таблица разделов не прошла проверку: " +
                                                    string.Join("; ", partitions.Errors));

            var validation = FirmwareImageValidator.Validate(_binPath, partitions.OtaSlotSize.Value);
            if (!validation.IsValid) throw new InvalidOperationException(validation.Message);

            var command = EsptoolCommandBuilder.BuildFlashAppOnly(
                _toolchain.Esptool, SelectedBoard.Chip, SelectedPort,
                _toolchain.BootApp0, _binPath, _appRoot);
            Status = "Прошивка BIN";
            Log($"Запись app-only BIN в OTA slot 0: {validation.Size:N0} байт.");
            var result = await _processRunner.RunAsync(command, new Progress<string>(Log), token);
            if (!result.Succeeded)
                throw new InvalidOperationException($"esptool завершился с кодом {result.ExitCode}.");

            Status = "BIN прошит";
            Log("Успешно: BIN загружен в OTA slot 0.");
        }
        catch (OperationCanceledException)
        {
            Status = "Операция отменена";
            Log("Прошивка BIN отменена пользователем.");
        }
        catch (Exception ex)
        {
            Status = "Ошибка прошивки BIN";
            Log($"ОШИБКА: {ex.Message}");
            MessageBox.Show(ex.Message, "ESP32 Factory", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { EndOperation(); }
    }

    private async Task FactoryResetAsync()
    {
        if (!CanFactoryReset || _toolchain.Esptool is null || SelectedPort is null)
            return;

        var imageName = BoardCatalog.GetFactoryImageFileName(SelectedBoard.Id, SelectedFlashSize, SelectedLayout);
        if (imageName is null) return;
        var imagePath = Path.Combine(_appRoot, imageName);

        var answer = MessageBox.Show(
            $"Будет полностью стёрта Flash платы {SelectedBoard.Name} ({SelectedFlashSize} MB), " +
            $"включая NVS и Preferences. Затем будет записан образ {imageName}. Продолжить?",
            "Подтверждение Factory Reset",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes) return;

        if (IsBusy) return;
        var token = BeginOperation();
        try
        {
            Status = "Стирание Flash";
            Log($"Factory Reset: {SelectedBoard.Name}, Flash {SelectedFlashSize} MB, {SelectedLayout}.");
            var progress = new Progress<string>(Log);
            var erase = EsptoolCommandBuilder.BuildEraseFlash(
                _toolchain.Esptool, SelectedBoard.Chip, SelectedPort, _appRoot);
            var eraseResult = await _processRunner.RunAsync(erase, progress, token);
            if (!eraseResult.Succeeded)
                throw new InvalidOperationException($"Стирание Flash завершилось с кодом {eraseResult.ExitCode}.");

            Status = "Запись Factory";
            var write = EsptoolCommandBuilder.BuildWriteFactoryImage(
                _toolchain.Esptool, SelectedBoard.Chip, SelectedPort, imagePath, _appRoot);
            var writeResult = await _processRunner.RunAsync(write, progress, token);
            if (!writeResult.Succeeded)
                throw new InvalidOperationException($"Запись Factory завершилась с кодом {writeResult.ExitCode}.");

            Status = "Factory установлена";
            Log("Успешно: Factory-образ записан.");
        }
        catch (OperationCanceledException)
        {
            Status = "Factory Reset отменён. Если Flash уже был стёрт, потребуется повторная прошивка Factory-образа.";
            Log("Factory Reset отменён пользователем. Проверьте состояние платы перед дальнейшим использованием.");
        }
        catch (Exception ex)
        {
            Status = "Ошибка Factory Reset";
            Log($"ОШИБКА: {ex.Message}");
            MessageBox.Show(ex.Message, "ESP32 Factory", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { EndOperation(); }
    }

    private CancellationToken BeginOperation()
    {
        _operationCancellation = new CancellationTokenSource();
        IsBusy = true;
        return _operationCancellation.Token;
    }

    private void CancelOperation()
    {
        if (_operationCancellation is null) return;
        Log("Запрошена отмена операции...");
        _operationCancellation.Cancel();
    }

    private void EndOperation()
    {
        _operationCancellation?.Dispose();
        _operationCancellation = null;
        IsBusy = false;
    }

    private void SaveSettings()
    {
        try
        {
            AppSettingsStore.Save(new AppSettings(
                SelectedBoard.Id, SelectedFlashSize, SelectedLayout,
                SelectedPort, _sketchDirectory, _binPath));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log($"Не удалось сохранить настройки: {ex.Message}");
        }
    }

    private void RefreshCommandStates()
    {
        OnPropertyChanged(nameof(ToolchainStatus));
        OnPropertyChanged(nameof(CanConnect));
        OnPropertyChanged(nameof(CanBuildFlash));
        OnPropertyChanged(nameof(CanFlashBin));
        OnPropertyChanged(nameof(CanFactoryReset));
        (InstallToolchainCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
        (ConnectCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
        (BuildFlashCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
        (FlashBinCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
        (FactoryResetCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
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

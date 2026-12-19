using System.IO;
using System.IO.Ports;
using System.Text;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;

namespace ESP32Factory.App;

public partial class SerialMonitorWindow : Window
{
    private readonly SerialPort _serialPort = new();
    private readonly StringBuilder _log = new();
    private bool _closing;

    public SerialMonitorWindow(string? port)
    {
        InitializeComponent();
        PortBox.Text = port ?? "";
        if (string.IsNullOrWhiteSpace(port))
        {
            ConnectButton.IsEnabled = false;
            AppendLine("Сначала выберите COM-порт в главном окне.");
        }
        _serialPort.DataReceived += SerialPort_DataReceived;
        Closed += (_, _) => Disconnect();
    }

    private void Connect_Click(object sender, RoutedEventArgs e)
    {
        if (_serialPort.IsOpen)
        {
            Disconnect();
            return;
        }

        try
        {
            if (string.IsNullOrWhiteSpace(PortBox.Text))
                throw new InvalidOperationException("COM-порт не выбран.");
            var selected = (BaudBox.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Content?.ToString();
            if (!int.TryParse(selected, out var baudRate))
                baudRate = 115200;

            _serialPort.PortName = PortBox.Text;
            _serialPort.BaudRate = baudRate;
            _serialPort.DataBits = 8;
            _serialPort.Parity = Parity.None;
            _serialPort.StopBits = StopBits.One;
            _serialPort.Handshake = Handshake.None;
            _serialPort.Encoding = Encoding.UTF8;
            _serialPort.ReadTimeout = 500;
            _serialPort.WriteTimeout = 1000;
            _serialPort.DtrEnable = false;
            _serialPort.RtsEnable = false;
            _serialPort.Open();
            ConnectButton.Content = "Отключить";
            AppendLine($"Подключено к {_serialPort.PortName} · {baudRate} baud.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            AppendLine($"ОШИБКА: {ex.Message}");
            MessageBox.Show(ex.Message, "Serial Monitor", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Disconnect()
    {
        if (_serialPort.IsOpen)
        {
            try { _serialPort.Close(); }
            catch (IOException) { }
        }
        if (!_closing && IsLoaded)
            ConnectButton.Content = "Подключить";
    }

    private void SerialPort_DataReceived(object sender, SerialDataReceivedEventArgs e)
    {
        try
        {
            var data = _serialPort.ReadExisting();
            if (string.IsNullOrEmpty(data)) return;
            Dispatcher.InvokeAsync(() =>
            {
                if (_closing) return;
                var text = TimestampCheck.IsChecked == true
                    ? PrefixTimestamps(data)
                    : data;
                OutputBox.AppendText(text);
                if (OutputBox.Text.Length > 1_000_000)
                    OutputBox.Text = OutputBox.Text[^750_000..];
                OutputBox.ScrollToEnd();
                _log.Append(text);
            });
        }
        catch (InvalidOperationException) { }
        catch (IOException) { }
    }

    private static string PrefixTimestamps(string data)
    {
        var lines = data.Replace("\r\n", "\n").Split('\n');
        if (lines.Length == 1) return $"[{DateTime.Now:HH:mm:ss.fff}] {data}";
        var result = new StringBuilder();
        for (var i = 0; i < lines.Length; i++)
        {
            if (i == lines.Length - 1 && lines[i].Length == 0) result.AppendLine();
            else result.Append('[').Append(DateTime.Now.ToString("HH:mm:ss.fff")).Append("] ").AppendLine(lines[i]);
        }
        return result.ToString();
    }

    private void Send_Click(object sender, RoutedEventArgs e) => SendInput();

    private void Input_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        SendInput();
        e.Handled = true;
    }

    private void SendInput()
    {
        if (!_serialPort.IsOpen)
        {
            AppendLine("Сначала подключитесь к порту.");
            return;
        }

        try
        {
            var ending = LineEndingBox.SelectedIndex switch
            {
                1 => "\n",
                2 => "\r\n",
                _ => ""
            };
            var payload = InputBox.Text + ending;
            _serialPort.Write(payload);
            AppendLine($"> {InputBox.Text}");
            _log.AppendLine($"> {InputBox.Text}");
            InputBox.Clear();
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            AppendLine($"ОШИБКА ОТПРАВКИ: {ex.Message}");
        }
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        OutputBox.Clear();
        _log.Clear();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Сохранить журнал Serial Monitor",
            Filter = "Текстовый файл (*.txt)|*.txt",
            FileName = $"esp32-serial-{DateTime.Now:yyyyMMdd-HHmmss}.txt"
        };
        if (dialog.ShowDialog(this) != true) return;
        File.WriteAllText(dialog.FileName, _log.ToString(), Encoding.UTF8);
        AppendLine($"Журнал сохранён: {dialog.FileName}");
    }

    private void AppendLine(string message)
    {
        var line = $"[{DateTime.Now:HH:mm:ss.fff}] {message}{Environment.NewLine}";
        OutputBox.AppendText(line);
        OutputBox.ScrollToEnd();
        _log.Append(line);
    }

    protected override void OnClosed(EventArgs e)
    {
        _closing = true;
        Disconnect();
        _serialPort.DataReceived -= SerialPort_DataReceived;
        _serialPort.Dispose();
        base.OnClosed(e);
    }
}
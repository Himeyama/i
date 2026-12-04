using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace MozcWinUI;

public sealed partial class MainPage : Page
{
    MainWindow? _window;
    bool _ready;
    Task<bool> _saving = Task.FromResult(true);
    public MainPage() => InitializeComponent();

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _window = e.Parameter as MainWindow;
        if (_window is not null) _window.BeforeClose = () => _saving.IsCompleted ? Task.FromResult(true) : _saving;
        Backdrop.SelectedIndex = MainWindow.ReadBackdrop() ? 1 : 0;
        await ReloadAsync();
    }

    internal static async Task<string> RunBridgeAsync(params string[] arguments)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "mozc_winui_bridge.exe");
        ProcessStartInfo start = new(path) { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
        start.StandardOutputEncoding = System.Text.Encoding.UTF8;
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        using Process process = Process.Start(start) ?? throw new InvalidOperationException("設定プロセスを開始できませんでした。");
        string output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        if (process.ExitCode == 7 && arguments.Length > 0 && arguments[0].StartsWith("dictionary-", StringComparison.Ordinal))
            throw new InvalidOperationException("辞書には保存されましたが、変換エンジンを再読み込みできませんでした。");
        if (process.ExitCode == 6) throw new InvalidOperationException("選択した単語が別の操作で変更されています。画面を開き直してください。");
        if (process.ExitCode != 0) throw new InvalidOperationException($"Mozc との通信に失敗しました ({process.ExitCode})。");
        return output;
    }

    internal static async Task SaveTableAsync(string operation, string value)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "mozc_winui_bridge.exe");
        ProcessStartInfo start = new(path) { UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true, StandardInputEncoding = new System.Text.UTF8Encoding(false) };
        start.ArgumentList.Add(operation);
        using Process process = Process.Start(start) ?? throw new InvalidOperationException("設定プロセスを開始できませんでした。");
        await process.StandardInput.WriteAsync(value);
        process.StandardInput.Close();
        await process.WaitForExitAsync();
        if (process.ExitCode != 0) throw new InvalidOperationException($"表の形式を確認してください ({process.ExitCode})。");
    }

    async Task ReloadAsync()
    {
        SettingsPanel.IsEnabled = false;
        AdvancedButton.IsEnabled = false;
        try
        {
            string output = await RunBridgeAsync("get");
            string[] values = output.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (values.Length != 7) throw new InvalidDataException("Mozc から不正な設定を受信しました。");
            int[] numbers = Array.ConvertAll(values, int.Parse);
            if (numbers[0] is < 0 or > 1 || numbers[1] is < 0 or > 3 || numbers[2] is < 0 or > 2 ||
                numbers[3] is < 0 or > 1 || numbers[4] is < 0 or > 1 || numbers[5] is < 0 or > 1 || numbers[6] is < 0 or > 1)
                throw new InvalidDataException("Mozc から不正な設定を受信しました。");
            Preedit.SelectedIndex = numbers[0];
            Punctuation.SelectedIndex = numbers[1];
            History.SelectedIndex = numbers[2];
            HistorySuggest.IsChecked = numbers[3] == 1;
            DictionarySuggest.IsChecked = numbers[4] == 1;
            RealtimeConversion.IsChecked = numbers[5] == 1;
            ModeIndicator.IsChecked = numbers[6] == 1;
            SettingsPanel.IsEnabled = true;
            Preedit.SelectionChanged += OnSettingChanged;
            Punctuation.SelectionChanged += OnSettingChanged;
            History.SelectionChanged += OnSettingChanged;
            foreach (CheckBox box in new[] { HistorySuggest, DictionarySuggest, RealtimeConversion, ModeIndicator })
            { box.Checked += OnSettingToggled; box.Unchecked += OnSettingToggled; }
            _ready = true;
            _window?.SetStatus("設定を読み込みました");
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception or FormatException or OverflowException)
        {
            _window?.SetStatus($"設定を読み込めません: {ex.Message}");
        }
        finally { AdvancedButton.IsEnabled = true; }
    }
    void Backdrop_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_window is null || Backdrop.SelectedIndex < 0) return;
        try { _window.SaveBackdrop(Backdrop.SelectedIndex == 1); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        { _window.SetStatus($"背景設定を保存できません: {ex.Message}"); }
    }

    void OnSettingChanged(object sender, SelectionChangedEventArgs e) { if (_ready) Save_Click(sender, e); }
    void OnSettingToggled(object sender, RoutedEventArgs e) { if (_ready) Save_Click(sender, e); }

    void Advanced_Click(object sender, RoutedEventArgs e)
    {
        Frame.Navigate(typeof(AdvancedPage), _window);
    }

    async void Save_Click(object sender, RoutedEventArgs e)
    {
        TaskCompletionSource<bool> completion = new();
        _saving = completion.Task;
        bool success = false;
        SettingsPanel.IsEnabled = false;
        AdvancedButton.IsEnabled = false;
        try
        {
            await RunBridgeAsync("set", Preedit.SelectedIndex.ToString(), Punctuation.SelectedIndex.ToString(), History.SelectedIndex.ToString(),
                HistorySuggest.IsChecked == true ? "1" : "0", DictionarySuggest.IsChecked == true ? "1" : "0",
                RealtimeConversion.IsChecked == true ? "1" : "0", ModeIndicator.IsChecked == true ? "1" : "0");
            _window?.SetStatus("設定を保存しました。一部の設定は新しく開いたアプリから有効になります。");
            success = true;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            _window?.SetStatus($"設定を保存できません: {ex.Message}");
        }
        finally { SettingsPanel.IsEnabled = true; AdvancedButton.IsEnabled = true; completion.SetResult(success); }
    }
}

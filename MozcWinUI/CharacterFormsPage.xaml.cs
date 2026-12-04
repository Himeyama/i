using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace MozcWinUI;

public sealed partial class CharacterFormsPage : Page
{
    readonly List<(ComboBox Preedit, ComboBox Conversion)> _rows = [];
    MainWindow? _window;
    Task<bool> _saving = Task.FromResult(true);
    public CharacterFormsPage() => InitializeComponent();

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _window = e.Parameter as MainWindow;
        if (_window is not null) _window.BeforeClose = () => _saving.IsCompleted ? Task.FromResult(true) : _saving;
        try
        {
            string output = await MainPage.RunBridgeAsync("get-forms");
            foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                string[] fields = line.Split('\t');
                if (fields.Length != 3 || !int.TryParse(fields[1], out int preedit) || !int.TryParse(fields[2], out int conversion) || preedit is < 0 or > 2 || conversion is < 0 or > 2)
                    throw new InvalidDataException("文字種設定の形式が不正です。");
                string label = fields[0] switch { "ア" => "カタカナ", "0" => "数字", "A" => "英字", _ => fields[0] };
                TextBlock title = new() { Text = label, FontSize = 16 };
                ComboBox input = CreateChoice("入力中", preedit);
                ComboBox result = CreateChoice("変換後", conversion);
                if (fields[0] == "ア") input.IsEnabled = false;
                StackPanel row = new() { Spacing = 6 };
                row.Children.Add(title); row.Children.Add(input); row.Children.Add(result);
                Rows.Children.Add(row);
                _rows.Add((input, result));
            }
            if (_rows.Count == 0) throw new InvalidDataException("文字種設定がありません。");
            foreach ((ComboBox preedit, ComboBox conversion) in _rows)
            { preedit.SelectionChanged += OnSettingChanged; conversion.SelectionChanged += OnSettingChanged; }
            Panel.IsEnabled = true;
            _window?.SetStatus("文字種設定を読み込みました");
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        { _window?.SetStatus($"文字種設定を読み込めません: {ex.Message}"); }
    }

    void OnSettingChanged(object sender, SelectionChangedEventArgs e) => Save_Click(sender, e);

    static ComboBox CreateChoice(string header, int value)
    {
        ComboBox combo = new() { Header = header, HorizontalAlignment = HorizontalAlignment.Stretch };
        combo.Items.Add("半角"); combo.Items.Add("全角"); combo.Items.Add("前回の設定を使う");
        combo.SelectedIndex = value;
        return combo;
    }

    async void Save_Click(object sender, RoutedEventArgs e)
    {
        TaskCompletionSource<bool> completion = new();
        _saving = completion.Task;
        bool success = false;
        Panel.IsEnabled = BackButton.IsEnabled = false;
        try
        {
            List<string> args = ["set-forms"];
            foreach ((ComboBox preedit, ComboBox conversion) in _rows)
            { args.Add(preedit.SelectedIndex.ToString()); args.Add(conversion.SelectedIndex.ToString()); }
            await MainPage.RunBridgeAsync(args.ToArray());
            _window?.SetStatus("文字種設定を保存しました");
            success = true;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        { _window?.SetStatus($"文字種設定を保存できません: {ex.Message}"); }
        finally { Panel.IsEnabled = BackButton.IsEnabled = true; completion.SetResult(success); }
    }

    void Back_Click(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(AdvancedPage), _window);
}

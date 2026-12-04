using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Xaml.Media.Animation;

namespace MozcWinUI;

public sealed partial class AdvancedPage : Page
{
    readonly List<Control> _controls = [];
    readonly List<StackPanel> _sections = [];
    StackPanel _section = null!;
    bool _ready;
    int _selectedCategory = -1;
    Task<bool> _saving = Task.FromResult(true);
    MainWindow? _window;

    public AdvancedPage()
    {
        InitializeComponent();
        Heading("一般");
        Choice("記号", "「」・", "［］／", "「」／", "［］・");
        Choice("スペースの入力", "入力モードに従う", "全角", "半角");
        Choice("候補選択ショートカット", "なし", "1 ～ 9", "A ～ L");
        Choice("テンキーからの入力", "入力モードに従う", "全角", "半角", "直接入力");
        Choice("キー設定", "既定", "カスタム", "ATOK", "MS-IME", "ことえり", "モバイル", "ChromeOS");
        Check("キー操作でローマ字入力・かな入力を切り替える");
        Heading("辞書と変換");
        Check("単漢字変換"); Check("記号変換"); Check("顔文字変換"); Check("日付・時刻変換");
        Check("絵文字変換"); Check("数値変換"); Check("計算機能"); Check("カタカナ英語変換");
        Check("郵便番号変換"); Check("スペル補正"); Check("同音異義語の用例を表示");
        Heading("入力補助");
        Check("英数字入力時に半角へ自動切り替え"); Check("句読点などで自動変換");
        TextBlock triggerLabel = new() { Text = "自動変換する文字" };
        _section.Children.Add(triggerLabel);
        StackPanel triggers = new() { Orientation = Orientation.Horizontal, Spacing = 16 };
        foreach (string label in new[] { "。", "、", "？", "！" }) triggers.Children.Add(new CheckBox { Content = label });
        _section.Children.Add(triggers);
        _controls.Add(triggers.Children[0] as Control ?? throw new InvalidOperationException());
        _triggers = triggers;
        Choice("Shift キーによる入力モード切り替え", "無効", "英数", "カタカナ");
        Heading("サジェスト");
        Choice("サジェストの最大候補数", "1", "2", "3", "4", "5", "6", "7", "8", "9");
        Heading("プライバシーとその他");
        Check("プレゼンテーションモード（サジェストを一時停止）");
        Check("シークレットモード（学習と履歴を一時停止）");
        Check("起動時に既定の IME を確認する");
        Heading("その他の編集");
        Button forms = new() { Content = "文字種の設定" };
        forms.Click += (_, _) => Frame.Navigate(typeof(CharacterFormsPage), _window);
        _section.Children.Add(forms);
        Button keymap = new() { Content = "キー割り当ての編集" };
        keymap.Click += (_, _) => Frame.Navigate(typeof(TableEditorPage), new TableEditorRequest(_window, true));
        _section.Children.Add(keymap);
        Button roman = new() { Content = "ローマ字テーブルの編集" };
        roman.Click += (_, _) => Frame.Navigate(typeof(TableEditorPage), new TableEditorRequest(_window, false));
        _section.Children.Add(roman);
        Button dictionary = new() { Content = "辞書ツール" };
        dictionary.Click += (_, _) => Frame.Navigate(typeof(DictionaryPage), new DictionaryRequest(_window, false, true));
        _section.Children.Add(dictionary);
        TextBlock legacyNote = new() { Text = "一部の管理機能は従来の詳細設定で開きます。", TextWrapping = TextWrapping.Wrap };
        _section.Children.Add(legacyNote);
        Button legacy = new() { Content = "従来の詳細設定を開く" };
        legacy.Click += OpenLegacy_Click;
        _section.Children.Add(legacy);
        Categories.SelectedItem = Categories.Items[0];
    }

    readonly StackPanel _triggers;

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _window = e.Parameter as MainWindow;
        if (_window is not null) _window.BeforeClose = () => _saving.IsCompleted ? Task.FromResult(true) : _saving;
        await ReloadAsync();
    }

    void Heading(string text)
    {
        _section = new StackPanel { Spacing = 10, Visibility = Visibility.Collapsed };
        _sections.Add(_section);
        Settings.Children.Add(_section);
        Categories.Items.Add(new SelectorBarItem { Text = text });
    }

    void Categories_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        int selected = sender.Items.IndexOf(sender.SelectedItem);
        for (int i = 0; i < _sections.Count; ++i) _sections[i].Visibility = i == selected ? Visibility.Visible : Visibility.Collapsed;
        SettingsPanel.ChangeView(null, 0, null);
        if (selected >= 0 && _selectedCategory >= 0 && selected != _selectedCategory && new Windows.UI.ViewManagement.UISettings().AnimationsEnabled)
        {
            DoubleAnimation fade = new() { From = 0, To = 1, Duration = new Duration(TimeSpan.FromMilliseconds(180)) };
            Storyboard.SetTarget(fade, _sections[selected]);
            Storyboard.SetTargetProperty(fade, "Opacity");
            Storyboard animation = new();
            animation.Children.Add(fade);
            animation.Begin();
        }
        _selectedCategory = selected;
    }

    void Choice(string label, params string[] choices)
    {
        ComboBox combo = new() { Header = label, HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (string choice in choices) combo.Items.Add(choice);
        _section.Children.Add(combo);
        _controls.Add(combo);
    }

    void Check(string label)
    {
        CheckBox check = new() { Content = label };
        _section.Children.Add(check);
        _controls.Add(check);
    }

    async Task ReloadAsync()
    {
        SettingsPanel.IsEnabled = BackButton.IsEnabled = false;
        try
        {
            string[] parts = (await MainPage.RunBridgeAsync("get-advanced")).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != _controls.Count) throw new InvalidDataException("詳細設定の形式が不正です。");
            int[] values = Array.ConvertAll(parts, int.Parse);
            for (int i = 0; i < values.Length; ++i)
            {
                if (i == 19)
                {
                    int[] flags = [1, 2, 4, 8];
                    for (int j = 0; j < flags.Length; ++j) ((CheckBox)_triggers.Children[j]).IsChecked = (values[i] & flags[j]) != 0;
                }
                else if (_controls[i] is ComboBox combo)
                {
                    int index = values[i] + (i == 4 ? 1 : i == 21 ? -1 : 0);
                    if (index < 0 || index >= combo.Items.Count) throw new InvalidDataException("対応していない設定値があります。");
                    combo.SelectedIndex = index;
                }
                else if (_controls[i] is CheckBox check) check.IsChecked = values[i] != 0;
            }
            foreach (Control control in _controls)
            {
                if (control is ComboBox combo) combo.SelectionChanged += OnSettingChanged;
                else if (control is CheckBox check && control != _controls[19]) { check.Checked += OnSettingToggled; check.Unchecked += OnSettingToggled; }
            }
            foreach (CheckBox check in _triggers.Children) { check.Checked += OnSettingToggled; check.Unchecked += OnSettingToggled; }
            _ready = true;
            SettingsPanel.IsEnabled = true;
            _window?.SetStatus("詳細設定を読み込みました");
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception or FormatException or OverflowException)
        { _window?.SetStatus($"詳細設定を読み込めません: {ex.Message}"); }
        finally { BackButton.IsEnabled = true; }
    }

    void OnSettingChanged(object sender, SelectionChangedEventArgs e) { if (_ready) Save_Click(sender, e); }
    void OnSettingToggled(object sender, RoutedEventArgs e) { if (_ready) Save_Click(sender, e); }

    async void Save_Click(object sender, RoutedEventArgs e)
    {
        TaskCompletionSource<bool> completion = new();
        _saving = completion.Task;
        bool success = false;
        SettingsPanel.IsEnabled = BackButton.IsEnabled = Categories.IsEnabled = false;
        try
        {
            List<string> args = ["set-advanced"];
            for (int i = 0; i < _controls.Count; ++i)
            {
                int value = i == 19 ? Enumerable.Range(0, 4).Sum(j => ((CheckBox)_triggers.Children[j]).IsChecked == true ? 1 << j : 0)
                    : _controls[i] is ComboBox combo ? combo.SelectedIndex + (i == 4 ? -1 : i == 21 ? 1 : 0)
                    : ((CheckBox)_controls[i]).IsChecked == true ? 1 : 0;
                args.Add(value.ToString());
            }
            await MainPage.RunBridgeAsync(args.ToArray());
            _window?.SetStatus("詳細設定を保存しました");
            success = true;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        { _window?.SetStatus($"詳細設定を保存できません: {ex.Message}"); }
        finally { SettingsPanel.IsEnabled = BackButton.IsEnabled = Categories.IsEnabled = true; completion.SetResult(success); }
    }

    void Back_Click(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(MainPage), _window);

    void OpenLegacy_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "mozc_tool.exe"));
            ProcessStartInfo start = new(path) { UseShellExecute = false };
            start.ArgumentList.Add("--mode=config_dialog_legacy");
            Process.Start(start);
            _window?.SetStatus("従来の詳細設定を開きました。");
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        { _window?.SetStatus($"従来の詳細設定を開けません: {ex.Message}"); }
    }
}

using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace MozcWinUI;

internal sealed record TableEditorRequest(MainWindow? Window, bool IsKeymap);

public sealed partial class TableEditorPage : Page
{
    TableEditorRequest? _request;
    readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(900) };
    bool _dirty;
    Task<bool>? _saving;
    public TableEditorPage()
    {
        InitializeComponent();
        _saveTimer.Tick += OnSaveTimer;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _request = e.Parameter as TableEditorRequest;
        if (_request is null) return;
        if (_request.Window is not null) _request.Window.BeforeClose = FlushAsync;
        TitleText.Text = _request.IsKeymap ? "キー割り当て" : "ローマ字テーブル";
        HelpText.Text = _request.IsKeymap ? "各行を「入力状態、キー、操作」の順にタブで区切ります。変更は自動保存され、カスタム設定になります。" : "各行を「入力、出力、次の入力」の順にタブで区切ります。変更は自動保存されます。";
        try
        {
            TableText.Text = await MainPage.RunBridgeAsync(_request.IsKeymap ? "get-keymap" : "get-roman");
            TableText.TextChanged += OnTextChanged;
            TableText.IsEnabled = true;
            _request.Window?.SetStatus("設定表を読み込みました");
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        { _request.Window?.SetStatus($"設定表を読み込めません: {ex.Message}"); }
    }

    void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        _dirty = true;
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    async void OnSaveTimer(object? sender, object e)
    {
        _saveTimer.Stop();
        _saving = SaveAsync();
        await _saving;
        _saving = null;
    }

    async Task<bool> FlushAsync()
    {
        _saveTimer.Stop();
        if (_saving is not null) return await _saving;
        return await SaveAsync();
    }

    async Task<bool> SaveAsync()
    {
        if (_request is null || !_dirty) return true;
        TableText.IsEnabled = BackButton.IsEnabled = false;
        try
        {
            await MainPage.SaveTableAsync(_request.IsKeymap ? "set-keymap" : "set-roman", TableText.Text);
            _dirty = false;
            _request.Window?.SetStatus("設定表を保存しました。キー設定は新しく開いたアプリから有効になります。");
            return true;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        { _request.Window?.SetStatus($"設定表を保存できません: {ex.Message}"); return false; }
        finally { TableText.IsEnabled = BackButton.IsEnabled = true; }
    }

    async void Back_Click(object sender, RoutedEventArgs e)
    {
        if (await FlushAsync())
        {
            if (_request?.Window is not null) _request.Window.BeforeClose = null;
            Frame.Navigate(typeof(AdvancedPage), _request?.Window);
        }
    }
    void InsertTab_Click(object sender, RoutedEventArgs e)
    {
        int position = TableText.SelectionStart;
        TableText.SelectedText = "\t";
        TableText.Select(position + 1, 0);
        TableText.Focus(FocusState.Programmatic);
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace MozcWinUI;

internal sealed record DictionaryRequest(MainWindow? Window, bool Register, bool CanGoBack = false);
internal sealed record DictionaryEntry(string Dictionary, int Index, string Reading, string Word, int Pos, string Comment, string Token)
{
    public override string ToString() => $"{Reading}　{Word}";
}

public sealed partial class DictionaryPage : Page
{
    static readonly string[] PosNames = ["品詞なし", "名詞", "短縮よみ", "サジェストのみ", "固有名詞", "人名", "姓", "名", "組織", "地名", "名詞サ変", "名詞形動", "数", "アルファベット", "記号", "顔文字", "副詞", "連体詞", "接続詞", "感動詞", "接頭語", "助数詞", "接尾一般", "接尾人名", "接尾地名", "動詞ワ行五段", "動詞カ行五段", "動詞サ行五段", "動詞タ行五段", "動詞ナ行五段", "動詞マ行五段", "動詞ラ行五段", "動詞ガ行五段", "動詞バ行五段", "動詞ハ行四段", "動詞一段", "動詞カ変", "動詞サ変", "動詞ザ変", "動詞ラ変", "形容詞", "終助詞", "句読点", "独立語", "抑制単語"];
    readonly List<DictionaryEntry> _entries = [];
    DictionaryRequest? _request;
    bool _loading;

    public DictionaryPage()
    {
        InitializeComponent();
        foreach (string name in PosNames) PartOfSpeech.Items.Add(name);
        PartOfSpeech.SelectedIndex = 1;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _request = e.Parameter as DictionaryRequest;
        TitleText.Text = _request?.Register == true ? "単語登録" : "辞書ツール";
        BackButton.Visibility = _request?.CanGoBack == true ? Visibility.Visible : Visibility.Collapsed;
        await LoadAsync(null);
    }

    static string Encode(string text) => text.Length == 0 ? "-" : Convert.ToHexString(Encoding.UTF8.GetBytes(text));
    static string Decode(string text) => text == "-" ? "" : new UTF8Encoding(false, true).GetString(Convert.FromHexString(text));

    async Task LoadAsync(string? selected)
    {
        _loading = true;
        ContentPanel.IsEnabled = false;
        try
        {
            string output = await MainPage.RunBridgeAsync("dictionary-list");
            List<string> names = [];
            _entries.Clear();
            foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                string[] fields = line.Split(' ');
                if (fields.Length == 2 && fields[0] == "D") names.Add(Decode(fields[1]));
                else if (fields.Length == 8 && fields[0] == "E")
                    _entries.Add(new DictionaryEntry(Decode(fields[1]), int.Parse(fields[2]), Decode(fields[3]), Decode(fields[4]), int.Parse(fields[5]), Decode(fields[6]), fields[7]));
                else throw new InvalidDataException("辞書データの形式が不正です。");
            }
            DictionaryChoice.Items.Clear();
            foreach (string name in names) DictionaryChoice.Items.Add(name);
            DictionaryChoice.SelectedIndex = selected is not null && names.Contains(selected) ? names.IndexOf(selected) : names.Count > 0 ? 0 : -1;
            UpdateEntries();
            ContentPanel.IsEnabled = true;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception or FormatException or OverflowException)
        { _request?.Window?.SetStatus($"辞書を読み込めません: {ex.Message}"); }
        finally { _loading = false; }
    }

    string? SelectedDictionary => DictionaryChoice.SelectedItem as string;
    void Dictionary_Changed(object sender, SelectionChangedEventArgs e) { if (!_loading) UpdateEntries(); }
    void UpdateEntries()
    {
        Entries.Items.Clear();
        foreach (DictionaryEntry entry in _entries.Where(item => item.Dictionary == SelectedDictionary)) Entries.Items.Add(entry);
    }
    void Entry_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (Entries.SelectedItem is not DictionaryEntry entry) return;
        Reading.Text = entry.Reading; Word.Text = entry.Word; Comment.Text = entry.Comment;
        PartOfSpeech.SelectedIndex = entry.Pos >= 0 && entry.Pos < PosNames.Length ? entry.Pos : 0;
    }

    async Task<string?> AskNameAsync(string title, string value = "")
    {
        TextBox field = new() { Text = value, Header = "辞書名" };
        ContentDialog dialog = new() { XamlRoot = XamlRoot, Title = title, Content = field, PrimaryButtonText = "決定", CloseButtonText = "キャンセル", DefaultButton = ContentDialogButton.Primary };
        return await dialog.ShowAsync() == ContentDialogResult.Primary ? field.Text : null;
    }
    async Task<bool> ConfirmAsync(string title, string message)
    {
        ContentDialog dialog = new() { XamlRoot = XamlRoot, Title = title, Content = message, PrimaryButtonText = "削除", CloseButtonText = "キャンセル", DefaultButton = ContentDialogButton.Close };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }
    async Task ApplyAsync(string select, params string[] args)
    {
        ContentPanel.IsEnabled = false;
        try
        {
            await MainPage.RunBridgeAsync(args);
            await LoadAsync(select);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            _request?.Window?.SetStatus($"辞書を更新できません: {ex.Message}");
            ContentPanel.IsEnabled = true;
        }
    }

    async void Create_Click(object sender, RoutedEventArgs e)
    {
        string? name = await AskNameAsync("辞書を作成");
        if (!string.IsNullOrWhiteSpace(name)) await ApplyAsync(name, "dictionary-create", Encode(name));
    }
    async void Rename_Click(object sender, RoutedEventArgs e)
    {
        string? old = SelectedDictionary;
        if (old is null) return;
        string? name = await AskNameAsync("辞書名を変更", old);
        if (!string.IsNullOrWhiteSpace(name) && name != old) await ApplyAsync(name, "dictionary-rename", Encode(old), Encode(name));
    }
    async void DeleteDictionary_Click(object sender, RoutedEventArgs e)
    {
        string? name = SelectedDictionary;
        if (name is not null && await ConfirmAsync("辞書を削除", $"「{name}」と登録された単語を削除しますか？")) await ApplyAsync("", "dictionary-delete", Encode(name));
    }
    string[] EntryValues() => [Encode(Reading.Text), Encode(Word.Text), PartOfSpeech.SelectedIndex.ToString(), Encode(Comment.Text)];
    async void Add_Click(object sender, RoutedEventArgs e)
    {
        string? name = SelectedDictionary;
        if (name is null) { _request?.Window?.SetStatus("辞書を作成してください。単語を登録できません。"); return; }
        await ApplyAsync(name, new[] { "dictionary-add", Encode(name) }.Concat(EntryValues()).ToArray());
    }
    async void Update_Click(object sender, RoutedEventArgs e)
    {
        if (Entries.SelectedItem is not DictionaryEntry entry) return;
        await ApplyAsync(entry.Dictionary, new[] { "dictionary-edit", Encode(entry.Dictionary), entry.Index.ToString(), entry.Token }.Concat(EntryValues()).ToArray());
    }
    async void DeleteEntry_Click(object sender, RoutedEventArgs e)
    {
        if (Entries.SelectedItem is DictionaryEntry entry && await ConfirmAsync("単語を削除", $"「{entry.Word}」を削除しますか？"))
            await ApplyAsync(entry.Dictionary, "dictionary-remove", Encode(entry.Dictionary), entry.Index.ToString(), entry.Token);
    }
    void Back_Click(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(AdvancedPage), _request?.Window);
}

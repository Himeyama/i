using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.Win32;
using Windows.Graphics;
using WinRT.Interop;

namespace MozcWinUI;

public sealed partial class MainWindow : Window
{
    public MainWindow(string mode = "settings")
    {
        InitializeComponent();
        if (AppWindowTitleBar.IsCustomizationSupported())
        {
            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBar);
        }
        else
        {
            AppTitleBar.Visibility = Visibility.Collapsed;
        }
        string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
        if (File.Exists(iconPath)) AppWindow.SetIcon(iconPath);
        ApplyBackdrop(ReadBackdrop());
        SetInitialWindowSize();
        RootFrame.Navigate(mode == "about" ? typeof(AboutPage) : mode is "dictionary" or "register" ? typeof(DictionaryPage) : typeof(MainPage),
            mode is "dictionary" or "register" ? new DictionaryRequest(this, mode == "register") : this);
        AppWindow.Closing += OnClosing;
    }

    internal static bool ReadBackdrop()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Software\MozcWinUI");
        return key?.GetValue("Acrylic") is int value && value == 1;
    }

    internal void ApplyBackdrop(bool acrylic)
    {
        SystemBackdrop = acrylic ? new DesktopAcrylicBackdrop() : new MicaBackdrop();
    }

    internal void SaveBackdrop(bool acrylic)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\MozcWinUI");
        key.SetValue("Acrylic", acrylic ? 1 : 0, RegistryValueKind.DWord);
        ApplyBackdrop(acrylic);
    }

    internal Func<Task<bool>>? BeforeClose { get; set; }
    bool _closing;

    async void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_closing || BeforeClose is null) return;
        args.Cancel = true;
        if (await BeforeClose())
        {
            _closing = true;
            Close();
        }
    }

    public void SetStatus(string message)
    {
        if (message.Contains("できません") || message.Contains("読み込めません") || message.Contains("開けません"))
        {
            ErrorBar.Message = message;
            ErrorBar.IsOpen = true;
        }
        else ErrorBar.IsOpen = false;
    }

    void SetInitialWindowSize()
    {
        IntPtr handle = WindowNative.GetWindowHandle(this);
        uint dpi = GetDpiForWindow(handle);
        double scale = dpi > 0 ? dpi / 96.0 : 1;
        int width = (int)Math.Round(960 * scale);
        int height = (int)Math.Round(640 * scale);
        DisplayArea? display = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest);
        if (display is null)
        {
            AppWindow.Resize(new SizeInt32(width, height));
            return;
        }
        RectInt32 area = display.WorkArea;
        width = Math.Min(width, area.Width);
        height = Math.Min(height, area.Height);
        AppWindow.MoveAndResize(new RectInt32(area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2, width, height));
    }

    [DllImport("user32.dll")]
    static extern uint GetDpiForWindow(IntPtr handle);
}

using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;
using Windows.Foundation;
using Windows.Foundation.Collections;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Xaml.Shapes;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace MozcWinUI;

/// <summary>
/// Provides application-specific behavior to supplement the default Application class.
/// </summary>
public partial class App : Application
{
    private Window? _window;
    
    /// <summary>
    /// Initializes the singleton application object.  This is the first line of authored code
    /// executed, and as such is the logical equivalent of main() or WinMain().
    /// </summary>
    public App()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Invoked when the application is launched.
    /// </summary>
    /// <param name="args">Details about the launch request and process.</param>
    protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        string[] commandLine = System.Environment.GetCommandLineArgs();
        if (System.Array.IndexOf(commandLine, "--candidate-host") >= 0)
        {
            CandidatePopup host = new();
            _window = host;
            host.PrepareHost();
            return;
        }
        if (System.Array.IndexOf(commandLine, "--candidate-preview") >= 0)
        {
            CandidatePanel panel = new();
            panel.ShowCandidates(
                [new CandidateRow(0, "あいうえお", "1", "", true),
                 new CandidateRow(1, "アイウエオ", "2", "", false)]);
            Window preview = new() { Title = "候補デザイン プレビュー", Content = panel };
            preview.AppWindow.Resize(new Windows.Graphics.SizeInt32(320, 100));
            _window = preview;
            preview.Activate();
            return;
        }
        string mode = System.Array.IndexOf(commandLine, "--about") >= 0 ? "about"
            : System.Array.IndexOf(commandLine, "--dictionary") >= 0 ? "dictionary"
            : System.Array.IndexOf(commandLine, "--register") >= 0 ? "register" : "settings";
        _window = new MainWindow(mode);
        _window.Activate();
    }
}

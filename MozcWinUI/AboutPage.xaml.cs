using System;
using System.Diagnostics;
using System.IO;
using Microsoft.UI.Xaml.Controls;

namespace MozcWinUI;

public sealed partial class AboutPage : Page
{
    public AboutPage()
    {
        InitializeComponent();
        string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "mozc_tool.exe"));
        string? version = File.Exists(path) ? FileVersionInfo.GetVersionInfo(path).FileVersion : null;
        VersionText.Text = string.IsNullOrWhiteSpace(version) ? "Mozc" : $"Mozc {version}";
    }
}

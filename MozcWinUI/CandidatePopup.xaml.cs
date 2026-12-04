using System.Collections.Generic;
using System;
using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Windows.Graphics;
using WinRT;
using WinRT.Interop;

namespace MozcWinUI;

public sealed partial class CandidatePopup : Window
{
    readonly IntPtr _handle;
    readonly SubclassProcedure _subclass;
    uint _receiver;
    int _generation;
    bool? _acrylic;
    MicaController? _micaController;
    DesktopAcrylicController? _acrylicController;
    SystemBackdropConfiguration? _backdropConfiguration;

    public CandidatePopup()
    {
        InitializeComponent();
        OverlappedPresenter presenter = OverlappedPresenter.CreateForContextMenu();
        presenter.SetBorderAndTitleBar(false, false);
        AppWindow.SetPresenter(presenter);
        presenter.IsAlwaysOnTop = true;
        AppWindow.IsShownInSwitchers = false;
        _handle = WindowNative.GetWindowHandle(this);
        nint style = GetWindowLongPtr(_handle, -20);
        SetWindowLongPtr(_handle, -20, style | 0x08000080);
        _subclass = WindowProcedure;
        if (!SetWindowSubclass(_handle, _subclass, 1, 0))
            throw new InvalidOperationException("候補ウィンドウを初期化できません。");
        Panel.CandidateSelected += OnCandidateSelected;
        Panel.CandidateHighlighted += OnCandidateHighlighted;
        Panel.ActualThemeChanged += (_, _) => UpdateBackdropTheme();
        Closed += (_, _) => { _micaController?.Dispose(); _acrylicController?.Dispose(); RemoveWindowSubclass(_handle, _subclass, 1); };
    }

    internal void ShowCandidates(IReadOnlyList<CandidateRow> candidates, RectInt32 bounds, int total = 0, int focused = -1, string usageTitle = "", string usageDescription = "")
    {
        bool acrylic = MainWindow.ReadBackdrop();
        if (_acrylic != acrylic)
        {
            _micaController?.Dispose();
            _acrylicController?.Dispose();
            _micaController = null;
            _acrylicController = null;
            _backdropConfiguration = null;
            SystemBackdrop = null;
            if ((acrylic && DesktopAcrylicController.IsSupported()) || (!acrylic && MicaController.IsSupported()))
            {
                // This popup never takes keyboard focus, but belongs visually to
                // the active input session. Keep its material in the active state.
                _backdropConfiguration = new SystemBackdropConfiguration { IsInputActive = true };
                UpdateBackdropTheme();
                if (acrylic)
                {
                    _acrylicController = new DesktopAcrylicController();
                    _acrylicController.AddSystemBackdropTarget(this.As<ICompositionSupportsSystemBackdrop>());
                    _acrylicController.SetSystemBackdropConfiguration(_backdropConfiguration);
                }
                else
                {
                    _micaController = new MicaController();
                    _micaController.AddSystemBackdropTarget(this.As<ICompositionSupportsSystemBackdrop>());
                    _micaController.SetSystemBackdropConfiguration(_backdropConfiguration);
                }
            }
            else
                SystemBackdrop = acrylic ? new DesktopAcrylicBackdrop() : new MicaBackdrop();
            _acrylic = acrylic;
        }
        int generation = ++_generation;
        Panel.ShowCandidates(candidates, total, focused);
        Panel.ShowUsage(usageTitle, usageDescription);
        AppWindow.MoveAndResize(bounds);
        AppWindow.Show(false);
        // Showing a WinUI window can reset its topmost state. Restore it
        // without activating the candidate window or changing its bounds.
        if (!SetWindowPos(_handle, new IntPtr(-1), 0, 0, 0, 0, 0x0053))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_generation == generation && AppWindow.IsVisible)
                SetWindowPos(_handle, new IntPtr(-1), 0, 0, 0, 0, 0x0053);
        });
    }

    internal void SetReceiver(uint receiver) => _receiver = receiver;

    void UpdateBackdropTheme()
    {
        if (_backdropConfiguration is null) return;
        _backdropConfiguration.Theme = Panel.ActualTheme switch
        {
            ElementTheme.Dark => SystemBackdropTheme.Dark,
            ElementTheme.Light => SystemBackdropTheme.Light,
            _ => SystemBackdropTheme.Default
        };
    }

    internal void PrepareHost()
    {
        AppWindow.MoveAndResize(new RectInt32(-32000, -32000, 1, 1));
        AppWindow.Show(false);
        AppWindow.Hide();
    }

    void OnCandidateSelected(int id)
    {
        if (_receiver == 0) return;
        uint message = RegisterWindowMessage("mozc.renderer.message");
        if (message != 0) PostMessage((nint)(nuint)_receiver, message, 3, id);
    }

    void OnCandidateHighlighted(int id)
    {
        if (_receiver == 0) return;
        uint message = RegisterWindowMessage("mozc.renderer.message");
        if (message != 0) PostMessage((nint)(nuint)_receiver, message, 4, id);
    }

    nint WindowProcedure(nint window, uint message, nuint wParam, nint lParam, nuint subclassId, nuint reference)
    {
        const uint copyData = 0x004a;
        const uint hideMessage = 0x8301;
        const uint readyMessage = 0x8302;
        const uint mouseActivate = 0x0021;
        if (message == mouseActivate) return 3;
        if (message == readyMessage) return 1;
        if (message == hideMessage) { ++_generation; AppWindow.Hide(); return 0; }
        if (message == copyData)
        {
            try
            {
                CopyData data = Marshal.PtrToStructure<CopyData>(lParam);
                if (data.Tag != 0x4d5a4331 || data.Size is < 24 or > 1048576) return 0;
                byte[] bytes = new byte[data.Size];
                Marshal.Copy(data.Data, bytes, 0, bytes.Length);
                CandidateMessage parsed = CandidateMessage.Parse(bytes);
                SetReceiver(parsed.Receiver);
                ShowCandidates(parsed.Rows, parsed.Bounds, parsed.Total, parsed.Focused, parsed.UsageTitle, parsed.UsageDescription);
                return 1;
            }
            catch (Exception)
            {
                return 0;
            }
        }
        return DefSubclassProc(window, message, wParam, lParam);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct CopyData { public nuint Tag; public int Size; public nint Data; }
    delegate nint SubclassProcedure(nint window, uint message, nuint wParam, nint lParam, nuint id, nuint reference);
    [DllImport("comctl32.dll", SetLastError = true)] static extern bool SetWindowSubclass(nint window, SubclassProcedure callback, nuint id, nuint reference);
    [DllImport("comctl32.dll")] static extern bool RemoveWindowSubclass(nint window, SubclassProcedure callback, nuint id);
    [DllImport("comctl32.dll")] static extern nint DefSubclassProc(nint window, uint message, nuint wParam, nint lParam);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern nint GetWindowLongPtr(nint window, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern nint SetWindowLongPtr(nint window, int index, nint value);
    [DllImport("user32.dll", SetLastError = true)] static extern bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll")] static extern bool PostMessage(nint window, uint message, nuint wParam, nint lParam);
}

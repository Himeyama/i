"""Exercise the candidate-host protocol without changing the installed IME."""
import ctypes
from ctypes import wintypes
import pathlib
import os
import struct
import subprocess
import sys
import time

app = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else pathlib.Path(__file__).resolve().parents[1] / (
    "bin/x64/Debug/net8.0-windows10.0.26100.0/win-x64/MozcWinUI.exe"
)
user = ctypes.WinDLL("user32", use_last_error=True)
user.GetForegroundWindow.restype = wintypes.HWND
user.GetWindowThreadProcessId.argtypes = [wintypes.HWND, ctypes.POINTER(wintypes.DWORD)]
user.GetWindowTextW.argtypes = [wintypes.HWND, wintypes.LPWSTR, ctypes.c_int]
user.IsWindowVisible.argtypes = [wintypes.HWND]
user.GetWindowLongPtrW.argtypes = [wintypes.HWND, ctypes.c_int]
user.GetWindowLongPtrW.restype = ctypes.c_ssize_t
user.SendMessageTimeoutW.argtypes = [
    wintypes.HWND, wintypes.UINT, wintypes.WPARAM, wintypes.LPARAM,
    wintypes.UINT, wintypes.UINT, ctypes.POINTER(ctypes.c_size_t),
]
user.SendMessageTimeoutW.restype = wintypes.LPARAM
user.PostMessageW.argtypes = [wintypes.HWND, wintypes.UINT, wintypes.WPARAM, wintypes.LPARAM]
user.CreateWindowExW.argtypes = [
    wintypes.DWORD, wintypes.LPCWSTR, wintypes.LPCWSTR, wintypes.DWORD,
    ctypes.c_int, ctypes.c_int, ctypes.c_int, ctypes.c_int,
    wintypes.HWND, wintypes.HMENU, wintypes.HINSTANCE, ctypes.c_void_p,
]
user.CreateWindowExW.restype = wintypes.HWND
user.SetWindowPos.argtypes = [wintypes.HWND, wintypes.HWND, ctypes.c_int, ctypes.c_int, ctypes.c_int, ctypes.c_int, wintypes.UINT]
user.GetWindow.argtypes = [wintypes.HWND, wintypes.UINT]
user.GetWindow.restype = wintypes.HWND
user.DestroyWindow.argtypes = [wintypes.HWND]
callback_type = ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)


class CopyData(ctypes.Structure):
    _fields_ = [("tag", ctypes.c_size_t), ("size", wintypes.DWORD), ("data", ctypes.c_void_p)]


def text(value):
    encoded = value.encode("utf-8")
    return struct.pack("<i", len(encoded)) + encoded


def find_window(pid):
    found = []

    @callback_type
    def visit(hwnd, _):
        process = wintypes.DWORD()
        user.GetWindowThreadProcessId(hwnd, ctypes.byref(process))
        if process.value == pid:
            title = ctypes.create_unicode_buffer(128)
            user.GetWindowTextW(hwnd, title, len(title))
            found.append((hwnd, title.value))
        return True

    user.EnumWindows(visit, 0)
    matches = [hwnd for hwnd, title in found if title == "Mozc WinUI Candidate Host"]
    return matches[0] if len(matches) == 1 else None


foreground = user.GetForegroundWindow()
probe = user.CreateWindowExW(0x08000080, "STATIC", "Mozc candidate z-order test",
                             0x80000000, -32000, -32000, 1, 1, None, None, None, None)
if not probe or not user.SetWindowPos(probe, wintypes.HWND(-1), -32000, -32000, 1, 1, 0x0050):
    raise ctypes.WinError(ctypes.get_last_error())
process = subprocess.Popen([str(app), "--candidate-host"])
try:
    deadline = time.monotonic() + 20
    hwnd = None
    while time.monotonic() < deadline and process.poll() is None:
        hwnd = find_window(process.pid)
        if hwnd:
            break
        time.sleep(0.2)
    if not hwnd:
        raise RuntimeError("候補ホストのウィンドウが作成されませんでした。")
    time.sleep(0.5)
    malformed = ctypes.create_string_buffer(struct.pack("<iiiiIi", 0, 0, 0, 140, 0, 1))
    invalid_copy = CopyData(0x4D5A4331, len(malformed) - 1, ctypes.addressof(malformed))
    invalid_result = ctypes.c_size_t()
    if not user.SendMessageTimeoutW(hwnd, 0x4A, 0, ctypes.addressof(invalid_copy), 2, 3000, ctypes.byref(invalid_result)) or invalid_result.value != 0:
        raise RuntimeError("不正な候補データが拒否されませんでした。")
    packet = struct.pack("<iiiiIi", 300, 300, 420, 140, 0, 2)
    packet += struct.pack("<ii", 1, 1) + text("日本語") + text("1") + text("")
    packet += struct.pack("<ii", 2, 0) + text("にほんご") + text("2") + text("")
    packet += struct.pack("<ii", 20, 0)
    packet += text("日本語") + text("用例の説明")
    buffer = ctypes.create_string_buffer(packet)
    copy = CopyData(0x4D5A4331, len(packet), ctypes.addressof(buffer))
    result = ctypes.c_size_t()
    if not user.SendMessageTimeoutW(hwnd, 0x4A, 0, ctypes.addressof(copy), 2, 3000, ctypes.byref(result)) or result.value != 1:
        raise RuntimeError("候補の更新に失敗しました。")
    time.sleep(0.5)
    if not user.IsWindowVisible(hwnd):
        raise RuntimeError("候補ウィンドウが表示されませんでした。")
    if not user.GetWindowLongPtrW(hwnd, -20) & 0x8:
        raise RuntimeError("候補ウィンドウが最前面に設定されていません。")
    next_window = hwnd
    for _ in range(1000):
        next_window = user.GetWindow(next_window, 2)
        if not next_window or next_window == probe:
            break
    if next_window != probe:
        raise RuntimeError("候補ウィンドウが最前面のテストウィンドウより手前ではありません。")
    if foreground != user.GetForegroundWindow():
        raise RuntimeError("候補ウィンドウがフォーカスを変更しました。")
    mouse_result = ctypes.c_size_t()
    if not user.SendMessageTimeoutW(hwnd, 0x21, 0, 0, 2, 3000, ctypes.byref(mouse_result)) or mouse_result.value != 3:
        raise RuntimeError("マウス操作でフォーカスを維持できません。")
    time.sleep(float(os.environ.get("MOZC_CANDIDATE_TEST_HOLD", "0")))
    user.PostMessageW(hwnd, 0x8301, 0, 0)
    time.sleep(0.5)
    if user.IsWindowVisible(hwnd):
        raise RuntimeError("候補ウィンドウが非表示になりませんでした。")
    if not user.SendMessageTimeoutW(hwnd, 0x4A, 0, ctypes.addressof(copy), 2, 3000, ctypes.byref(result)) or result.value != 1:
        raise RuntimeError("候補の再表示に失敗しました。")
    user.PostMessageW(hwnd, 0x8301, 0, 0)
    time.sleep(0.5)
    if user.IsWindowVisible(hwnd):
        raise RuntimeError("すぐに非表示にした候補が再表示されました。")
    print("候補の受信・表示・非表示とフォーカス維持を確認しました。")
finally:
    if hwnd:
        user.PostMessageW(hwnd, 0x10, 0, 0)
    try:
        process.wait(timeout=5)
    except subprocess.TimeoutExpired:
        process.terminate()
        process.wait(timeout=5)
    user.DestroyWindow(probe)

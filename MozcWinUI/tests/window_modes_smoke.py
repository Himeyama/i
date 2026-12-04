"""Check that each installed WinUI entry point starts and remains alive."""
import subprocess
import sys
import time

app = sys.argv[1] if len(sys.argv) > 1 else r"C:\Program Files (x86)\Mozc\WinUI\MozcWinUI.exe"
for mode in ("--about", "--dictionary", "--register"):
    startup = subprocess.STARTUPINFO()
    startup.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    startup.wShowWindow = subprocess.SW_HIDE
    process = subprocess.Popen([app, mode], startupinfo=startup)
    try:
        time.sleep(3)
        if process.poll() is not None:
            raise RuntimeError(f"{mode} exited immediately: {process.returncode}")
    finally:
        process.terminate()
        process.wait(timeout=10)
print("About, dictionary and registration entry points stayed alive.")

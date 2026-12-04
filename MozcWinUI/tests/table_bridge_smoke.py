import subprocess
import sys

bridge = sys.argv[1]
keymap = subprocess.run([bridge, "get-keymap"], capture_output=True, check=True)
assert keymap.stdout
check = subprocess.run([bridge, "validate-keymap"], input=keymap.stdout)
if check.returncode:
    lines = keymap.stdout.splitlines(keepends=True)
    for i in range(1, len(lines) + 1):
        if subprocess.run([bridge, "validate-keymap"], input=b"".join(lines[:i])).returncode:
            print("First rejected line:", lines[i - 1])
            break
    raise SystemExit(check.returncode)
roman = subprocess.run([bridge, "get-roman"], capture_output=True, check=True)
assert roman.stdout
print("Keymap and romanization tables loaded; keymap validated.")

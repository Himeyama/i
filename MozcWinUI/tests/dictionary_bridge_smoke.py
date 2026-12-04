"""Exercise dictionary changes against a disposable file, never the user's dictionary."""
import subprocess
import sys
import tempfile
from pathlib import Path

bridge = sys.argv[1]
encode = lambda text: text.encode("utf-8").hex().upper() if text else "-"
with tempfile.TemporaryDirectory(prefix="mozc-dictionary-test-") as directory:
    prefix = [bridge, "--test-dictionary", str(Path(directory) / "dictionary.db")]
    def call(*args, ok=True):
        result = subprocess.run(prefix + list(args), capture_output=True)
        assert (result.returncode == 0) == ok, (args, result.returncode, result.stderr)
        return result.stdout.decode("utf-8")
    name = encode("テスト辞書")
    call("dictionary-create", name)
    call("dictionary-create", name, ok=False)
    call("dictionary-add", name, "-", encode("試験"), "1", "-", ok=False)
    call("dictionary-add", name, encode("てすと"), encode("試験"), "1", encode("説明"))
    rows = call("dictionary-list").splitlines()
    fields = next(row.split() for row in rows if row.startswith("E "))
    assert bytes.fromhex(fields[3]).decode() == "てすと"
    assert bytes.fromhex(fields[4]).decode() == "試験"
    token = fields[7]
    call("dictionary-edit", name, "0", token, encode("てすと"), encode("試験２"), "1", "-")
    call("dictionary-remove", name, "0", token, ok=False)
    fields = next(row.split() for row in call("dictionary-list").splitlines() if row.startswith("E "))
    call("dictionary-remove", name, "0", fields[7])
    call("dictionary-delete", name)
    assert not call("dictionary-list").strip()
print("Disposable dictionary create, add, edit, conflict, remove and delete passed.")

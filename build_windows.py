"""Publish the WinUI settings app and build the x64 Mozc MSI."""

import pathlib
import argparse
import os
import re
import shutil
import subprocess
import tempfile
import zipfile
import xml.etree.ElementTree as ET

root = pathlib.Path(__file__).resolve().parent
app = root / "MozcWinUI"
source = root / "mozc" / "src"
bazel = root / "mozc" / "bazelisk.exe"
payload = source / "win32" / "installer" / "winui_payload.zip"

parser = argparse.ArgumentParser()
parser.add_argument("--version", help="Release version, e.g. 0.1.0")
args = parser.parse_args()
version = args.version or ET.parse(app / "MozcWinUI.csproj").findtext(".//Version")
if not version or not re.fullmatch(r"(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)", version):
    raise SystemExit("バージョンは 0.1.0 の形式で指定してください。")
if not bazel.is_file() and shutil.which("bazelisk"):
    bazel = pathlib.Path(shutil.which("bazelisk"))
if not bazel.is_file():
    raise SystemExit("Mozc の bazelisk.exe が見つかりません。")
if not (source / "third_party" / "qt" / "bin" / "Qt6Core.dll").is_file():
    raise SystemExit("先に Mozc の依存関係と x64 Qt をビルドしてください。")

with tempfile.TemporaryDirectory(prefix="mozc-winui-publish-") as temp:
    publish = pathlib.Path(temp)
    subprocess.run(
        ["dotnet", "publish", "-c", "Release", "-p:Platform=x64",
         "-r", "win-x64", "--self-contained", "true",
         "-p:PublishReadyToRun=false", "-p:PublishTrimmed=false",
         f"-p:Version={version}",
         "-o", str(publish)],
        cwd=app, check=True,
    )
    files = sorted(path for path in publish.rglob("*")
                   if path.is_file() and path.suffix.lower() != ".pdb")
    if not (publish / "MozcWinUI.exe").is_file():
        raise SystemExit("WinUI アプリの発行に失敗しました。")
    with zipfile.ZipFile(payload, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as archive:
        for path in files:
            archive.write(path, path.relative_to(publish).as_posix())

subprocess.run(
    [str(bazel), "build", "package", "--config", "release_build",
     "--platforms=//:windows-x86_64"],
    cwd=source, check=True,
)
installer = source / "bazel-bin" / "win32" / "installer" / "Mozc64.msi"
distribution = root / "dist"
distribution.mkdir(exist_ok=True)
destination = distribution / f"MozcWinUI-{version}-x64.msi"
counter = 1
while destination.exists():
    destination = distribution / f"MozcWinUI-{version}-x64-{counter}.msi"
    counter += 1
with tempfile.NamedTemporaryFile(prefix="mozc-", suffix=".msi", dir=distribution, delete=False) as temporary:
    temporary_path = pathlib.Path(temporary.name)
try:
    shutil.copyfile(installer, temporary_path)
    os.replace(temporary_path, destination)
finally:
    temporary_path.unlink(missing_ok=True)
print("インストーラー:", destination)

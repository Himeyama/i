# Mozc for Windows with Fluent Design System

この作業フォルダーには、公式 Mozc のソースと、Windows 用の WinUI 3 設定画面を置いています。IME の変換処理と TSF は Mozc を使用します。設定、文字種、キー割り当て、ローマ字テーブルは自動保存されます。辞書ツールでは辞書の作成・名前変更・削除と単語の登録・更新・削除ができます。一部の管理機能は従来の詳細設定画面から利用できます。

## x64 ビルド

Visual Studio 2022 の C++ x86/x64 ビルドツールと ATL、Windows SDK、Python 3.12 以降、.NET SDK、Bazelisk が必要です。初回は [Mozc の Windows ビルド手順](https://github.com/google/mozc/blob/master/docs/build_mozc_in_windows.md) に従い、`mozc/src` で `python build_tools/update_deps.py` と `python build_tools/build_qt.py --release --confirm_license --target_arch=x64` を実行します。このフォルダーの `mozc/bazelisk.exe` を使います。

準備後、ルートで `python build_windows.py` を実行します。WinUI アプリを発行し、設定ブリッジとともに Mozc の MSI に含めます。出力先は `dist` 内のバージョン付き MSI です。

## GitHub Releases

`v0.1.0` のような `vメジャー.マイナー.パッチ` タグを GitHub にプッシュすると、Windows x64 インストーラーをビルドし、そのタグの GitHub Release に `MozcWinUI-0.1.0-x64.msi` を添付します。Actions からタグを指定して手動実行することもできます。リポジトリの Actions に Releases への書き込みが許可されている必要があります。

CI は Mozc のコミット `26a0f5ee9fafebf8524598194390d5510a51000c` を取得し、`patches/mozc-winui.patch` を適用します。Mozc 側を変更した場合は、この差分も更新してください。タグのバージョンは WinUI アプリと成果物のファイル名に使用します。MSI の製品バージョンは Mozc 側のバージョン定義に従います。

この派生版は公式 Mozc と同じ Windows IME 登録を使います。既存の Mozc をインストールしている環境では、インストール前に既存の構成とユーザーデータを確認してください。

## 使用方法

Windows の入力切り替え（Win + Space）で「日本語 - Mozc」を選択します。入力モードをひらがなにしてローマ字を入力し、スペースキーで変換、Enter キーで確定します。IME のメニューから設定を開くと WinUI 画面が表示され、「詳細設定」から追加の設定を利用できます。

配布用 MSI は `dist` にコピーされます。Bazel のシンボリックリンクを経由した MSI は Windows Installer からアクセスできない場合があるため、インストールには `dist` 内の MSI を使ってください。

Mozc は `mozc/LICENSE` に従います。MozKey は公開情報を参考にしたもので、そのコードは使用していません。

## 候補ウィンドウ

通常の候補一覧、「そのほかの文字種」の子候補、選択中の候補の用例は WinUI で表示します。縦書き、表示領域が足りない場合や WinUI ホストの起動に失敗した場合は、Mozc 標準の候補画面に切り替わります。デバッグビルドに `--candidate-preview` を渡すと、固定の候補を使った表示を確認できます。

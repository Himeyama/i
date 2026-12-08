# Mozc for Windows with Fluent Design System

Mozc をベースにした Windows 向け日本語入力システムです。変換処理と TSF には Mozc を使用し、設定画面と候補ウィンドウに WinUI 3 を採用しています。

## 主な機能

- 入力設定、文字種、キー割り当て、ローマ字テーブルの変更と自動保存
- 辞書の作成・名前変更・削除と、単語の登録・更新・削除
- 候補一覧、「そのほかの文字種」の子候補、選択中の候補の用例の表示
- 従来の詳細設定画面による追加の管理機能

縦書きや表示領域が足りない場合、または WinUI の候補画面を起動できない場合は、Mozc 標準の候補画面に切り替わります。

## インストールと使用方法

GitHub Releases から Windows x64 用 MSI インストーラーをダウンロードしてインストールします。この派生版は公式 Mozc と同じ Windows IME 登録を使用します。既存の Mozc をインストールしている場合は、事前に構成とユーザーデータを確認してください。

Windows の入力切り替え（Win + Space）で「日本語 - Mozc」を選択します。入力モードをひらがなにしてローマ字を入力し、スペースキーで変換、Enter キーで確定します。IME のメニューから設定を開くと WinUI 画面が表示され、「詳細設定」から追加の設定を利用できます。

## Mozc のライセンス

本アプリには [Mozc](https://github.com/google/mozc) を使用しています。Mozc 本体は BSD 3-Clause License の条件で提供され、辞書データには別の条件が適用されます。著作権表示、再配布条件、免責事項を含む全文は [Mozc の LICENSE](https://github.com/google/mozc/blob/master/LICENSE) を参照してください。同じライセンス全文を MSI に同封し、インストール先の `WinUI/Mozc-LICENSE.txt` に配置します。

MozKey は公開情報を参考にしたもので、そのコードは使用していません。

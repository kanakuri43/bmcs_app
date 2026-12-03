# bmcs_app 配布・リリース

---

## 1. 端末の前提

| 項目 | 内容 |
|---|---|
| OS | Windows 11 以降 |
| ランタイム | .NET 10 Desktop Runtime |
| 印刷 | 使用するA4プリンタ。PDF保存用に「Microsoft Print to PDF」が有効であること |
| フォント | メイリオ（Meiryo UI。Windows標準） |
| ネットワーク | DBサーバに到達できること |

端末は6台。本番のDBサーバ・バックアップ運用は未決定。

---

## 2. publish

```
dotnet publish src/bmcs_app -c Release -r win-x64 --no-self-contained -o <出力先>
```

- 出力先の `appsettings.json`（ログレベル）は常に含まれる。
- `appsettings.Development.json`（接続文字列）は、ビルド時に存在する場合だけ出力へコピーされる。**開発者の接続文字列を含んだまま配布しない。** 配布物からは削除し、配布先ごとに作成する。
- 本番では `Development` 環境名に関係なく `appsettings.Development.json` が読み込まれる。ファイル名はそのままにする。
- 操作マニュアル（`docs/user-manual-jp`）は、ビルド・publish のたびに出力先の `manual` フォルダへコピーされる。メインメニューのヘルプボタン（？アイコン）は `manual\index.html` を既定のブラウザで開くため、配布物から `manual` フォルダを除かない。マニュアルを直したら再ビルドして配り直す。

---

## 3. 配布

共有フォルダに publish 出力を置き、各端末へ手動でコピーする。

1. 利用者にアプリを終了してもらう。
2. 端末の配置先フォルダへコピーする。**`appsettings.Development.json`・`bmcs_config.json`・`bmcs_queries.xml` は上書き・削除しない**（コピー対象から除外する）。
3. 起動して、メインメニューのフッターの接続先が正しいことを確認する。

DBスキーマの変更を伴うリリースは、先に `scripts/` の未適用の連番SQL（052 以降）を番号順に適用し（`docs/database-schema.md` 3.2節）、その後にアプリを配る。旧版のアプリが新スキーマで動くかを確認し、動かない場合は全端末の入れ替え完了まで業務を止める。

---

## 4. 本番の接続

`appsettings.Development.json` の `ConnectionStrings:BmcsDb` を本番DBに向ける（書式は `docs/setup.md` 3章）。接続ユーザーは、`bmcs_db` のみに権限を絞った専用ログインを推奨する。

---

## 5. `bmcs_config.json`

プリンタ設定の保存先。**端末ごと**にアプリの実行ファイルと同じフォルダに置かれ、DBには保存しない。

| キー | 内容 |
|---|---|
| `deliverySlipPrinter` | 納品書のプリンタ名 |
| `invoicePrinter` | 請求書のプリンタ名 |
| `lineInvoicePrinter` | 明細請求書のプリンタ名 |
| `receivablesBalancePrinter` | 売掛金残高一覧表のプリンタ名 |
| `customerLedgerPrinter` | 得意先元帳のプリンタ名 |

- すべて文字列で、省略可。ファイルが無ければ全項目が未設定になる。
- メニュー「システム管理」→「プリンタ設定」画面が読み書きする。手で編集しなくてよい。
- 実行ファイルのフォルダに書き込めること。再配布でフォルダを入れ替えると消えるため、上書き除外にする（3章）。

## 6. `bmcs_queries.xml`

「クエリ実行」画面のクエリ定義。`bmcs_config.json` と同様に端末ごとに実行ファイルのフォルダへ置く。上書き・削除しない（3章の除外対象に含める）。仕様は `docs/design_document.md` 31章。

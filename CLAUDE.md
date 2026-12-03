# bmcs_app CLAUDE.md

> このファイルは概要と作業ルールのみを持つ。各領域の詳細は下の Docs map の該当ドキュメントを正とする。実装着手前に、該当ドキュメントを必ず確認すること。
>
> 画面は名称で参照し、画面番号（`SCR-xxx`等）は使わない。

---

## 作業ルール

- **作業指示が矛盾している場合は、必ずユーザーに確認する。** 自分の解釈でどちらか一方を選んで進めてはいけない。対象は次の3ケース。
  1. 今回の指示が、過去の指示・確定済みの決定と矛盾する場合
  2. 指示が、`CLAUDE.md` または `docs/` 配下の設計資料に記載された方針と矛盾する場合
  3. 一つの指示の中に両立しない要求が含まれている場合
- 確認するときは、**どの指示とどの指示が、どう両立しないのかを具体的に示し、取りうる選択肢を提示する。** 「矛盾しています」とだけ返して判断を丸投げしない。
- ただし、**矛盾ではなく単なる曖昧さ**（複数の解釈がありうるが、どの解釈でも成立する）の場合は確認せずに進め、採用した解釈を明示する。曖昧さのたびに作業を止めない。
- ユーザー単位のコマンド `delphi-remake` は別プロジェクト（Delphi からのリメイク）用で、技術構成が異なるため、このプロジェクトでは参照しない。
- **文書の扱い**:
  - 実装中に docs の誤り・不足を見つけたら、コード側で辻褄を合わせず、docs を直してから実装する。実装で確定した内容は、同じ作業の中で docs へ反映する。
  - 暫定設定を採用したら、docs に「暫定」と明記する。
  - 未完了のタスクは `TODO.md` で管理する（チェックボックス `[ ]`/`[x]`）。
- **git commit のメッセージは日本語で書く。**
- **Git 運用**:
  - 特に指示がなければ、カレントブランチで作業する。作業ブランチを切る場合の名前は `feature/…`・`fix/…`・`docs/…` とする。`main` へ直接コミットするのは、文書の軽微な修正に限る。
  - コミットは1つの目的につき1つ（機能追加・不具合修正・文書整備・スキーマ変更を混ぜない）。DDL は `scripts/` の新しい連番SQLとそれを使うコードを同じコミットに含める。
  - 適用済みの連番SQLは改変しない。破壊的スクリプト（`reset_test_data.sql`・`seed_dev_data.sql`・`clear_for_delivery.sql`）を本番へ流さない。
  - スキーマ変更は、AI が SQLCMD で開発DBへ直接適用する。本番への適用はユーザーの確認を得てから行う（`docs/database-schema.md` 3.2節）。
  - 改行コード・文字コードは `.gitattributes`・`.editorconfig` に従う（LF・UTF-8）。

---

## Purpose

石山商店の基幹業務システム。**販売管理**（受注 → 売上 → 請求 → 入金 → 元帳 → 月次締め）を扱う。取引先は締め得意先（月単位でまとめて請求）と都度得意先（明細請求書を都度発行）の2種類で、業務フローが異なる。在庫・発注・仕入・買掛・支払は範囲外（仕入先マスタと仕入先別原価のみ範囲内）。業務フロー図と範囲の詳細は `docs/product-spec.md`「対象業務と範囲」。

## Tech stack

C# / WPF（MahApps.Metro）/ 4層構造 + MVVM / SQL Server 2022 Express 以上 / EF Core（O/R マッパーのみ。マイグレーションは使わない）/ rowversion による楽観的排他 / Windows 11 以降。非同期処理と Nullable 参照型（`Nullable enable`）を前提とする。詳細は `docs/architecture.md`。

## Docs map

- [`README.md`](README.md) — 概要と文書の入口
- [`docs/setup.md`](docs/setup.md) — 開発環境の構築、DB作成・スクリプト適用、接続文字列、ビルド・起動・テスト
- [`docs/operations.md`](docs/operations.md) — ログ、障害・競合の対処、データ補正の原則、締め解除の業務手順、期首・年度運用、バックアップ、コピー機売上CSV取込の運用
- [`docs/release.md`](docs/release.md) — publish、配布、端末の前提、本番の接続、端末ごとの設定ファイル（`bmcs_config.json`・`bmcs_queries.xml`）
- [`docs/architecture.md`](docs/architecture.md) — プロジェクト構成、層間の依存方向、層の責務、トランザクション・排他、EF Core・命名規約、MVVM・共通UI、テスト構成、開発用DB環境
- [`docs/product-spec.md`](docs/product-spec.md) — 業務仕様の正（対象業務と範囲・業務フロー、用語、UI/UX 方針、共通業務ルール〔認証を含む〕、権限一覧、請求集約、伝票の状態遷移）
- [`docs/design_document.md`](docs/design_document.md) — 画面・機能ごとの設計（要点一覧と章別の実装方針）、および未確定事項（DB以外）
- [`docs/database-schema.md`](docs/database-schema.md) — データベースに関する情報（設計方針、テーブル定義、命名規則、スキーマ変更・バックアップの運用、暫定運用中の項目）
- [`docs/report-spec.md`](docs/report-spec.md) — 帳票エンジンの決定（印刷・PDF の経路を含む）、各帳票のレイアウト要件
- [`docs/decisions.md`](docs/decisions.md) — 非自明な意思決定とその理由（不採用案の理由、罠、性能・制約）
- [`TODO.md`](TODO.md) — 残タスク

docs は現在の仕様だけを書く。日付・決定ID・Phase番号・`TODO.md` 項番・経緯は書かず、「なぜそうしたか」は `docs/decisions.md` に書く。補助機能（共通検索モーダル・メインメニュー・マスタ管理等）の一覧は `docs/design_document.md` の画面一覧を正とする。

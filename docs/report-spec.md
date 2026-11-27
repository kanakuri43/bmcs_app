# 帳票仕様（report-spec）

> 帳票エンジン方式と各帳票（納品書・請求書・明細請求書・得意先元帳等）のレイアウト要件を定める。

---

## 帳票一覧

| 帳票 | 出力する画面 | 印刷の種類（`ReportKind`／プリンタ設定キー） | レイアウト |
|---|---|---|---|
| 納品書 | 売上入力 | `DeliveryNote`／`deliverySlipPrinter` | 2-1 |
| 請求書 | 請求締め処理 | `Invoice`／`invoicePrinter` | 2-2 |
| 明細請求書 | 明細請求書発行 | `DetailInvoice`／`lineInvoicePrinter` | 2-2 |
| 得意先元帳 | 得意先元帳 | `CustomerLedger`／`customerLedgerPrinter` | 2-3 |
| 売掛金残高一覧表 | 月次締め処理 | `ReceivablesBalance`／`receivablesBalancePrinter` | 2-4 |

いずれもA4。PDF保存は Windows の「Microsoft Print to PDF」を使う。

---

## 1. 帳票エンジンの決定

### 決定

**WPFの `FixedDocument`/`FixedPage` を C# コードで直接組み立てる方式を採用する。** RDLC・Crystal Reports・FastReport・QuestPDF等の外部帳票デザイナー・ライブラリは使わない。

- 出力経路は2つ。どちらも同じ `FixedDocument` を使う。
  - **A4レーザープリンタへの直接印刷**（基本の出力経路）: `PrintQueue`/`PrintDialog` で印刷する。プリンタの選択は既存の `PrinterSettingsConfig`（帳票種別ごとの設定済みプリンタ）を踏襲する。ダイアログは出さない。
  - **PDF保存・メール送付**: 都度ユーザーが「PDF保存」ボタンを押し、Windows標準搭載の**「Microsoft Print to PDF」仮想プリンタ**に印刷する形で実現する。保存先はユーザーがダイアログで選ぶ（1件ずつでよい）。追加ライブラリ・ライセンスは不要。
- 参考実装: `bmcs_app.Sales/Services/SalesPrintHelper.cs`（別リポジトリの先行実装、納品書印刷）と同じパターンを、他帳票（請求書・明細請求書・元帳）にも展開する。

### 外部帳票ライブラリを使わない理由

QuestPDF等の外部帳票ライブラリは使わない。QuestPDFはCommunity Licenseの適用可否が未確認であり、PDF保存は「Microsoft Print to PDF」で足りるため。「納品書一括発行」は複数件の印刷を指し、PDFファイルの自動生成は含まない。複数件をダイアログなしでPDFファイル化して送信する必要が出た場合は、QuestPDF等の導入を再検討する（詳細は`docs/decisions.md`帳票）。

---

## 2. 各帳票のレイアウト要件

### 2-0. 帳票基盤

§1の方式を、以下の構成で実装する。詳細は`docs/architecture.md` 5章補足を参照。

- **データ取得（Application、業務領域フォルダ）**: 各帳票のデータ取得サービス（例:
  `DeliveryNoteService`、`src/bmcs_app.Application/Sales/`）が AsNoTracking で読み込み、
  WPF 型を含まないプレーンな DTO（例: `DeliveryNoteData`）を返す。値は decimal/DateOnly のまま
  持ち、書式（カンマ区切り・日付表記等）は付けない。
- **レンダリング・印刷・PDF・プレビュー（Presentation、`src/bmcs_app/Reports/`）**:
  - `ReportDocumentBuilder`（abstract）: 描画プリミティブを持つ基底クラス。A4寸法（210mm×297mm を
    正確に変換した793.7008×1122.5197 DIU）・行高・フォント・`Tb`/`HLine`・宛先ブロック
    （`BuildCustomerBlock`）・発行者情報ボックス（`BuildCompanyInfoBox`。代表者印字の有無を引数で切替）・
    振込先口座ボックス（`BuildBillingBankAccountsBox`、下記「振込先」参照）・税率別内訳行
    （`BuildBreakdownRow`）・`BuildLabelValue`・合計行（`BuildTotalRow`）・明細1行の描画を
    `protected`で提供する。
  - `PagedReportDocumentBuilder`（abstract、`ReportDocumentBuilder`を継承）: 改ページを伴う単一フロー
    帳票のテンプレートメソッド（`Build()`。ヘッダー/フッターの高さ見積りに基づいて
    `ReportPagination`を呼ぶ）を持つ。改ページの分割計算自体は
    `src/bmcs_app.Domain/Calculations/ReportPagination.cs`（純粋関数、単体テスト済み）に
    委ねる。派生クラスはヘッダー・フッター・列定義・行データのみを与える。
    請求書（`InvoiceDocumentBuilder`）・明細請求書（`DetailInvoiceDocumentBuilder`）が継承する。
  - 納品書（`DeliveryNoteDocumentBuilder`）は`ReportDocumentBuilder`を直接継承し、自前の`Build()`で
    3セクションを組み立てる。固定6行で分割するため`ReportPagination`は使わない
    （3段複写は改ページの考え方自体が異なり、`PagedReportDocumentBuilder`を継承すると不要な
    単一フロー用の抽象メンバーを実装させられる歪みが生じるため。§2-1-1）。
  - `ReportPrintService`（Singleton、`PrinterSettingsService`と同じ理由でDbContextに
    依存しない）: `Print(FixedDocument, ReportKind, jobName)` が設定済みプリンタへ
    ダイアログなしで直接送信し、失敗時のみ`PrintDialog`にフォールバックする。
    `PrintToPdf(FixedDocument, jobName)` が「Microsoft Print to PDF」へ送信する
    （保存先はこの仮想プリンタが表示するOS標準ダイアログに任せる）。両メソッドとも
    `PrintTicket.PageMediaSize`/`PageOrientation`をA4に固定する（向きは文書のページ寸法で縦・横を決める）（プリンタの既定用紙が
    Letterの端末で縮小・欠けが起きるのを防ぐ）。エラー表示は行わず`ReportPrintResult`で
    結果を返し、呼び出し元がStatusMessageに表示する。
  - `ReportPreviewDialog`／`ReportPreviewDialogViewModel`
    （`Views/Common/`・`ViewModels/Common/`）: 全帳票共通のプレビュー画面。
    特定帳票の知識を持たず、`Func<FixedDocument>`（表示・印刷・PDF保存の都度呼び直す。
    `FixedPage`は1つのビジュアルツリーにしか属せないため`FixedDocument`を使い回さない）を
    受け取る。`DocumentViewer`は既定で組込みツールバー（標準の印刷ダイアログを開く）を
    持つため、「ダイアログを出さない」方針と矛盾しないよう`ControlTemplate`を
    `PART_ContentHost`だけの`ScrollViewer`に絞り、印刷・PDF保存・閉じるは自前ボタンに
    一本化している。**プレビューは`ShowDialog`（モーダル）で開く**
    （`docs/architecture.md` 4章補足）。
  - `ReportKind` enum（`DeliveryNote`/`Invoice`/`DetailInvoice`/`ReceivablesBalance`/`CustomerLedger`）は
    `PrinterSettings`の5項目に一致させる。

### 2-1. 納品書

- **適格請求書としては扱わない**。「本書は適格請求書です」等の
  文言は印字しない。根拠: `docs/product-spec.md`共通業務ルール9は請求書・明細請求書のみを
  適格請求書の記載事項対象として挙げており、納品書を含めていない。
  - 登録番号・自社名・軽減税率「※」注記は税単位に関わらず印字する。税率別内訳は請求単位以外で印字する（請求単位は下記のとおり印字しない）
    （発行者情報・税率区分の記載自体は適格請求書か否かに関わらず有用なため）。
  - 自社情報（`CompanyInfo`）が未登録の場合は`DeliveryNoteException`で印刷を中止する
    （登録番号が発行者情報として欠落した紙を出さないため）。
- **税単位別のフッター**:
  - 請求単位（`TaxUnit.Invoice`）: 伝票時点で税額を一切持たない（CHECK制約で
    `slip_tax_amount`/`tax_amount`両方NULL強制）ため、**税率別内訳・消費税額は一切印字せず、
    税抜合計のみ**＋「※消費税は月次請求書にてご確認ください」を表示する。月次請求書側で
    税率ごとに1回丸め直すため、納品書側で仮計算した税額を印字すると請求書と食い違う事故に
    なるため。
  - 伝票単位（`TaxUnit.Slip`）: 税率別内訳（`ConsumptionTaxCalculator.CalculateExternalTaxBuckets`）
    ＋税抜合計／消費税合計／税込合計。消費税合計は**保存済み`SlipTaxAmount`**を使う
    （SUMしない。全行同値）。再計算した内訳合計が保存値と一致しない場合はログに警告する
    （丸め規約の退行検知）。
  - 内税明細単位（`TaxUnit.Line`）: `Amount`は税込のため、単価・金額の列ヘッダを
    「単価(税込)」「金額(税込)」にする。税率別内訳・消費税合計は**保存済み`TaxAmount`を
    行ごとに合算**して作る（再計算し直さない。端数区分変更後の伝票でDBと食い違うため）。
- **明細行の表示**: `SlipType`が行単位のため、返品・値引行の商品名に`[返品]`/`[値引]`を
  前置する（列を増やさず残余幅の商品名列に収める）。軽減税率対象商品には`※`を前置し、
  「※は軽減税率（8%）対象商品です」を注記する。担当者（`sales.employee_code`）は印字しない
  （理由は `docs/decisions.md`）。
- **再発行**: `DeliveryNoteIssueCount >= 1`のとき、3セクションのタイトルそれぞれに
  「（再発行）」を付ける（`納品書（控）（再発行）`等）。
  `DeliveryNoteIssuedAt`は**最終発行日時**（上書き。初回日時の履歴は保持しない）。
  発行は**印刷成功時のみ**カウントする。PDF保存はカウントしない
  （「Microsoft Print to PDF」はOS側の保存ダイアログをアプリから検知できず、
  キャンセルされたPDF出力を発行済みとして記録してしまう事故を避けるため）。
- **発行記録（`DeliveryNoteService.MarkIssuedAsync`）**: 請求済・入金済であっても再発行できる
  （`docs/product-spec.md`軸1「再発行は可能」）ため、`SalesEditLockEvaluator`の編集ロック
  （4条件）は適用しない。発行日時・発行回数は伝票内容ではなく帳簿外の記録列のため
  rowversionの楽観的排他制御も掛けず、集合更新（`ExecuteUpdateAsync`）で行う。
  `UpdatedBy`/`UpdatedAt`も更新しない（専用の発行日時列があるため、伝票内容を最後に
  編集した者の記録を印刷操作で上書きしない）。
  - `ExecuteUpdateAsync`はChangeTrackerを経由しないため、更新後に同一スコープの追跡エンティティを
    `ReloadAsync`で最新化する（放置すると次の保存が偽の競合エラーになる。結合テスト
    `DeliveryNoteServiceTests.追跡中の売上行に対して発行記録しても後続の保存が競合エラーにならない`
    で検証）。
- **保存後の発行導線**: 売上入力画面は保存成功後、画面リセット（`New()`。
  `docs/product-spec.md`「登録後のリセット」）の前に「納品書を発行しますか？」の確認
  ダイアログを出し、Yesならプレビュー→印刷→発行記録まで行う。
  印刷(F11)は既存伝票を読み込んでいる場合（訂正モード・プレビューモード）のみ有効で、
  再発行に使う。
- **明細行数の上限**: 自動改ページのため上限は設けない。1セクション6行固定で、
  7行目以降は次のA4へ送る（§2-1-1）。行数計算に`ReportPagination`
  （Domain、請求書・明細請求書と共用）は使わず、固定行数で単純に分割する。

#### 2-1-1. 3段複写（ミシン目入りA4）

参考実装（`bmcs_app.Sales/Services/SalesPrintHelper.cs`の`BuildTripleDocument`系）に準拠し、
ミシン目で3等分されたA4用紙に同一内容を3セクション印字する。
タイトルは上から「納品書（控）」「請求書」「納品書」（3セクションとも内容は同一で
タイトルのみ異なる。複写紙の代わりに手で切り分けて配布する運用）。

- **明細行数**: 1セクション6行固定（`DeliveryNoteDocumentBuilder.LinesPerSection`）。
  ミシン目の位置を合わせるため、行数が足りない場合も罫線付きの空行で埋める
  （行数を可変にすると3セクションの高さが揃わずミシン目とずれるため）。7行目以降は
  次のA4用紙（3セクションとも「（続き）」表記の続紙ヘッダーになる）に送る。
- **フォント・行高**: 3セクション分の縦幅（A4を3等分）に収めるため、明細テーブルの
  行高・フォントサイズを通常の単一フロー帳票より縮小している
  （`CondensedLineHeight`/`CondensedTableHeaderHeight`/`CondensedFontSize`）。
  ヘッダー・フッターの構成要素（税率別内訳・合計行等）はそのまま再利用しつつ、
  宛先ブロックのみ縦幅節約のため郵便番号・住所を1行にまとめている
  （通常の`BuildCustomerBlock`は住所を複数行に分けるため、ここだけ専用の組み立てにしている）。
- **左パンチ穴**: 用紙は左端にパンチ穴（紙端から穴中心10mm・直径6mm）がある3分割A4
  （各面210×99mm）を想定する。穴に印字がかからないよう、レイアウト全体を他帳票より
  右へ20DIP（約5.3mm）ずらす（`PunchHoleShiftX`。左余白約18mm・右余白約7mm）。
  列幅は他帳票と共通の`ContentWidth`基準のまま変えない。

### 2-2. 請求書・明細請求書

締め得意先向け「請求書」（`InvoiceDocumentBuilder`／`InvoiceService`）と都度得意先向け
「明細請求書」（`DetailInvoiceDocumentBuilder`／`DetailInvoiceService.GetPrintDataAsync`）がある。
適格請求書の記載事項（発行者の名称・登録番号／取引年月日／取引内容と軽減税率の付記／
税率ごとに区分した対価の額と適用税率／税率ごとの消費税額／交付を受ける者の名称）をすべて満たす。

- **明細の粒度**: 請求書・明細請求書とも売上明細行ごと（品目別）に印字する。どちらも複数の
  売上伝票にまたがるため、納品書には無い「伝票No.」列を明細テーブルに持つ。
- **税率別内訳の「適用税率」表示**: `billings`／`detail_invoices`は税種別区分ごとの
  確定金額（固定5カラム）のみを持ち、税率(%)そのものは保持しない。一方、明細を構成する
  `sales`行は税単位によらず必ず`tax_rate`をスナップショットとして持つため、
  `ConsumptionTaxCalculator.ResolveConfirmedBuckets`（Domain、単体テスト済み）が
  「金額はヘッダーの確定値をそのまま使い、税率(%)ラベルだけを該当する税種別区分を持つ明細行から
  拝借する」方式で内訳を組み立てる。これにより、伝票単位が伝票ごとに端数処理する構造と、
  請求全体で1回だけ丸め直す表示との二重丸めによる金額不一致を避けている。対価額・税額が
  ともに0の区分は表示しない。明細行に該当区分が無い場合（解除済み・取消済みで明細0件、下記参照）
  は税率0でフォールバックする。
- **請求書サマリー**: `billings`ヘッダーの本体データ（前回請求額・ご入金額・今回売上額・
  消費税額・今回ご請求額）を明細テーブルの上に表示する。フッターの税率別内訳は本請求期間の
  売上・消費税（`SalesAmount`／`TaxAmount`）に対するものであり、前回残高・入金を含む
  今回ご請求額とは別物のため表示を分離している。
- **請求書フォーマット（請求書のみ）**: 発行元の得意先（請求集約先。`billings.customer_code`）の得意先マスタ
  `invoice_format`に従う。**B は残高を印字しない**: サマリーから前回請求額・ご入金額の行を除き、サマリーと
  フッターの「今回ご請求額」には請求データの`CurrentBillingAmount`（残高込み）ではなく今回売上額＋消費税額を
  印字する。請求データ自体は B でも残高を持つ（印字だけの違い）。行が減る分ヘッダーは低くなるが、
  `FullHeaderHeight`は A と共通の見積りのまま（過大見積りは安全側）。明細請求書は残高を印字しないため影響しない。
- **締め解除済み・取消済みを指定した場合**: `sales.billing_number`（締め解除で`NULL`に戻る）・
  `detail_invoice_sales_lines`（取消で物理削除される）という既存の非破壊ヘッダー方式により、
  明細が0件でヘッダーの確定金額のみ表示される（`docs/design_document.md` 12章「明細請求書の取消」と
  同じ挙動。請求書側も同様に扱う）。印刷自体は禁止しない（過去の参照用）。ただし明細請求書は取消済み
  （`InvoiceStatus = Cancelled`）を印刷ボタンで選べないようにしている（F8の`CanCancel`と対称）。
- **代表者印字**: 得意先マスタ`print_representative_flag`が真のとき、発行者情報ボックスに
  「代表者　○○○○」＋押印用の空欄枠を追加する（自社情報マスタは代表者名のみ保持し印影画像は
  持たないため）。宛名（明細請求書の`addressee_name`）を書き換えても、この値は得意先マスタの
  設定に従う（`docs/product-spec.md`共通業務ルール3）。
- **振込先**: **発行元の得意先（請求書は請求集約先。
  `billings.customer_code`）の得意先マスタ`bank_account_code1`／`bank_account_code2`に紐づく
  `bank_accounts`の口座を、発行者情報ボックスの直下・独立した枠**（同じ220px幅の右カラム内）に印字する
  （`BuildBillingBankAccountsBox`）。「お振込先」見出し＋1口座あたり1行（銀行名＋支店＋種別＋口座番号。
  口座名義は印字しない）。**紐づけが0件・1件でも常に「見出し1行＋2行」の固定行数で
  組み立て**、得意先によって帳票のレイアウトがずれないようにする。得意先ごとに使い分けたいという
  業務要件による。納品書には印字しない。

  **改ページへの影響**: 発行者情報ボックスの直下に枠を置く分、
  `PagedReportDocumentBuilder.FullHeaderHeight`（`InvoiceDocumentBuilder.cs`／
  `DetailInvoiceDocumentBuilder.cs`）に`ReportDocumentBuilder.BillingBankAccountsBoxHeightEstimate`
  （70.0、安全側の見積り）を加算する。`PagedReportDocumentBuilder.Build`の計算式
  （`ContentHeight - FullHeaderHeight - TableHeaderHeight - FooterHeight`）より、
  **ヘッダー高さの過大見積りは1ページの明細行数が減るだけで安全だが、フッター高さの過小見積りは
  最終ページで本文とフッターが重なる**ため、高さを見積る際はヘッダー側に余裕を持たせる。
- **印刷履歴**: 記録しない（`billings`／`detail_invoices`にDDL変更なし）。納品書と異なり
  「（再発行）」表示も行わない。
- **印刷導線**:
  - 明細請求書発行画面（`DetailInvoiceIssueWindow`）の「印刷 (F11)」から印刷する。発行済み
    （`InvoiceStatus = Issued`）を読み込んでいる場合のみ有効。発行直後にも「印刷しますか？」の
    確認ダイアログを挟む（納品書と同じパターン）。
  - 請求書は専用の発行画面を持たず、請求締め処理画面（`BillingClosingWindow`）の一覧から
    選択行を印刷する導線とする。**一覧は`billings`に実在する
    確定済み請求データを請求日だけで抽出したものであり、「これから締めたら
    どうなるか」の集計プレビューではない。** これにより、画面を開き直しても過去に締めた
    請求書をいつでも再照会・再印刷できる（請求書の再発行手段）。一覧は拡張選択
    （Ctrl/Shiftクリック、「すべて選択」「選択解除」ボタン）で複数行を選べ、「選択行を印刷 (F11)」で選択した全行をまとめて
    1つのプレビューに連結して印刷する。詳細は`docs/design_document.md` 9-7章
    「一覧＝確定済み請求データの照会」参照。

### 2-2-1. 親子請求（請求集約）の明細表示（`docs/design_document.md` 28章）

請求集約先（他の得意先の分もまとめて請求される得意先）の請求書には、明細のどこからどこまでが
どの請求集約元（支店等）の分かを明記する（用語・業務ルールは`docs/database-schema.md` 1-1節・
`docs/design_document.md` 28章参照）。

- **列は増やさない。** `InvoiceDocumentBuilder`の列定義（伝票No./商品コード/商品名/数量/単価/
  金額/税率/摘要）に「得意先」列は持たない。代わりに、`InvoiceService.GetByNumberAsync`が
  得意先コード順→伝票日付順に整列した明細を`InvoiceReportRowBuilder`（Domain純粋関数、単体テスト
  済み）へ渡し、得意先ごとの境界に「見出し行」（商品名列に`【CUS004 株式会社山田商事　大阪支店】`）
  と「小計行」（商品名列に`株式会社山田商事　大阪支店 小計`、金額列に小計金額）を挟んだ表示順を
  組み立てる。**明細に含まれる得意先コードが1種類だけ（＝集約していない請求書）の場合は、
  `InvoiceReportRowBuilder`が見出し行・小計行を挟まず明細をそのまま返すため、既存の単独得意先の
  帳票はバイト単位で不変**（回帰防止のための最重要制約。単独得意先ではCustomerCodeが全行同じ値の
  ため、並び順を得意先コード優先にすること自体も無害）。
- **税率別内訳（フッター）は集約専用の処理なしで正しい。** `ConsumptionTaxCalculator.ResolveConfirmedBuckets`は
  ヘッダーの確定金額（請求集約先の`billings`1件分。請求集約元の分もすでに合算済み）を使い、
  税率(%)ラベルだけを明細行から拝借する方式のため、明細が複数得意先混在になっても二重丸めは
  発生しない。
- **見出し行の改ページ対応**: 見出し行がページ末尾に孤立し、次ページ先頭の明細と離れる事故を
  防ぐため、`ReportPagination.AvoidTrailingHeaderOrphans`（Domain純粋関数、単体テスト済み）を
  持つ。既存の`Split`はこの調整を知らず（シグネチャに影響しない）、`PagedReportDocumentBuilder.Build()`が
  `Split`の結果に対して後段でこの調整を適用する。見出し行の直後には必ず1件以上の明細行と小計行が
  続く構造（`InvoiceReportRowBuilder`）のため、この調整は1回の走査で十分（連鎖的な調整は発生しない）。
- **続紙ヘッダー・フッター**: 集約時は`FullHeaderHeight`（`protected override double`）を
  +18.0して「請求集約元: N社」の1行の高さを確保する（`FullHeaderHeight`が変わると
  `PagedReportDocumentBuilder`が1ページ目の収容行数を再計算するため、可変にし忘れると最終ページで
  フッターが本文と重なる）。フッターの請求集約元別内訳ブロックは**任意扱いとし実装しない**
  （本文の見出し行・小計行だけで要件「請求集約元ごとの内訳が明記される」を満たすため。
  `FooterHeight`は集約の有無で変えない）。「請求集約元: N社」のNは配下の請求集約元（自分自身＝請求集約先を除く）
  の件数。請求集約先自身の売上が今回の請求期間に無いケース（配下の分だけで請求データが作られた
  場合）もあり得るため、見出し行の総数からではなく「請求集約先自身のコードが明細に含まれているか」
  で判定する（`InvoiceDocumentBuilder.AggregatedChildCount`）。

### 2-3. 得意先元帳

得意先元帳画面から印刷する。画面で選んだ得意先・期間の元帳を、画面と同じ並び（先頭は前月繰越行）で出力する。A4**横**（項目を省略せず画面と同じ項目を並べるため。8pt）、`PagedReportDocumentBuilder`を継承する（`CustomerLedgerDocumentBuilder`）。印刷履歴は記録しない。向きは`PagedReportDocumentBuilder.IsLandscape`で切り替え、`ReportPrintService`は文書のページ寸法から印刷の向きを決める。

- **列**: 画面と同じ。区分／伝票日付／得意先（請求集約先の元帳のみ。グループ内の複数得意先が混在するため）／伝票No／行／商品コード／商品名・摘要／課税区分／数量／単価／売上額／請求（請求済は「＊」）／入金日付／入金No／入金額／残高／備考。区分・摘要の文言は画面（`CustomerLedgerLineViewModel`）と同じ。幅を明示し、残りを商品名・摘要と備考で分ける。
- **ヘッダー**: 1ページ目は「得意先元帳」「自社名・発行日」「得意先コード・名」「期間」。2ページ目以降は続紙ヘッダー（タイトル・得意先・`n/m ページ`）。列見出しは各ページに繰り返す。
- **毎ページのフッター**: 「前頁繰越」（そのページの直前の行の残高。1ページ目は出さない）と「次頁繰越」（そのページ最終行の残高。最終ページは出さない）。納品書・請求書・明細請求書の「最終ページのみフッター」という形は使えないため、`PagedReportDocumentBuilder`の`BuildPageFooter`で出す。
- **最終ページのフッター**: 前月繰越・売上額・消費税・入金額・期末残高の合計。
- **請求集約元（取引履歴のみ）**: 残高を持たないため、入金・残高の列と繰越（前頁・次頁）を出さず、フッターは売上額の合計だけにする。
- **自社情報**: 見出しに自社名を出すだけなので、未登録でも印刷を止めない。
- **プリンタ設定**: `customerLedgerPrinter`（プリンタ設定画面の「得意先元帳」）。未設定なら他の帳票と同じく印刷ダイアログにフォールバックする。
- **データ取得**: `CustomerLedgerQueryService.GetReportDataAsync`（Application）が`CustomerLedgerReportData`を返す。画面の表示結果は使わず、印刷のたびに取り直す。
- **操作**: 画面の「印刷」ボタンで帳票プレビュー画面を開き、そこから印刷・PDF保存する（他の帳票と同じ）。

### 2-4. 売掛金残高一覧表

月次締め処理画面（`design_document.md` 29-1）から印刷する。選んだ年月の確定済み`monthly_closings`（解除済みを除く）を、得意先コード順に**全件**並べる。行選択は持たない（請求書の再発行と違い、年月の一覧全体が1つの帳票になるため）。A4縦、`PagedReportDocumentBuilder`を継承する（`ReceivablesBalanceDocumentBuilder`）。印刷履歴は記録しない。

- **列**: 得意先コード／得意先名／前月残高／入金額／売上額／消費税／当月残高（金額は`N0`、単位は円）。税区分・確定日時は印字しない。
- **ヘッダー**: 1ページ目は「集計年月」「売掛金残高一覧表」「自社名・発行日」と集計期間（月初〜月末）。2ページ目以降は続紙ヘッダー（タイトル・年月・`n/m ページ`）。列見出しは各ページに繰り返す。
- **フッター（最終ページのみ）**: 合計行（前月残高・入金額・売上額・消費税・当月残高、件数付き）。
- **請求集約元の行**: 得意先名の先頭に「※」を付け、売上額だけを印字する（前月残高・入金額・消費税・当月残高は0で保存されているため空欄）。**合計からは除く**（売上が請求集約先の行と二重に数えられるため。`design_document.md` 29-1）。請求集約元の行があるときは、最終ページに「※ は請求集約元」の注記を出す。判定は`monthly_closings`にフラグが無いため、得意先マスタの`billing_customer_code`と`customer_code`の不一致で行う。
- **自社情報**: 見出しに自社名を出すだけなので、未登録でも印刷を止めない（請求書・納品書と違い、登録番号を印字しない社内向けの帳票のため）。
- **プリンタ設定**: `receivablesBalancePrinter`（プリンタ設定画面の「売掛金残高一覧表」）。未設定なら他の帳票と同じく印刷ダイアログにフォールバックする。
- **データ取得**: `MonthlyClosingQueryService.GetReceivablesBalanceReportAsync`（Application）が`ReceivablesBalanceReportData`を返す。

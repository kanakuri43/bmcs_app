# bmcs_app データベース設計

> データベースに関する情報（テーブル設計方針・暫定運用中の項目・テーブル/カラム定義など）はこのファイルに記載する。`CLAUDE.md` や `docs/design_document.md` にDB関連の詳細を書かない。

---

## 1. 設計方針

DBスキーマは、各画面仕様書が実際に前提としている業務要件をもとに設計する。**設計上の正はエンティティクラス定義とし、EF Core のマイグレーション機能は使用しない**（DDLの管理方法は3章「命名規則・運用」を参照）。

判断理由は `docs/decisions.md` の各節（「税・端数」「締め・請求・月次」「入金・消込」「編集ロック・取消」「マスタ・宛名・請求集約」）を参照する。

方針は以下：

- 月次締め処理の粗利計算に必要な原価カラム（`cost_price`）は、受注明細・売上明細の両テーブルに設ける。
- 受注明細行の `sub_customer_id` は**未使用の列**である（参照・更新する処理はなく、入力欄も無い）。宛名（学校のクラス・先生等）は子得意先マスタを作らず、ジャーナル系の画面（受注・売上・入金・明細請求書等）で得意先コードを確定した後に `customer_name`（画面上の名称欄）を手入力で上書きして表す。学校－学年－クラスのような階層を持つ得意先も、マスタ上は常に一つの得意先として扱う。**`sub_customer_id`（宛名）と、下記「請求集約」の `billing_customer_code` は別概念である。** 請求集約側では「子得意先」という語を使わず「請求集約元／請求集約先」と呼ぶ。
- **請求集約**: 各地に支店を持つ会社の各支店（請求集約元）の売上を本社（請求集約先）に一括請求するための機構。得意先マスタに `billing_customer_code`（請求得意先コード）を持たせ、自分自身を指せば単独で請求、他の得意先を指せばその得意先の売上は指し先（請求集約先）の請求書にまとめて計上される。業務ルール・スコープの方針は1-1節、テーブル定義は2.1節、画面仕様・全領域への影響は `docs/design_document.md` の該当章を参照。
- **売上・入金・請求残高は、消費税計算単位（請求単位／伝票単位／明細単位）で物理テーブルを分割しない。** `sales` / `receipts` / `billings` の各1テーブルとし、`tax_unit` カラム（1=請求単位／2=伝票単位／3=内税明細単位／4=伝票単位（都度））で税単位を表す。得意先マスタの税区分に応じて、その得意先のデータが持つ `tax_unit` の値が決まる。1得意先は常にいずれか1つの単位に属する。税単位ごとの税額カラムの対応はCHECK制約（2.9節）、得意先マスタの税区分との一致は複合FK（2.8節）で強制する。**都度得意先の入金・請求（`detail_receipts` / `detail_invoices`）は構造が異なるため別テーブルとする**（繰越残高の概念がない、`target_type` 分岐がある等）。
- **`sales` / `receipts` / `billings` は、得意先マスタとの複合FKで税単位の整合をDBが強制する**（2.8節）。
- **明細入金は、都度得意先（税区分が内税明細単位／伝票単位（都度））専用の入金テーブル（`detail_receipts`）とする。** 締め入金（`receipts`）とは別テーブルである。
- **明細請求書と売上の紐付けは、売上明細（行）単位の連携テーブル（2.14節）で管理する。** 1つの売上の各明細行が、それぞれ別の明細請求書に紐づくことがある。明細請求書の対象は内税明細単位の得意先だけで、伝票単位（都度）の得意先は明細請求書を使わない（納品書を適格請求書とする。`docs/report-spec.md` 2-1節）。
- **消込ステータスはキャッシュ列方式で管理する。** 売上明細行に消込ステータスのカラムを持ち、入金の登録・取消・訂正時に関連する売上明細のステータスを同一トランザクション内で更新する。
- **得意先元帳は、アプリ側（LINQ）で複数テーブルを取得してマージする（SQLビューは作らない）。** `sales`/`receipts` を `customer_code` で絞る（都度得意先は `sales` と `detail_receipts`）。税単位に応じて参照テーブルを振り分ける分岐は不要。
- **締め対象／都度対象の判定は、得意先マスタの締日カラム（`closing_day`、`0`なら都度）のみで行う。** 専用の区分フラグは持たない。
- **締日カラム（`closing_day`）と税区分カラムは独立ではなく、`税区分 ∈ {内税明細単位, 伝票単位（都度）} ⇔ closing_day = 0` の相互制約を持つ。** 締め得意先は請求単位・伝票単位（いずれも外税）、都度得意先は内税明細単位（内税）・伝票単位（都度）（外税）のいずれか。これ以外の組み合わせ（内税×請求単位／内税×伝票単位／外税×明細単位）は扱わない。伝票単位（締め）と伝票単位（都度）は税計算が同じで、請求・入金の流れ（締めの有無）だけが異なる。
  - 担保方法: 得意先マスタに **CHECK制約**（上記の同値条件。2.1節）を設け、加えてアプリ側の得意先マスタ登録・更新時バリデーションでも弾く。
- **得意先の締め区分（`closing_day` の 0／非0）と税区分は、登録後に変更できない。** マスタ管理画面では新規登録時のみ入力可とし、更新時は編集不可（読み取り専用）とする。移行処理は実装しない。DB側でも、伝票が1件でも存在する得意先の `tax_unit` を `UPDATE` すると複合FK違反（Msg 547）で拒否される（2.1節）。
- **メニュー構成マスタは親子関係（階層構造）とする。** 権限設定（最小必須権限）は子（末端の機能メニュー）側にのみ持たせ、親（分類の見出し）には権限を持たせない。詳細は2.7節。
- **売上・入金・受注のテーブルは、ヘッダーと明細を正規化（別テーブルに分割してFK参照）しない。** 明細行を単位とした1テーブル構成とし、ヘッダー相当の情報（得意先・日付等）は各明細行に持たせる（非正規化）。これは消費税計算単位（請求単位／伝票単位／内税明細単位／伝票単位（都度））のいずれにも適用する。
  - 売上・入金は、確定したら修正できない記録（ジャーナル）である。修正不可になる条件は本章の「ジャーナル系テーブルの編集ロック」を参照。
  - **受注も同じ1テーブル構成とする。** 受注は状態が変化する仮伝票（未売上／一部売上／売上完了／中止、`docs/product-spec.md` の状態遷移を参照）で、行の状態はキャッシュ列（`order_status`・`sales_confirmed_quantity`）として明細行自体を更新する。
- **ジャーナル系のテーブル（`sales`／`receipts`／`detail_receipts`／`orders`）は、伝票摘要（`slip_remarks`）と行摘要（`line_remarks`）の両方のカラムを持つ。** 伝票摘要は自由記述のメモで、**同一伝票の全明細行に複写する**（`slip_date`／`customer_code` と同じ「伝票単位の値」。`SUM` 等での多重計上を避ける扱いは2.8節を参照）。行摘要は明細行ごとに独立した値を持つ。ヘッダーのみの集計テーブル（`billings`／`detail_invoices`）はジャーナルではないため対象外（2.8節）。
- **受注（`orders`）・売上（`sales`）は、上記に加えて社内摘要（`internal_remarks`）カラムを持つ。** `slip_remarks` と同じ「伝票単位の値」として同一伝票の全明細行に複写するが、**画面表示専用で、納品書には印字しない**点のみ `slip_remarks` と異なる。対象は受注・売上のみで、入金（`receipts`）・明細入金（`detail_receipts`）は対象外。
- **得意先マスタは、一般的な得意先情報として担当者名・住所を保持する。** 共通検索モーダル（伝票入力画面から共通で呼び出される得意先検索）が検索対象とする項目であり、得意先マスタの標準項目として設ける。
- **請求データ（請求残高）は明細行を持たず、集計値のみのヘッダー1テーブルとする。** 請求書発行時の明細部分は、請求データ側に保持せず、売上のジャーナルデータ（売上テーブルの明細行）を参照して都度組み立てる。
- **請求データ（請求残高）は、請求単位・伝票単位で共通の `billings` 1テーブルに保持し、`tax_unit`（1=請求単位／2=伝票単位）で区別する。** 都度得意先は請求データを持たない。内税明細単位は明細請求書（`detail_invoices`）を使い、伝票単位（都度）は納品書を適格請求書とする。
- **インボイス対応のため、商品マスタに税種別区分（標準税率／軽減税率／非課税）を持ち、売上明細行・受注明細行には税率と税種別区分を転記して保持する。** 伝票時点の税率を行内に持つので、マスタ側の税率改定は既存伝票に影響しない。税率別内訳の集計はこのカラムでグループ化して行う。税種別区分の識別子・カラム名に具体的な税率（%）を書かない。実際の税率は税率マスタ（2.3節）で管理する。
- **商品マスタは、外税単価と内税単価を別カラムで持つ。** 同一得意先への販売は常に外税か内税のどちらか一方のみ（内税明細単位の得意先＝内税、それ以外の得意先＝外税）。商品選択時は、対象得意先の `tax_unit` に応じて商品マスタの外税単価・内税単価のいずれかを売上明細行・受注明細行の `unit_price` に転記する（単価の検索順は2.2節）。非課税品は外税単価・内税単価に同じ値を設定する運用とする。
- **請求データ（請求残高）に、確定時点の税率別内訳を税種別区分ごとの固定カラムで保持する**（2.12節。カラム名に具体的な税率（%）は書かない）。請求書の**明細部分**は売上ジャーナルから都度組み立てるが、**税額は請求データ側の確定値を印字**し、再発行時に金額が変わらないようにする。
- **自社情報マスタを設ける。** 適格請求書発行事業者の登録番号・自社名称・住所・代表者名を保持し、請求書・明細請求書・納品書の発行元情報として参照する。登録番号は法定記載事項であり、コードにハードコードしない。原則1レコード運用とする。**振込口座は銀行口座マスタ（`bank_accounts`）で管理し、請求書に印字する口座は得意先マスタの `bank_account_code1`／`bank_account_code2` に紐づける。**
- **伝票の状態は、軸ごとに独立したカラムとして保持する（単一のステータスカラムに集約しない）。** 各状態の業務上の意味・遷移は `docs/product-spec.md` の「伝票の状態遷移」を正とし、保持するカラムは2.18節に一覧する。状態カラムはすべてキャッシュ列で、関連伝票の登録・取消・訂正と同一トランザクション内で更新する（2.18節）。
- **月次締め（`monthly_closings`）は、得意先ごとの暦月末時点の売掛残高を保持するテーブルとする（得意先×月末日で1レコード、`billings`類似レイアウト）。** 締め得意先への請求（`billings`）は得意先ごとの締め日（`closing_day`）期間で集計し、月次締めは全得意先を暦月（月初〜月末）で集計する。**「請求締め」と「月次締め」は別々の締め処理として併存する。** 都度得意先（`tax_unit=3`／`4`）も含め全得意先が対象。
  - `tax_unit=1`（請求単位）の得意先で、まだ請求締めを通っていない区間（20日締めなら2/21〜2/28）の税額は、`monthly_closings`確定処理が`ConsumptionTaxCalculator`を「確定させずに」呼び出して仮計算し、`monthly_closings`側のカラムにのみ保存する（`sales.slip_tax_amount`には書き込まない）。
  - 状態（確定／解除済）、確定日時・確定者、解除日時・解除者を保持する（`billings`と同じ非破壊方式。締め解除で物理削除しない）。
- **ジャーナル系テーブル（`sales`／`receipts`／`detail_receipts`／`orders`）の編集ロック。** 訂正・取消の方式と、どの条件で編集不可になるかの業務ルールは `docs/product-spec.md` 共通業務ルール5を正とする。ここでは判定に使うカラムを示す。伝票側にロックフラグは持たず、次の既存カラムから導出する。

  | 条件 | 判定に使うカラム | 対象テーブル |
  |---|---|---|
  | ① 請求締め | `sales.billing_number` が確定済みの `billings` を指す | `sales` |
  | ② 明細請求書発行済み | 対象行が `detail_invoice_sales_lines` に連携済み | `sales` |
  | ③ 月次締め | 対象行の `customer_code`（またはその請求集約先）と伝票日付の年月に一致する `monthly_closings` 行の `closing_status`＝確定（`docs/design_document.md` 29-2節） | `sales`・`receipts`・`detail_receipts` |
  | ④ 入金済み | `sales.settlement_status`＝消込完了 | `sales` |
  | 請求締めスナップショット | `receipt_date` ≦ その得意先の確定済み `billings` の最新 `billing_date` | `receipts` |
  | 受注の進捗 | `orders.order_status`≠未売上 | `orders` |

  - 締め処理自身が状態カラム（`billing_number`等）を更新することはロック対象外。
  - 実装は `SalesEditLockEvaluator`／`SalesEditLockService`（売上）、`OrderEditLockEvaluator`（受注）、`ReceiptEntryService.EvaluateEditLockAsync`／`DetailReceiptEntryService.EvaluateEditLockAsync`（入金）。詳細は `docs/design_document.md` 13章・19章・24章。
  - この編集ロックは既存行の編集・訂正のみを対象とする。新規登録・日付変更で締め済み期間に入り込むことは別機構（「ジャーナル系の日付制限」、`BillingClosedDateEvaluator`／`BillingClosedDateService`。`docs/design_document.md` 25章）が防ぐ。
- **ステータス値はDB側 `tinyint`、C#側は enum で扱う。** 文字列コードは使わず、画面表示名はアプリ側で解決する。
- 暫定運用中の項目は4章「暫定運用中の項目」を参照。

### 1-1. 請求集約の設計方針

判断理由は `docs/decisions.md` の「マスタ・宛名・請求集約」節。

**用語**: 他の得意先の分もまとめて請求される得意先を**請求集約先**、請求が他の得意先に集約される得意先を**請求集約元**、1つの請求集約先とそれを指すすべての請求集約元の集合を**請求集約グループ**と呼ぶ。「親得意先」「子得意先」という語は使わない（`sub_customer_id` の文脈で使われる「子得意先」と紛れるため）。

**業務ルール**:

| # | 決定 |
|---|---|
| 1 | 対象は締め得意先のみ（`tax_unit`=1 請求単位／2 伝票単位）。都度得意先（`tax_unit`=3／4）は請求集約元になれない |
| 2 | 請求集約先と請求集約元は `closing_day`・`tax_unit`・`rounding_type` がすべて一致していなければならない |
| 3 | **請求データ（`billings`）は請求集約先にだけ作る。** 請求集約元の売上は請求集約先の `billing` に取り込み、`sales.billing_number` に請求集約先の請求番号を書く。請求集約元には `billings` を一切作らない |
| 4 | 入金は請求集約先にだけ入る。入金入力画面で請求集約元を指定したら業務例外で拒否する |
| 5 | 売掛残高の管理は請求集約先に集約する（請求集約元では残高を管理しない） |
| 6 | 得意先元帳: 請求集約先は配下の請求集約元の売上も含めて表示する（残高を正しくするため必須）。請求集約元は取引履歴（売上）のみを表示し、残高・繰越は表示しない |
| 7 | 請求得意先コードは、確定済み `billings` に取り込まれた売上が1件でもある得意先は変更不可 |
| 8 | 請求集約元の請求集約元は不可（階層は2段まで） |
| 9 | 月次締め（`monthly_closings`）は請求集約元ごとに個別集計する（2.16節参照） |

**スコープの切り分け**: 請求・入金・消込・残高に関わる処理（`BillingClosingService`／`BillingReleaseService`／`SettlementService`／`ReceiptEntryService`／`CustomerLedgerQueryService`／`BillingClosedDateService`）は、対象得意先の請求集約先を解決してからグループ全体（請求集約先＋全請求集約元）を読む。**売上・受注・納品書・商品単価履歴など、伝票そのものを扱う処理は `customer_code` 単位とする。** 消込の配分・元帳の繰越の積み上げは、対象の得意先コードをグループの得意先コード群（`IN`）にして同じアルゴリズムで行う。

**`rounding_type`（端数区分）の一致（業務ルール2）**: `rounding_type` は登録後変更不可（2.1節）のため、**端数区分が異なる既存の2得意先は請求集約先・請求集約元の関係にできない**（どちらかの得意先コードを新規に取り直す）。

**日付制限**: `BillingClosedDateService`（「ジャーナル系の日付制限」、1章）の `GetLatestConfirmedBillingDateAsync` は、`billings` を引く前に対象得意先の `BillingCustomerCode`（請求集約先）を解決する。詳細は `docs/design_document.md` 28-6節。

**元帳・月次締めは請求集約元ごとに個別集計する**: 売上・元帳の取引履歴・月次の実績集計は常に `customer_code`（請求集約元）単位とし、残高・請求・入金だけを請求集約先に集約する。

**業務ルール7と締め解除**: 締め解除で `billing_number` が `NULL` に戻ると、請求得意先コードは再び変更できる。

**運用上の注意**: 一度も締めたことがない得意先を後から請求集約元に変更すると、その得意先の未請求売上（`billing_number IS NULL`）はすべて次回の請求集約先の請求に合算される（`BillingClosingService` の売上抽出には期間下限が無いため）。業務ルール7の判定はこのケースを弾かないため、得意先マスタ画面で変更前に確認ダイアログを出す。

---

## 2. テーブル定義

### 2.0. 全テーブル共通の規約

| 項目 | 決定 | 理由 |
|---|---|---|
| テーブル名 | 複数形 `snake_case` | EF Core の `DbSet` 命名（複数形）と DB のテーブル名を一致させる。`orders`（受注）・`tax_rates`（税率マスタ）は単純な複数形化ではなく業務上の呼称に合わせた名称。`sales` は単数形と複数形が同形 |
| 主キー | **業務コードをそのまま主キーにする。** サロゲートキーは使わない | 伝票側は非正規化で得意先コード等を行内に持つ方針のため、サロゲートキーを挟むと JOIN が増えるだけで利点がない |
| コード | `varchar(n)` | 日本語を含まないため |
| 名称・住所 | `nvarchar(n)` | |
| 金額 | `decimal(15, 2)` | |
| 単価・原価 | `decimal(15, 4)` | 0.5円単位などの端数単価に対応するため |
| 数量 | `decimal(13, 3)` | |
| 税率 | `decimal(5, 2)` | |
| 区分値 | `tinyint`（C# 側は enum） | 前章の方針どおり |
| 日時 | `datetime2(3)` | |

**全テーブルが持つ共通カラム**（以下の各テーブル定義では省略する）:

| カラム | 型 | 内容 |
|---|---|---|
| `is_deleted` | `bit NOT NULL DEFAULT 0` | 論理削除フラグ。マスタは論理削除、伝票は物理削除しない |
| `created_by` | `varchar(10) NOT NULL` | 作成者の社員コード |
| `created_at` | `datetime2(3) NOT NULL` | |
| `updated_by` | `varchar(10) NOT NULL` | 更新者の社員コード |
| `updated_at` | `datetime2(3) NOT NULL` | |
| `row_version` | `rowversion NOT NULL` | 楽観的排他制御。適用単位は `docs/architecture.md` 9章 |

**共通カラムの例外**:

| テーブル | 例外 | 理由 |
|---|---|---|
| `detail_invoice_sales_lines`（連携） | `row_version` を持たない | 行の追加・削除しか発生せず、更新がないため |
| `slip_number_sequences`（採番） | `row_version` を持たない | 採番は `UPDATE` の行ロックで直列化する。楽観的排他だと競合時にリトライが必要になり、採番の直列性と相性が悪い |
| `copier_import_histories`（取込履歴） | `row_version` を持たない | 二重取込防止の連携テーブルのため（2.6-2節） |
| `detail_invoice_sales_lines`（連携） | `is_deleted` を持たない | 行の追加・削除しか発生せず、論理削除の対象にならないため |
| `slip_number_sequences`（採番） | `is_deleted` を持たない | 伝票種別ごとに1行を永続保持するため |
| `copier_import_histories`（取込履歴） | `is_deleted` を持たない | 二重取込防止の連携テーブルのため（2.6-2節） |

---

### 2.1. `customers`（得意先マスタ）

| カラム | 型 | NULL | 内容 |
|---|---|---|---|
| `customer_code` | `varchar(10)` | PK | 得意先コード |
| `customer_name` | `nvarchar(60)` | × | 得意先名称 |
| `customer_name_kana` | `nvarchar(60)` | ○ | カナ。共通検索モーダルの検索対象 |
| `postal_code` | `varchar(8)` | ○ | |
| `address1` | `nvarchar(100)` | ○ | 共通検索モーダルの検索対象 |
| `address2` | `nvarchar(100)` | ○ | |
| `phone_number` | `varchar(20)` | ○ | |
| `fax_number` | `varchar(20)` | ○ | |
| `contact_person_name` | `nvarchar(40)` | ○ | **得意先側**の担当者名。共通検索モーダルの検索対象 |
| `sales_employee_code` | `varchar(10)` | ○ | **自社の**営業担当社員コード（FK → `employees`）。受注・売上入力で得意先を選んだときの、伝票の担当者（`orders`・`sales` の `employee_code`）の初期値 |
| `closing_day` | `tinyint` | × | `0`＝都度／`1`〜`31`＝締め日（実日付）。**末日締めは `99` で表す**（実日付31日と区別するための専用値） |
| `tax_unit` | `tinyint` | × | `1`＝請求単位／`2`＝伝票単位／`3`＝内税明細単位／`4`＝伝票単位（都度）。`1`・`2` は締め得意先、`3`・`4` は都度得意先 |
| `rounding_type` | `tinyint` | × | `1`＝切捨／`2`＝四捨五入／`3`＝切上 |
| `print_representative_flag` | `bit` | × | 請求書への代表者印字の要否 |
| `invoice_format` | `tinyint` | × | **請求書フォーマット**。`1`＝A（前回請求額・ご入金額を含む残高を印字する）／`2`＝B（残高を印字せず、今回の売上・消費税だけを印字する）。既定値`1`。印字だけの区分で、請求データ（`billings`）は区分によらず残高を持つ。いつでも変更でき、変更後に印刷・再印刷する請求書から反映される。都度得意先の明細請求書は残高を印字しないため影響しない |
| `billing_customer_code` | `varchar(10)` | × | **請求得意先コード**。自分自身を指せば単独で請求、他の得意先を指せばその得意先を**請求集約先**として売上を集約する。詳細は1-1節・`docs/design_document.md` 28章（請求集約）を参照 |
| `bank_account_code1` | `varchar(10)` | ○ | **振込先口座1**（FK → `bank_accounts`）。請求書・明細請求書の自社名の下に印字する。空欄なら印字しない |
| `bank_account_code2` | `varchar(10)` | ○ | **振込先口座2**（同上）。`bank_account_code1` と同一の口座は指定できない（`CK_customers_bank_account_distinct`） |
| `is_billing_root`（計算列） | `bit` | × | `billing_customer_code = customer_code` なら`1`（＝**請求集約先**または単独）、異なれば`0`（＝**請求集約元**）。`PERSISTED` の永続化計算列。**EFエンティティにはマップしない**（アプリからは`BillingCustomerCode == CustomerCode`で同じ判定ができるため） |
| `billing_parent_root_flag`（計算列） | `bit` | × | 常に`1`の定数の永続化計算列。下記の複合FKで「参照先は必ず請求集約先自身」を強制するために存在する（CHECK制約は他行を参照できないため、この強制はFKでしか表現できない）。**EFエンティティにはマップしない** |

**「得意先側の担当者名」（`contact_person_name`）と「自社の営業担当社員コード」（`sales_employee_code`）は別項目である。** 伝票の担当者別集計は、得意先の営業担当ではなく伝票の `employee_code` を使う（得意先の営業担当は受注・売上入力での初期値。判断理由は `docs/decisions.md` の「マスタ・宛名・請求集約」節）。

**CHECK 制約**:

| 制約名 | 条件 | 目的 |
|---|---|---|
| `CK_customers_tax_unit_closing_day` | `(tax_unit IN (3,4) AND closing_day = 0) OR (tax_unit IN (1,2) AND (closing_day BETWEEN 1 AND 31 OR closing_day = 99))` | **前章の相互制約（`税区分 ∈ {内税明細単位, 伝票単位（都度）} ⇔ closing_day = 0`）を DB 側で強制する。** 破綻する組み合わせ（締め得意先×明細単位／都度得意先×請求単位など）を登録できないようにする |
| `CK_customers_tax_unit` | `tax_unit IN (1, 2, 3, 4)` | |
| `CK_customers_rounding_type` | `rounding_type IN (1, 2, 3)` | |
| `CK_customers_invoice_format` | `invoice_format IN (1, 2)` | |
| `CK_customers_closing_day` | `closing_day BETWEEN 0 AND 31 OR closing_day = 99` | |
| `CK_customers_billing_customer_tax_unit` | `billing_customer_code = customer_code OR tax_unit IN (1, 2)` | **都度得意先（`tax_unit=3`／`4`）は請求集約元になれない。** 複合FK（下記）だけでは「都度得意先どうしの請求集約」を防げないため、この CHECK が唯一の防壁になる |
| `CK_customers_bank_account_distinct` | `bank_account_code1 IS NULL OR bank_account_code2 IS NULL OR bank_account_code1 <> bank_account_code2` | 振込先口座1・2に同一口座を重複指定できないようにする |

**`UNIQUE (customer_code, tax_unit)`（`UQ_customers_code_tax_unit`）を持つ。**`sales`/`receipts`/`billings` から `(customer_code, tax_unit)` の複合FKで参照させ、伝票の税単位が得意先マスタの税区分と一致することをDBで強制するための一意インデックス。`customer_code` は既にPKで一意なのでこの制約自体が既存データを弾くことはない。

**締め区分（`closing_day` の 0／非0）・`tax_unit`・`rounding_type`（端数区分）は登録後に変更できない**（1章）。アプリ側で更新時は読み取り専用にする。

**支払条件（サイト）・与信限度額は持たない**（4章）。

#### `billing_customer_code`（請求得意先コード）の制約（1-1節参照）

**`UNIQUE (customer_code, is_billing_root, closing_day, tax_unit, rounding_type)`（`UQ_customers_billing_root_key`）を持つ。** `customer_code` が既にPKで一意なのでこの制約自体が既存データを弾くことはない。

**自己参照の複合FK `FK_customers_billing_customer`**: `(billing_customer_code, billing_parent_root_flag, closing_day, tax_unit, rounding_type)` → 上記 `UQ_customers_billing_root_key`。これにより次の3つが同時にDB側で強制される。

1. **請求得意先コードは実在する得意先を指す**（FK違反で拒否）
2. **指し先は必ず請求集約先自身**（`is_billing_root = 1` の行しか参照先候補に無いため、請求集約元をさらに別の得意先の請求集約元にすること＝2段以上の階層は複合FK違反で拒否される）
3. **請求集約先と請求集約元は `closing_day`・`tax_unit`・`rounding_type` が一致する**（一致しない組み合わせは参照先の候補行が存在せずFK違反になる）

`billing_parent_root_flag`（常に`1`の定数の計算列）は、「指し先が請求集約先自身である」ことを複合FKで表すために参照側・被参照側の両方に挟む。自己参照FKのため `ON UPDATE/DELETE CASCADE` は使わない（判断理由は `docs/decisions.md` の「マスタ・宛名・請求集約」節）。

**`billing_customer_code` は登録後いつでも変更できるわけではない。** 確定済み `billings` に取り込まれた売上（`sales.billing_number IS NOT NULL`）が1件でもある得意先は変更不可（業務ルール7）。`closing_day`/`tax_unit`/`rounding_type`のような「新規登録時のみ入力可」ではなく、**未請求の間は請求集約先・請求集約元とも自由に変更できる**点が異なる。

**複合自己参照FKはEF Coreにマップしない。** `CustomerConfiguration` には `billing_customer_code` 列のマッピングのみを登録し、FK制約自体はDB側のみで強制する。このため、**請求集約先と請求集約元を同一の `SaveChanges` で同時に新規作成することはできない**（得意先マスタ画面は1件ずつ保存する）。

---

### 2.2. `products`（商品マスタ）

| カラム | 型 | NULL | 内容 |
|---|---|---|---|
| `product_code` | `varchar(20)` | PK | 社内商品コード（JAN コードは `jan_code` に別持ち） |
| `product_name` | `nvarchar(200)` | × | |
| `product_name_kana` | `nvarchar(200)` | ○ | 共通検索モーダルの検索対象 |
| `jan_code` | `varchar(13)` | ○ | JAN コード。商品検索モーダル（マスタから）の検索対象。重複は許容 |
| `specification` | `nvarchar(60)` | ○ | 規格 |
| `unit_name` | `nvarchar(10)` | ○ | 単位（個・本・ケース等） |
| `standard_unit_price_excl_tax` | `decimal(15,4)` | × | 外税単価（税抜）。得意先の `tax_unit` が請求単位／伝票単位／伝票単位（都度）の場合、伝票入力時の単価初期値としてここから転記する |
| `standard_unit_price_incl_tax` | `decimal(15,4)` | × | 内税単価（税込）。得意先の `tax_unit` が内税明細単位の場合、伝票入力時の単価初期値としてここから転記する |
| `standard_cost_price` | `decimal(15,4)` | × | 標準原価。仕入先別の原価（2.6-6節）が無いときに、粗利計算用に伝票明細へ転記する |
| `catalog_price` | `decimal(15,4)` | × | 定価（税抜）。得意先／商品／定価掛率マスタ（2.6-4節）で単価を算出するときの基準。既定 `0`（未設定）。`0` の商品は掛率が設定されていても単価 `0` になる |
| `tax_category` | `tinyint` | × | `1`＝標準税率／`2`＝軽減税率／`3`＝非課税。**具体的な税率（%）は持たず、税率マスタ（2.3節）から引く** |
| `main_supplier_code` | `varchar(10)` | ○ | 主仕入先（FK → `suppliers`）。伝票明細で商品を選んだときの仕入先の初期値。空欄なら仕入先なし（標準原価）。指定できるのは有効な仕入先だけで、**有効な商品の主仕入先に指定されている仕入先は無効化できない** |

**CHECK 制約**: `CK_products_tax_category` … `tax_category IN (1, 2, 3)`（税種別区分は3区分のみ。「不課税」は区分として存在しない）

**税種別区分から具体的な税率への対応は税率マスタ（2.3節）を参照する。** 税率の解決方法は2.3節を参照。

**伝票明細の単価の初期値（受注入力・売上入力で商品を選んだとき）は、次の順に検索して最初に見つかったものを転記する。** 以後は手入力で上書きできる。

| 順 | 参照先 | 転記する単価 |
|---|---|---|
| 1 | 得意先／商品／単価マスタ（2.6-3節） | 登録された単価をそのまま転記する。得意先の `tax_unit` が請求単位／伝票単位／伝票単位（都度）なら外税単価、内税明細単位なら内税単価として登録されている |
| 2 | 得意先／商品／定価掛率マスタ（2.6-4節） | 商品マスタの `catalog_price` × 掛率 ÷ 100。得意先の `tax_unit` が内税明細単位なら、続けて商品の税種別・伝票日付の税率（2.3節）で税込に換算する（非課税は換算しない）。最後に得意先の端数区分で整数円に1回だけ丸める。`catalog_price` が `0` の商品は `0`（3へはフォールバックしない） |
| 3 | 商品マスタ | `tax_unit` が請求単位／伝票単位／伝票単位（都度）なら外税単価（`standard_unit_price_excl_tax`）、内税明細単位なら内税単価（`standard_unit_price_incl_tax`） |

論理削除されたマスタ行は検索対象にしない。単価決定ロジックは `IUnitPriceCalculator`（`src/bmcs_app.Domain/Calculations/IUnitPriceCalculator.cs`）に集約する（「将来の差し替えを見据えた抽象化は行わない」という既定方針の例外。判断理由は `docs/decisions.md` の「マスタ・宛名・請求集約」節）。単価計算マスタ（数量別単価など）は作らない。

**伝票明細の仕入先と原価は、商品検索の時点で決まる（受注入力・売上入力で商品を選んだとき）。** 商品検索モーダルの「マスタから」軸は、商品マスタに仕入先別原価マスタ（2.6-6節）を LEFT JOIN した一覧で、選んだ行の仕入先とその原価が明細へ転記される。明細の仕入先欄は表示のみで、変えるときは商品を選び直す。

| 経路 | 転記する仕入先と原価 |
|---|---|
| マスタから（検索リスト） | 有効な原価行がある商品は**仕入先ごとの行のみ**を並べ（有効な仕入先のものだけ）、選んだ行の仕入先とその原価を転記する。有効な原価行が無い商品は**仕入先なしの1行**で、商品マスタの標準原価（`standard_cost_price`）を転記する。並び順は商品コード → 仕入先コード。 |
| 過去の取引履歴から | 前回の売上行の仕入先を使い、原価は現在の原価マスタの値を転記する（過去の売上行の原価は使わない）。前回の仕入先にいま有効な原価行（有効な仕入先の有効な行）が無ければ、仕入先なしにして標準原価を転記する。同じ商品でも仕入先が違えば別の行にする。 |
| 商品コードの直接入力（Enter） | 商品の主仕入先とその原価（主仕入先の有効な原価行が無ければ標準原価）。主仕入先が空欄なら仕入先なしで標準原価。複数の仕入先から選びたいときは検索モーダルを使う。 |
| 受注から売上化・過去伝票の複写・訂正の読込 | 保存済みの仕入先と原価をそのまま引き継ぎ、解決し直さない。 |

原価欄は表示専用で、手入力では書き換えない。値引の原価は保存時に0にする（`SalesSlipTypeRules.NormalizeCostPrice`）。**原価がある商品は標準原価の行が検索リストに出ない**ため、そのような商品を仕入先なし（標準原価）で売りたいときは、仕入先別原価マスタの該当行を空欄にして無効化する。

---

### 2.3. `tax_rates`（税率マスタ）

**施行日付きの税率マスタとする。** 税種別区分（`tax_category`）から税率への対応を Domain 層の定数として持たない（判断理由は `docs/decisions.md` の「マスタ・宛名・請求集約」節）。

| カラム | 型 | NULL | 内容 |
|---|---|---|---|
| `effective_date` | `date` | PK | 適用開始日。この日付以降（次のレコードの適用開始日の前日まで）に適用される税率を表す |
| `standard_tax_rate` | `decimal(5,2)` | × | 通常税率（`tax_category = 1`） |
| `reduced_tax_rate` | `decimal(5,2)` | × | 軽減税率（`tax_category = 2`） |

**終了日は持たない。** 適用期間は「自分の `effective_date` 〜 次に新しい `effective_date` を持つレコードの前日まで（最新レコードは無期限）」で決まる。

**税率の解決方法**: 伝票登録時、対象の伝票日付以前で最も新しい `effective_date` を持つレコード（`WHERE effective_date <= @slip_date ORDER BY effective_date DESC` の先頭1件）を採用し、`tax_category` に応じて `standard_tax_rate` / `reduced_tax_rate` のいずれかを売上明細行・受注明細行の `tax_rate` に転記する。転記後は伝票側のスナップショットとなり、マスタ側の税率改定は既存伝票に影響しない（1章）。

**非課税（`tax_category = 3`）は本マスタを参照しない。** 非課税の `tax_rate` は `0` を転記する。

**保守は消費税率マスタ管理画面（`docs/design_document.md` 35章）で行う。** 削除は論理削除で、主キーが施行日のため、削除済みの同じ施行日を追加するときはその行を復活させる。受注・売上の伝票がある期間の行は、変更・削除できない。

---

### 2.4. `employees`（社員マスタ）

| カラム | 型 | NULL | 内容 |
|---|---|---|---|
| `employee_code` | `varchar(10)` | PK | 社員コード。起動時パラメータで渡される値 |
| `employee_name` | `nvarchar(40)` | × | |
| `employee_name_kana` | `nvarchar(40)` | ○ | |
| `permission_level` | `tinyint` | × | 権限レベル。`menus.required_permission_level` と比較する |

---

### 2.5. `company_infos`（自社情報マスタ）

| カラム | 型 | NULL | 内容 |
|---|---|---|---|
| `company_info_id` | `tinyint` | PK | **固定値 `1`**。1レコード運用 |
| `company_name` | `nvarchar(60)` | × | |
| `invoice_registration_number` | `varchar(14)` | × | 適格請求書発行事業者の登録番号（`T` ＋13桁）。法定記載事項 |
| `postal_code` | `varchar(8)` | ○ | |
| `address1` / `address2` | `nvarchar(100)` | ○ | |
| `phone_number` / `fax_number` | `varchar(20)` | ○ | |
| `representative_name` | `nvarchar(40)` | ○ | 代表者名 |
| `established_date` | `date` | ○ | 設立年月日 |

**CHECK 制約**: `CK_company_infos_single_row` … `company_info_id = 1`（複数行の登録を防ぐ）

振込口座は持たない（`bank_accounts` を参照）。

---

### 2.6. `bank_accounts`（銀行口座マスタ）

| カラム | 型 | NULL | 内容 |
|---|---|---|---|
| `bank_account_code` | `varchar(10)` | PK | |
| `bank_name` | `nvarchar(40)` | × | 銀行名 |
| `branch_name` | `nvarchar(40)` | × | 支店名 |
| `account_type` | `tinyint` | × | `1`＝普通／`2`＝当座 |
| `account_number` | `varchar(10)` | × | |
| `account_holder_name` | `nvarchar(60)` | × | 口座名義 |
| `display_order` | `smallint` | × | 表示順（銀行マスタ画面の一覧順） |

**CHECK 制約**: `CK_bank_accounts_type` … `account_type IN (1, 2)`

**このテーブルの用途は自社の振込先口座マスタ。** 得意先マスタ（2.1節）の `bank_account_code1`／`bank_account_code2` から最大2件紐づけて、請求書・明細請求書に得意先ごとに印字する（`docs/report-spec.md` 2-2節）。

---

### 2.6-1. `deposit_methods`（入金方法マスタ）

入金方法（現金・振込・手形・相殺等）を管理するマスタ。利用者が入金方法を追加・編集できるマスタ駆動とし、tinyint固定値のenumは使わない（判断理由は `docs/decisions.md` の「入金方法マスタ」節）。

| カラム | 型 | NULL | 内容 |
|---|---|---|---|
| `deposit_method_code` | `varchar(10)` | PK | |
| `deposit_method_name` | `nvarchar(20)` | × | 画面表示名（「現金」等） |
| `requires_bank_account` | `bit` | × | この入金方法を選んだ行に入金先口座の指定を要するか |
| `requires_bill_due_date` | `bit` | × | この入金方法を選んだ行に手形期日の指定を要するか |
| `display_order` | `smallint` | × | 表示順 |

**CHECK 制約**: `CK_deposit_methods_requires` … `NOT (requires_bank_account = 1 AND requires_bill_due_date = 1)`（口座と手形期日を同時に必須にはできない）。

**「振込なら口座必須」「手形なら期日必須」という対応関係は、アプリ層（`ReceiptEntryService.ValidateLinesAsync`／`DetailReceiptEntryService.ValidateLineFieldsAsync`）のみで担保する**（他テーブル参照が必要でCHECK制約では表現できない）。トリガーは作らない（判断理由は `docs/decisions.md` の「入金方法マスタ」節）。

初期データ: `CASH`（現金）／`TRANSFER`（振込・`requires_bank_account=1`）／`NOTE`（手形・`requires_bill_due_date=1`）／`OFFSET`（相殺）。

---

### 2.6-2. `copier_machines`（コピー機マスタ）・`copier_import_histories`（コピー機売上取込履歴）

コピー機売上CSV取込（`docs/design_document.md` 30章）が使う。

`copier_machines`: CSVの「機番」から得意先を特定する変換マスタ。共通カラム（2.0節）を持つ。

| カラム | 型 | 説明 |
|---|---|---|
| `machine_no` | varchar(20) PK | 機番。CSVの「機番」と完全一致で引く |
| `customer_code` | varchar(10) NOT NULL, FK→`customers` | 売上の得意先。1得意先に複数機番を紐づけられる |
| `remarks` | nvarchar(100) NULL | 設置場所などのメモ |

`copier_import_histories`: 二重取込の防止。連携テーブルとして `is_deleted`・`row_version` を持たない（2.0節の例外）。

| カラム | 型 | 説明 |
|---|---|---|
| `machine_no` | varchar(20), FK→`copier_machines` | 機番 |
| `closing_date` | date | CSVの「締日」 |
| `sales_slip_number` | varchar(20) NOT NULL | 作成した売上伝票番号（`sales` への論理参照。`sales` の主キーが複合のためFKは張らない） |
| 監査列 | | `created_by`・`created_at`・`updated_by`・`updated_at` |

主キーは `(machine_no, closing_date)`。同じ機番・締日は1件しか取り込めない。紐づく売上が取消済み（`sales.is_deleted`）の場合に限り再取込を許し、履歴行は新しい伝票番号で更新する。

---

### 2.6-3. `customer_product_prices`（得意先／商品／単価マスタ）

得意先と商品の組み合わせに単価を直接設定する。伝票明細の単価の初期値としての検索順は2.2節を参照。共通カラム（2.0節）を持つ。

| カラム | 型 | 説明 |
|---|---|---|
| `customer_code` | varchar(10), FK→`customers` | 得意先 |
| `product_code` | varchar(20), FK→`products` | 商品 |
| `unit_price` | decimal(15,4) NOT NULL | 単価。得意先の `tax_unit` が請求単位／伝票単位／伝票単位（都度）なら外税単価、内税明細単位なら内税単価として登録する（得意先の税区分は登録後不変のため1列で足りる） |

主キーは `(customer_code, product_code)`。

---

### 2.6-4. `customer_product_rates`（得意先／商品／定価掛率マスタ）

得意先と商品の組み合わせに、商品マスタの定価（`catalog_price`）に掛ける率を設定する。単価の算出方法は2.2節を参照。共通カラム（2.0節）を持つ。

| カラム | 型 | 説明 |
|---|---|---|
| `customer_code` | varchar(10), FK→`customers` | 得意先 |
| `product_code` | varchar(20), FK→`products` | 商品 |
| `catalog_price_rate` | int NOT NULL | 定価掛率（パーセント。`80` なら定価の80%） |

主キーは `(customer_code, product_code)`。**CHECK 制約**: `CK_customer_product_rates_rate` … `catalog_price_rate BETWEEN 0 AND 100`（整数のみ。100を超える掛率は登録できない）。

---

### 2.6-5. `suppliers`（仕入先マスタ）

商品の主仕入先（2.2節）、仕入先別の原価（2.6-6節）、受注・売上明細の仕入先（2.9節・2.15節）から参照される。項目は基本項目だけを持つ。共通カラム（2.0節）を持つ。

| カラム | 型 | NULL | 内容 |
|---|---|---|---|
| `supplier_code` | `varchar(10)` | PK | 仕入先コード |
| `supplier_name` | `nvarchar(60)` | × | 仕入先名称 |
| `supplier_name_kana` | `nvarchar(60)` | ○ | カナ。仕入先検索モーダルの検索対象 |
| `postal_code` | `varchar(8)` | ○ | |
| `address1` | `nvarchar(100)` | ○ | |
| `address2` | `nvarchar(100)` | ○ | |
| `phone_number` | `varchar(20)` | ○ | |
| `fax_number` | `varchar(20)` | ○ | |
| `contact_person_name` | `nvarchar(40)` | ○ | **仕入先側**の担当者名。仕入先検索モーダルの検索対象 |
| `remarks` | `nvarchar(100)` | ○ | 備考 |

**持たない項目**: 締め日・支払日（サイト）・支払方法などの買掛連携の項目。仕入伝票・買掛・支払の機能は範囲外で、それらを作るときに `ALTER TABLE` で追加する。

**無効化**は論理削除（`is_deleted`）。有効な商品が主仕入先に指定している間は無効化できない。仕入先別原価の行や過去の伝票明細が参照していても無効化できる（無効な仕入先は明細に指定できず、過去の明細は保存済みの値を保持する）。無効化した仕入先のコードは再利用できない（主キーが残るため）。

---

### 2.6-6. `product_supplier_costs`（仕入先／商品／原価マスタ）

商品と仕入先の組み合わせに原価を直接設定する。同じ商品でも仕入先によって原価が異なるときに、商品マスタの行を増やさずに扱うためのマスタ。伝票明細の原価の転記元としての検索順は2.2節を参照。共通カラム（2.0節）を持つ。

| カラム | 型 | 説明 |
|---|---|---|
| `product_code` | varchar(20), FK→`products` | 商品 |
| `supplier_code` | varchar(10), FK→`suppliers` | 仕入先 |
| `cost_price` | decimal(15,4) NOT NULL | 原価（税抜） |

主キーは `(product_code, supplier_code)`。**CHECK 制約**: `CK_product_supplier_costs_cost` … `cost_price >= 0`（返品はマイナス数量で表すため、原価自体は0以上）。

---

### 2.7. `menus`（メニュー構成マスタ）

| カラム | 型 | NULL | 内容 |
|---|---|---|---|
| `menu_code` | `varchar(20)` | PK | |
| `parent_menu_code` | `varchar(20)` | ○ | 親メニュー（FK → `menus` の自己参照）。`NULL`＝最上位 |
| `menu_name` | `nvarchar(40)` | × | |
| `display_order` | `smallint` | × | 同一階層内の表示順 |
| `required_permission_level` | `tinyint` | ○ | 最小必須権限。**子（末端の機能メニュー）のみ設定し、親は `NULL`** |
| `screen_key` | `varchar(40)` | ○ | 起動する画面の識別子。親は `NULL` |
| `is_default_expanded` | `bit` | × | 既定 `1`。**未使用**（アプリはこの列を参照・編集しない。判断理由は `docs/decisions.md` の「元帳・画面」節のメインメニューの項） |

**CHECK 制約**: `CK_menus_leaf` … `(screen_key IS NULL AND required_permission_level IS NULL) OR (screen_key IS NOT NULL AND required_permission_level IS NOT NULL)`

→ 「権限は子にのみ持たせ、親（分類の見出し）には持たせない」という方針を DB 側で強制する。親には遷移先画面も権限もなく、子には両方ある。社員マスタの `permission_level`（2.4節）を子の `required_permission_level` と比較する。

---

### 2.8. 伝票系テーブルの全体像

| 業務概念 | テーブル | 構成 |
|---|---|---|
| 売上（全税単位共通） | `sales` | 明細行1テーブル |
| 入金（締め入金。請求単位／伝票単位共通） | `receipts` | 明細行1テーブル（支払手段の内訳） |
| 締め入金の請求への充当（内部データ・画面には非表示） | `receipt_allocations` | 明細行1テーブル |
| 明細入金（都度得意先） | `detail_receipts` | 明細行1テーブル |
| 請求データ（請求単位／伝票単位共通） | `billings` | ヘッダーのみ |
| 明細請求書 | `detail_invoices` | ヘッダーのみ |
| 明細請求書 ↔ 売上明細行の連携 | `detail_invoice_sales_lines` | 連携（多対多） |

税単位は各テーブルの `tax_unit` カラム（1=請求単位／2=伝票単位／3=内税明細単位／4=伝票単位（都度））で表す。

得意先の税区分によって、その得意先のデータがどのテーブル・`tax_unit` 値に入るかが一意に決まる。

| 得意先の税区分 | 売上 | 入金 | 請求 |
|---|---|---|---|
| 請求単位 | `sales`（`tax_unit=1`） | `receipts`（`tax_unit=1`） | `billings`（`tax_unit=1`） |
| 伝票単位 | `sales`（`tax_unit=2`） | `receipts`（`tax_unit=2`） | `billings`（`tax_unit=2`） |
| 内税明細単位（都度得意先） | `sales`（`tax_unit=3`） | `detail_receipts` | `detail_invoices`（繰越残高の概念がないため請求データではない） |
| 伝票単位（都度）（都度得意先） | `sales`（`tax_unit=4`） | `detail_receipts`（売上伝票の直接指定のみ） | なし（納品書を適格請求書とする。明細請求書は使わない） |

**この対応はDBの複合FKで強制される。** `customers` の `UNIQUE (customer_code, tax_unit)` を `sales`/`receipts`/`billings` から `(customer_code, tax_unit)` の複合FKで参照するため、得意先マスタの税区分と異なる `tax_unit` でINSERTすることはできない。同様に `billings` の `UNIQUE (billing_number, tax_unit)` を `sales`/`receipt_allocations` から複合FKで参照するため、税単位をまたいで請求データを参照することもできない（`billing_number IS NULL` の行はFK検査対象外）。

#### 非正規化構成の帰結（重要な運用ルール）

売上・入金・明細入金は明細行1テーブル構成のため、**伝票単位の値（伝票日付・得意先コード・入金額・伝票単位の消費税額など）は、同一伝票の全明細行に同じ値が入る。**

> **これらのカラムを `SUM` してはいけない。** 伝票の行数だけ多重計上される。伝票単位で1行に絞ってから扱う（`GROUP BY` 伝票番号など）。

伝票摘要（`slip_remarks`）・社内摘要（`internal_remarks`）・担当者（`employee_code`）も同じ伝票単位の値で、同一伝票の全明細行に複写されるため、集計で `SUM` 等をしない。

**伝票の取消は共通カラムの `is_deleted` で表す**（物理削除しない）。誰がいつ取消したかは監査列で追跡する。

---

### 2.9. 売上（`sales`）

**主キーは (`sales_slip_number`, `line_number`) の複合キー。**

| カラム | 型 | NULL | 内容 |
|---|---|---|---|
| `sales_slip_number` | `varchar(20)` | PK | 売上伝票番号 |
| `line_number` | `smallint` | PK | 行番号 |
| `slip_date` | `date` | × | 伝票日付（**伝票単位の値**） |
| `customer_code` | `varchar(10)` | × | 得意先コード（**伝票単位の値**） |
| `tax_unit` | `tinyint` | × | `1`＝請求単位／`2`＝伝票単位／`3`＝内税明細単位／`4`＝伝票単位（都度）。得意先マスタの税区分と複合FKで一致を強制（2.8節） |
| `customer_name` | `nvarchar(60)` | × | 得意先名称の**スナップショット** |
| `slip_type` | `tinyint` | × | `1`＝売上／`2`＝返品／`3`＝値引 |
| `product_code` | `varchar(20)` | × | |
| `product_name` | `nvarchar(200)` | × | 商品名の**スナップショット** |
| `specification` | `nvarchar(60)` | ○ | 規格のスナップショット |
| `unit_name` | `nvarchar(10)` | ○ | 単位のスナップショット |
| `quantity` | `decimal(13,3)` | × | 数量。返品・値引はマイナス |
| `unit_price` | `decimal(15,4)` | × | 単価。`tax_unit` に応じて商品マスタの外税単価／内税単価のいずれかを転記した**スナップショット**（`tax_unit=3` は内税単価、`tax_unit=1,2,4` は外税単価） |
| `amount` | `decimal(15,2)` | × | 金額 |
| `cost_price` | `decimal(15,4)` | × | 原価のスナップショット（粗利計算用）。明細の仕入先の原価（なければ標準原価）を転記した値で、値引は保存時に0 |
| `supplier_code` | `varchar(10)` | ○ | 仕入先コードのスナップショット（FK → `suppliers`）。NULL は仕入先なし（標準原価を転記した明細）。売上・粗利分析の仕入先別集計の軸 |
| `tax_category` | `tinyint` | × | 税種別区分の**スナップショット** |
| `tax_rate` | `decimal(5,2)` | × | 税率の**スナップショット** |
| `slip_tax_amount` | `decimal(15,2)` | ○ | **伝票単位**の税額。同一伝票の全行に同値。`tax_unit=2`／`4` のときのみ値を持つ |
| `tax_amount` | `decimal(15,2)` | ○ | 行ごとの内税額。`tax_unit=3` のときのみ値を持つ（`amount` は税込金額） |
| `delivery_note_issued_at` | `datetime2(3)` | ○ | 納品書発行日時。**`NULL`＝未発行**（一括発行の対象） |
| `delivery_note_issue_count` | `smallint` | × | 発行回数（再発行で加算） |
| `billing_status` | `tinyint` | × | `1`＝未請求／`2`＝請求済 |
| `settlement_status` | `tinyint` | × | `1`＝未消込／`2`＝一部消込／`3`＝消込完了 |
| `settled_amount` | `decimal(15,2)` | × | 消込済金額 |
| `order_slip_number` | `varchar(20)` | ○ | 受注からの売上化の場合の受注伝票番号 |
| `order_line_number` | `smallint` | ○ | 同、行番号 |
| `billing_number` | `varchar(20)` | ○ | 請求データへの参照。**`NULL`＝未請求**、または `tax_unit=3`／`4`（都度得意先は締め請求データを持たないため常にNULL。内税明細単位の明細請求書との紐付けは連携テーブル2.14で行う） |
| `slip_remarks` | `nvarchar(200)` | ○ | 伝票摘要（**伝票単位の値**。同一伝票の全行に複写。1章参照） |
| `line_remarks` | `nvarchar(100)` | ○ | 行摘要 |
| `internal_remarks` | `nvarchar(200)` | ○ | 社内摘要（**伝票単位の値**。同一伝票の全行に複写。画面表示のみで納品書には印字しない。1章参照） |
| `employee_code` | `varchar(10)` | ○ | 担当者の社員コード（FK → `employees`。**伝票単位の値**。同一伝票の全行に複写）。その売上自体の担当者で、得意先の営業担当（`customers.sales_employee_code`）とは別。任意。納品書には印字しない |

**`settlement_status`／`settled_amount` はキャッシュ列。** `SettlementService.RecalculateForBillingGroupAsync`（`src/bmcs_app.Application/Receipt/`）が入金データから請求集約グループ（単独得意先なら1得意先）単位で再計算する。対象額は本テーブルの `amount`（税抜・税込いずれも `amount` がそのまま対象額になり、消費税分は行レベルの消込に載せない）。ただし `tax_unit=4` は、伝票の最終行（行番号が最大の行）だけ `amount + slip_tax_amount` を対象額にする（伝票まるごとの入金で全行が消込完了になるようにするため）。`tax_unit`=1/2 は `receipt_allocations`（`billing_number` 経由）、`tax_unit`=3 は `detail_receipts`（直接指定・明細請求書経由の合算）、`tax_unit`=4 は `detail_receipts`（直接指定のみ）が充当元になる。詳細は `docs/design_document.md` 16章。

**得意先名・商品名・規格・単位・単価・原価・税率をスナップショットとして保持する**（帳票の再発行時に当時の値で出力する。判断理由は `docs/decisions.md` の「マスタ・宛名・請求集約」節）。

#### `tax_unit` と税額カラムの対応（CHECK制約で強制）

税単位ごとの税額カラムの対応は、次のCHECK制約で強制する。

| `tax_unit` | `slip_tax_amount` | `tax_amount` | `billing_number` | 理由 |
|---|---|---|---|---|
| `1`（請求単位） | NULL | NULL | NULL可 | 請求締め時に一括計算するため、伝票時点では税額が存在しない |
| `2`（伝票単位） | NOT NULL | NULL | NULL可 | 伝票登録時に伝票単位で税額を確定する |
| `3`（内税明細単位） | NULL | NOT NULL | 常にNULL | 明細行ごとに内税額を確定する。締め請求データを持たない |
| `4`（伝票単位（都度）） | NOT NULL | NULL | 常にNULL | 伝票登録時に伝票単位で税額を確定する。締め請求データを持たない |

- `CK_sales_tax_amount_by_tax_unit` … `tax_unit` と `slip_tax_amount`/`tax_amount` の対応
- `CK_sales_billing_number_by_tax_unit` … `billing_number IS NULL OR tax_unit IN (1, 2)`
- `CK_sales_tax_unit` … `tax_unit IN (1, 2, 3, 4)`

**`tax_amount` / `slip_tax_amount` は1円単位（小数部は常に `.00`）で確定する。** `amount` も得意先の端数区分（`ConsumptionTaxCalculator.CalculateLineAmount`）で1円単位に丸めてから保存する（判断理由は `docs/decisions.md` の「税・端数」節）。

---

### 2.10. 締め入金（`receipts`）

**主キーは (`receipt_slip_number`, `line_number`)。各明細行は支払手段の内訳（入金方法＋金額）を表す。**
請求への充当は`2.10-1節`の`receipt_allocations`が別途持ち、画面には表示しない内部データとする
（判断理由は`docs/decisions.md`の「締め入金」節）。

| カラム | 型 | NULL | 内容 |
|---|---|---|---|
| `receipt_slip_number` | `varchar(20)` | PK | 入金伝票番号 |
| `line_number` | `smallint` | PK | 行番号 |
| `receipt_date` | `date` | × | 入金日（**伝票単位の値**） |
| `customer_code` | `varchar(10)` | × | （**伝票単位の値**） |
| `tax_unit` | `tinyint` | × | `1`＝請求単位／`2`＝伝票単位（都度得意先〔`3`／`4`〕の入金は `detail_receipts` が担うため対象外） |
| `customer_name` | `nvarchar(60)` | × | スナップショット |
| `deposit_method_code` | `varchar(10)` | × | 入金方法（FK → `deposit_methods`。2.6-1節。**行単位の値**） |
| `bank_account_code` | `varchar(10)` | ○ | 入金先口座（FK → `bank_accounts`）。`deposit_methods.requires_bank_account=1`の行のみ必須（**行単位の値**） |
| `bill_due_date` | `date` | ○ | 手形期日。`deposit_methods.requires_bill_due_date=1`の行のみ必須（**行単位の値**） |
| `amount` | `decimal(15,2)` | × | この行の入金額（**行単位の値。伝票合計は`SUM`して求める**） |
| `allocation_status` | `tinyint` | × | `1`＝未充当／`2`＝一部充当／`3`＝充当完了。**キャッシュ列**。同一伝票の`amount`合計と、`receipt_allocations`の`allocated_amount`合計の比較から`SettlementService`が導出する |
| `slip_remarks` | `nvarchar(200)` | ○ | 伝票摘要（**伝票単位の値**。同一伝票の全行に複写。1章参照） |
| `line_remarks` | `nvarchar(100)` | ○ | 行摘要 |

**CHECK制約 `CK_receipts_bank_account_bill_due_date_exclusive`** … `bank_account_code IS NULL OR bill_due_date IS NULL`（口座と手形期日が同時に埋まらないことのみDBで強制する）。「入金方法によって口座・期日のどちらが必須か」はアプリ層のみで担保する（2.6-1節）。

画面（入金入力）は本テーブルの明細行のみを直接編集し、充当は保存時に
自動計算して`receipt_allocations`へ書き込む。

#### 2.10-1. 締め入金の充当（`receipt_allocations`）

`receipts`とは別に持つ内部データ。主キーは
(`receipt_slip_number`, `line_number`)。`receipts`とは独立した行番号体系を持つ（支払手段の内訳の
行数と、充当先の請求の件数は一致しない）。`receipts`への外部キーは張らない（判断理由は`docs/decisions.md`の「締め入金」節）。

| カラム | 型 | NULL | 内容 |
|---|---|---|---|
| `receipt_slip_number` | `varchar(20)` | PK | 入金伝票番号 |
| `line_number` | `smallint` | PK | 充当行番号 |
| `customer_code` | `varchar(10)` | × | 非正規化。`SettlementService`が得意先単位で充当行を引くために持つ |
| `tax_unit` | `tinyint` | × | `1`／`2`。`customers`・`billings`への複合FKに必要 |
| `billing_number` | `varchar(20)` | ○ | 充当先の請求データ。**`NULL`＝前受・過入金（充当先未定）** |
| `allocated_amount` | `decimal(15,2)` | × | この行の充当額。**入力データ**（再計算の対象外） |
| `fee_adjustment_amount` | `decimal(15,2)` | × | 振込手数料差額の調整額。**入力データ**。売上明細行への消込済金額には`allocated_amount + fee_adjustment_amount`として反映するが、充当ステータスの判定には含めない。入力する画面は無く常に`0`（振込手数料は入金方法「振込手数料」の明細行で登録する） |

締め得意先は請求単位で古い順に自動消込するため、1回の入金が複数の請求にまたがる場合は複数行になる。`billing_number` へ充当された額は、`SettlementService` がその billing に紐づく売上明細行へ伝票日付→伝票番号→行番号の古い順に配分する（`docs/design_document.md` 16章）。

---

### 2.11. 明細入金（`detail_receipts`）

**締め入金（`receipts`）とは別テーブル（構造が異なる）。** 都度得意先（内税明細単位／伝票単位（都度））の入金はこのテーブルが担う。主キーは (`detail_receipt_number`, `line_number`)。

締め入金との違いは**充当先が2種類あること**（売上伝票を直接指定する場合と、明細請求書を指定する場合）。

**伝票単位（都度）の得意先は、売上伝票の直接指定（`target_type=1`）だけを使う。** 明細請求書を使わないため `target_type=2` は無い。直接指定は**伝票まるごと**で、伝票の全行を1回の明細入金で指定し、充当額の合計を伝票の税込合計（`amount` の合計＋`slip_tax_amount`）と一致させる（一部入金は不可）。各行の `allocated_amount` は、その行の `amount`（最終行は `amount + slip_tax_amount`）とする。1回の明細入金で複数の伝票を指定できる。この制約はアプリ側（`DetailReceiptEntryService`）で検証し、DB では強制しない。

| カラム | 型 | NULL | 内容 |
|---|---|---|---|
| `detail_receipt_number` | `varchar(20)` | PK | 明細入金番号 |
| `line_number` | `smallint` | PK | 行番号 |
| `receipt_date` | `date` | × | （**伝票単位の値**） |
| `customer_code` | `varchar(10)` | × | （**伝票単位の値**） |
| `customer_name` | `nvarchar(60)` | × | スナップショット |
| `deposit_method_code` | `varchar(10)` | × | 入金方法（FK → `deposit_methods`。2.6-1節）。締め入金と同じマスタを使うが、手形期日を保持する列が無いため`requires_bill_due_date=1`の入金方法は画面側で選択肢から除外する |
| `bank_account_code` | `varchar(10)` | ○ | FK → `bank_accounts`。`deposit_methods.requires_bank_account=1`の行のみ必須 |
| `receipt_amount` | `decimal(15,2)` | × | 入金額（**伝票単位の値**） |
| `target_type` | `tinyint` | × | `1`＝売上明細行を直接指定／`2`＝明細請求書を指定 |
| `target_sales_slip_number` | `varchar(20)` | ○ | `target_type=1` のとき使用。**FK参照先は `sales`** |
| `target_sales_line_number` | `smallint` | ○ | 同上 |
| `target_detail_invoice_number` | `varchar(20)` | ○ | `target_type=2` のとき使用 |
| `allocated_amount` | `decimal(15,2)` | × | この行の充当額。**入力データ**（再計算の対象外） |
| `fee_adjustment_amount` | `decimal(15,2)` | × | **入力データ**。締め入金と同じ扱い（消込済金額には含めるが充当状態の判定には含めない。常に`0`） |
| `allocation_status` | `tinyint` | × | 締め入金と同じ区分。**キャッシュ列**（`SettlementService`が導出） |
| `slip_remarks` | `nvarchar(200)` | ○ | 伝票摘要（**伝票単位の値**。同一伝票の全行に複写。1章参照） |
| `line_remarks` | `nvarchar(100)` | ○ | 行摘要 |

**CHECK 制約** `CK_detail_receipts_target` … `target_type` と実際に埋まっているカラムを一致させる。

**`target_type=1`（直接指定）と `target_type=2`（明細請求書経由）は、同じ売上明細行に同時に効きうる。** `SettlementService`は直接指定分を先に確定し、残額（`amount - 直接充当額`）を明細請求書経由の配分に回す。索引は `IX_detail_receipts_customer_code_receipt_date`／`IX_detail_receipts_target_sales`／`IX_detail_receipts_target_detail_invoice`。

```
(target_type = 1
   AND target_sales_slip_number IS NOT NULL
   AND target_sales_line_number IS NOT NULL
   AND target_detail_invoice_number IS NULL)
OR
(target_type = 2
   AND target_detail_invoice_number IS NOT NULL
   AND target_sales_slip_number IS NULL
   AND target_sales_line_number IS NULL)
```

**`target_sales_slip_number`/`target_sales_line_number` の対象は実際には `tax_unit=3`／`4` の `sales` 行のみだが、複合FKにはしない。** 単純な `(sales_slip_number, line_number)` 参照とし、絞り込みはアプリ側の抽出条件で行う（判断理由は `docs/decisions.md` の「明細入金」節）。

---

### 2.12. 請求データ（`billings`）

**明細行を持たないヘッダー1テーブル。主キーは `billing_number`。**

| カラム | 型 | NULL | 内容 |
|---|---|---|---|
| `billing_number` | `varchar(20)` | PK | 請求番号 |
| `customer_code` | `varchar(10)` | × | |
| `tax_unit` | `tinyint` | × | `1`＝請求単位／`2`＝伝票単位（都度得意先〔`3`／`4`〕は請求データを持たないため対象外） |
| `customer_name` | `nvarchar(60)` | × | スナップショット |
| `billing_date` | `date` | × | 請求年月日 |
| `closing_year_month` | `char(6)` | × | 締め対象年月（`YYYYMM`）。月次締めとの突き合わせに使う |
| `previous_balance` | `decimal(15,2)` | × | 前月請求残高 |
| `receipt_amount` | `decimal(15,2)` | × | 期間内の入金金額 |
| `sales_amount` | `decimal(15,2)` | × | 期間内の売上金額 |
| `tax_amount` | `decimal(15,2)` | × | 消費税額 |
| `current_billing_amount` | `decimal(15,2)` | × | 今回請求金額 |
| `standard_rate_taxable_amount` / `standard_rate_tax_amount` | `decimal(15,2)` | × | **税率別内訳**: 標準税率（`tax_category = 1`）の対価額・消費税額 |
| `reduced_rate_taxable_amount` / `reduced_rate_tax_amount` | `decimal(15,2)` | × | 軽減税率（`tax_category = 2`）の対価額・消費税額 |
| `tax_exempt_amount` | `decimal(15,2)` | × | 非課税（`tax_category = 3`）の対価額 |
| `billing_status` | `tinyint` | × | `1`＝確定／`2`＝解除済 |
| `confirmed_at` / `confirmed_by` | `datetime2(3)` / `varchar(10)` | × | 確定日時・確定者 |
| `released_at` / `released_by` | `datetime2(3)` / `varchar(10)` | ○ | 解除日時・解除者 |

**`UNIQUE (billing_number, tax_unit)`（`UQ_billings_number_tax_unit`）を持つ。** `sales`/`receipt_allocations` から複合FKで参照させるための一意制約（2.8節）。`billing_number` 単独で既に一意だが、複合FKの参照先としてSQL Serverが要求するため必要。

**締め解除では物理削除せず `billing_status` を解除済にする。** 再締めでは新しい `billing_number` を採番する。

**二重締め防止のフィルタ付き一意インデックス**: `UQ_billings_customer_closing_ym_confirmed`（`ON billings (customer_code, closing_year_month) WHERE billing_status = 1 AND is_deleted = 0`）。同一得意先・同一締め年月の確定済み請求データが2件存在できないことをDB側でも強制する（`docs/product-spec.md` 共通業務ルール2）。解除済み（`billing_status = 2`）は対象外なので、締め解除→再締めで新しい`billing_number`を採番できる。

判断理由は `docs/decisions.md` の「締め・請求・月次」節。

---

### 2.13. 明細請求書（`detail_invoices`）

明細行を持たないヘッダー1テーブル。主キーは `detail_invoice_number`。明細部分は連携テーブル（2.14）経由で売上ジャーナルから組み立てる。

| カラム | 型 | NULL | 内容 |
|---|---|---|---|
| `detail_invoice_number` | `varchar(20)` | PK | 明細請求書番号 |
| `customer_code` | `varchar(10)` | × | 発行元となる正式な得意先 |
| `customer_name` | `nvarchar(60)` | × | スナップショット |
| `addressee_name` | `nvarchar(60)` | × | **請求書に印字する宛名。都度入力のスナップショット**（学校のクラス・先生単位など） |
| `issue_date` | `date` | × | 発行日 |
| `sales_amount` / `tax_amount` / `total_amount` | `decimal(15,2)` | × | 税抜・消費税・税込 |
| 税率別内訳 | `decimal(15,2)` | × | `billings` と同じ3区分の固定カラム |
| `invoice_status` | `tinyint` | × | `1`＝発行済／`2`＝取消 |
| `issued_at` / `issued_by` | `datetime2(3)` / `varchar(10)` | × | 発行日時・発行者 |
| `cancelled_at` / `cancelled_by` | `datetime2(3)` / `varchar(10)` | ○ | 取消日時・取消者 |

**代表者印字の要否はここに持たない。** 宛名を書き換えても、発行元となる得意先マスタの `print_representative_flag` に従う（`docs/product-spec.md` 共通業務ルール3）。

---

### 2.14. 明細請求書と売上明細行の連携（`detail_invoice_sales_lines`）

| カラム | 型 | NULL | 内容 |
|---|---|---|---|
| `detail_invoice_number` | `varchar(20)` | PK | FK → `detail_invoices` |
| `sales_slip_number` | `varchar(20)` | PK | FK → `sales`（実際に対象となるのは `tax_unit=3` の行のみ） |
| `sales_line_number` | `smallint` | PK | 同上 |

**対象は `tax_unit=3`（内税明細単位）の `sales` 行のみに限られる。** 締め得意先は明細請求書を使わず、都度得意先のうち伝票単位（都度）（`tax_unit=4`）も明細請求書を使わないため。`sales` テーブル自体は税単位を問わず参照できるため、この絞り込みはFKでは強制されずアプリ側の抽出条件に依存する（2.11節と同じ理由）。

#### `UNIQUE (sales_slip_number, sales_line_number)` — 二重請求をDBで防ぐ

「多対多」は**伝票レベル**の話（1つの売上伝票の各明細行が別々の明細請求書に分散しうる）であり、**売上明細行レベルでは1行が紐づく明細請求書は最大1つ**である。この一意制約により、**同じ売上明細行を2枚の明細請求書に載せる二重請求を DB が拒否する**。

明細請求書を取消したときは、このテーブルの該当行を削除して売上明細行の請求状態を未請求に戻す。**このテーブルは `row_version` を持たない**（2.0節。監査列は持つ）。

---

### 2.15. 受注（`orders`）

**売上・入金と同じ非正規化で、明細行1テーブル構成とする。** 主キーは (`order_slip_number`, `line_number`)。売上テーブル（2.9）と共通するカラムはそのまま踏襲し、受注固有のカラムのみ以下に示す。

| カラム | 型 | NULL | 内容 |
|---|---|---|---|
| `order_slip_number` | `varchar(20)` | PK | 受注伝票番号 |
| `line_number` | `smallint` | PK | 行番号 |
| `order_date` | `date` | × | 受注日（**伝票単位の値**） |
| `customer_code` | `varchar(10)` | × | （**伝票単位の値**） |
| `customer_name` | `nvarchar(60)` | × | スナップショット |
| `sub_customer_id` | `varchar(20)` | ○ | **未使用**（参照・更新する処理なし。1章） |
| `product_code` | `varchar(20)` | × | |
| `product_name` | `nvarchar(200)` | × | スナップショット |
| `specification` | `nvarchar(60)` | ○ | スナップショット |
| `unit_name` | `nvarchar(10)` | ○ | スナップショット |
| `order_quantity` | `decimal(13,3)` | × | 受注数量 |
| `unit_price` | `decimal(15,4)` | × | 単価。得意先の `tax_unit` に応じて商品マスタの外税単価／内税単価のいずれかを転記した**スナップショット**（売上テーブルと同じ選択ルール） |
| `amount` | `decimal(15,2)` | × | 金額 |
| `cost_price` | `decimal(15,4)` | × | 原価のスナップショット（粗利計算用。売上テーブルと同じ理由） |
| `supplier_code` | `varchar(10)` | ○ | 仕入先コードのスナップショット（FK → `suppliers`。売上テーブルと同じ意味）。受注から売上化するとき、売上明細へそのまま引き継ぐ |
| `tax_category` | `tinyint` | × | 税種別区分のスナップショット |
| `tax_rate` | `decimal(5,2)` | × | 税率のスナップショット |
| `allocated_quantity` | `decimal(13,3)` | × | 引当数量。**在庫連携はスコープ外のため自動更新ロジックは持たない**（`docs/product-spec.md` 共通業務ルール6） |
| `order_status` | `tinyint` | × | `1`＝未売上／`2`＝一部売上／`3`＝売上完了／`4`＝中止 |
| `sales_confirmed_quantity` | `decimal(13,3)` | × | 売上化済数量。`order_quantity` との比較で `order_status` を判定する |
| `slip_remarks` | `nvarchar(200)` | ○ | 伝票摘要（**伝票単位の値**。同一伝票の全行に複写。1章参照） |
| `line_remarks` | `nvarchar(100)` | ○ | 行摘要 |
| `internal_remarks` | `nvarchar(200)` | ○ | 社内摘要（**伝票単位の値**。同一伝票の全行に複写。画面表示のみで納品書には印字しない。1章参照） |
| `employee_code` | `varchar(10)` | ○ | 担当者の社員コード（FK → `employees`。**伝票単位の値**。同一伝票の全行に複写）。その受注自体の担当者で、得意先の営業担当（`customers.sales_employee_code`）とは別。任意。納品書には印字しない |

**税率・税種別区分のスナップショットを持つ**（売上テーブルと同じ。1章）。受注段階では消費税額は確定しないため、税額（`tax_amount` 等）は持たない。売上化時は `sales` 側で税額を計算する。

**`order_status` はキャッシュ列。** 売上化・中止・売上取消のたびに、`sales_confirmed_quantity` の更新と同一トランザクション内で更新する（`docs/architecture.md` 6章）。逆遷移（売上取消時に `売上完了`／`一部売上` → `一部売上`／`未売上` に戻す）も同じ処理で扱う。**中止（`4`）は伝票単位の操作かつ終端状態**（`docs/product-spec.md`「受注」参照）。中止時も `sales_confirmed_quantity` は変更しない（分納済みの実績を残す）。実装は `src/bmcs_app.Application/Order/OrderStatusService.cs`（`docs/design_document.md` 7章）。

**納品書発行状態・請求状態・消込状態は持たない。** これらは売上化された後（`sales`）で管理する状態であり、受注はまだ売上・売掛金を発生させていないため対象外。

---

### 2.16. 月次締め（`monthly_closings`）

**得意先×月末日で1レコード（`billings`類似レイアウト）。** 全得意先（`tax_unit`問わず）が対象。

**請求集約（1-1節）との関係**: 月次締めは**請求集約せず、`customer_code`（請求集約元）ごとに個別集計する**。集約するのは`billings`（請求）・`receipts`（入金）・売掛残高のみで、`monthly_closings`では請求集約先の行がグループ合算の残高を持ち、請求集約元の行は自社の売上額と税率別の対価額だけを持つ（前月残高・入金額・消費税額・当月残高・税率別の税額は0。集計に使うときは請求集約元の行を除く。`docs/design_document.md` 29章）。判断理由は `docs/decisions.md` の「マスタ・宛名・請求集約」節。

| カラム | 型 | NULL | 内容 |
|---|---|---|---|
| `closing_date` | `date` | PK | 対象月の**月末日**（例: `2026-02-28`）。集計期間は「月初〜この日付」の暦月 |
| `customer_code` | `varchar(10)` | PK | FK（`customer_code`, `tax_unit`の複合）→ `customers` |
| `tax_unit` | `tinyint` | × | 集計時点の得意先税区分のスナップショット |
| `customer_name` | `nvarchar(60)` | × | スナップショット |
| `previous_balance` | `decimal(15,2)` | × | 前月末売掛残高（＝前月の本テーブルの`closing_balance`。前月の確定行が無ければ元帳の月初残高。請求集約元の行は0） |
| `sales_amount` | `decimal(15,2)` | × | 当月（暦月）売上金額 |
| `receipt_amount` | `decimal(15,2)` | × | 当月（暦月）入金金額 |
| `tax_amount` | `decimal(15,2)` | × | 消費税額。`tax_unit=1`の未確定区間（次回請求締めをまだ通っていない伝票）は仮計算した値（1章参照）。`closing_balance − previous_balance − sales_amount + receipt_amount`で逆算する（判断理由は `docs/decisions.md` の「締め・請求・月次」節。`design_document.md` 29章）。請求集約元の行は0 |
| `closing_balance` | `decimal(15,2)` | × | 当月末売掛残高（`previous_balance + sales_amount + tax_amount - receipt_amount`） |
| `standard_rate_taxable_amount` / `standard_rate_tax_amount` | `decimal(15,2)` | × | 税率別内訳: 標準税率（`tax_category=1`）の対価額・消費税額 |
| `reduced_rate_taxable_amount` / `reduced_rate_tax_amount` | `decimal(15,2)` | × | 軽減税率（`tax_category=2`）の対価額・消費税額 |
| `tax_exempt_amount` | `decimal(15,2)` | × | 非課税（`tax_category=3`）の対価額 |
| `closing_status` | `tinyint` | × | `1`＝確定／`2`＝解除済。**「未締め」はレコードが存在しない状態で表す**（状態値を持たない） |
| `confirmed_at` / `confirmed_by` | `datetime2(3)` / `varchar(10)` | × | 確定日時・確定者 |
| `released_at` / `released_by` | `datetime2(3)` / `varchar(10)` | ○ | 解除日時・解除者。解除は管理者権限のみ |

**CHECK 制約**:

| 制約名 | 条件 |
|---|---|
| `CK_monthly_closings_tax_unit` | `tax_unit IN (1, 2, 3, 4)` |
| `CK_monthly_closings_status` | `closing_status IN (1, 2)` |

**複合FK** `(customer_code, tax_unit)` → `customers`（`UQ_customers_code_tax_unit`）。`billings`/`sales`/`receipts`と同じパターンで、得意先マスタの税区分との整合をDBで強制する。

**締め解除では`billings`と同様に物理削除せず`closing_status`を解除済にする。**

本テーブルは編集ロック条件③（月次締め）の判定元で、`closing_status = 1`（確定）の行が対象になる（判定条件は1章）。

**確定した行は保存値を参照し、再計算しない。**

---

### 2.17. 採番（`slip_number_sequences`）

採番規則は、年度リセットなしの通し連番・採番テーブル方式とする。**伝票種別ごとに1行を永続保持する。**

| カラム | 型 | NULL | 内容 |
|---|---|---|---|
| `sequence_key` | `varchar(30)` | PK | 伝票種別。`order_slip` / `sales_slip` / `receipt_slip` / `detail_receipt` / `billing` / `detail_invoice` |
| `current_value` | `bigint` | × | 現在の採番値。次番は `current_value + 1` |

**採番は伝票登録と同一トランザクション内で行う**（`docs/architecture.md` 6章）。`UPDATE` の行ロックで直列化し、`row_version`（楽観的排他）は持たない。

**売上の採番は税単位ごとに分けず `sales_slip` の1系列とする**（`sales` は税単位を問わず1テーブル）。

判断理由は `docs/decisions.md` の「マスタ・宛名・請求集約」節（採番・伝票番号の項）と「トランザクション・採番・非同期」節。

#### 伝票番号の表記形式

伝票番号の表記は以下とする。

- **接頭辞なし・8桁ゼロ埋め10進**（例: `00000001`）。格納先は `varchar(20)`。
- 8桁を超えると `varchar(20)` の範囲内で9桁以上へ伸びる（上限チェックは置かない）。その場合、文字列ソート順は数値順と一致しなくなる（`"99999999" > "100000000"`）。
- 実装は `src/bmcs_app.Domain/Numbering/SlipNumberFormatter.cs`
  （`SlipNumberKind → sequence_key` の対応、`long → 8桁ゼロ埋め文字列`）、
  採番本体は `src/bmcs_app.Infrastructure/Numbering/SlipNumberSequenceCommand.cs`
  （`UPDATE ... OUTPUT` による同時実行制御）。採番規則・表記を変える場合はこの2ファイルを直接修正する（抽象化していないため）。

#### このテーブルは EF Core で追跡しない

採番は生SQLの `UPDATE` で行い ChangeTracker を経由しない。参照するときは必ず `AsNoTracking()` を使う。

#### 重複禁止の最終防衛線

万一採番が重複しても、`sales`/`orders` 等の複合PK（`(伝票番号, 行番号)`）が
2件目の INSERT を拒否する（明細行番号は両方とも1から始まるため必ず衝突する）。PK を単一列に変えないこと。

---

### 2.18. 状態遷移とカラムの対応（網羅性の確認）

`docs/product-spec.md`「伝票の状態遷移」で定義した全状態が、いずれかのカラムで保持できることを示す。

| 対象 | 状態 | 保持するカラム | テーブル |
|---|---|---|---|
| 受注 | 未売上／一部売上／売上完了／中止 | `order_status`（判定は `order_quantity` と `sales_confirmed_quantity` の比較） | `orders` |
| 売上・軸1 | 未発行／発行済 | `delivery_note_issued_at`（`NULL`＝未発行）＋ `delivery_note_issue_count` | `sales` |
| 売上・軸2 | 未請求／請求済 | `billing_status`。紐付け先は締め請求が `billing_number`、明細請求が `detail_invoice_sales_lines` | `sales` |
| 売上・軸3 | 未消込／一部消込／消込完了 | `settlement_status` ＋ `settled_amount` | `sales` |
| 入金 | 未充当／一部充当／充当完了 | `allocation_status`（充当額は、締め入金は `receipt_allocations.allocated_amount`、明細入金は `detail_receipts.allocated_amount`） | `receipts`、`detail_receipts` |
| 請求データ | 確定／解除済 | `billing_status` ＋ 確定・解除の日時と実施者 | `billings` |
| 明細請求書 | 発行済／取消 | `invoice_status` ＋ 発行・取消の日時と実施者 | `detail_invoices` |
| 月次締め | 未締め／確定／解除済 | `closing_status`（**未締めはレコード不在で表す**。得意先×月末日で1レコード） | `monthly_closings` |
| 伝票の取消 | — | 共通カラムの `is_deleted`（物理削除しない） | 全伝票テーブル |
| 月次締め・請求締めによる編集ロック | — | **カラムを持たず導出**（`customer_code`＋伝票日付の年月 × `monthly_closings`、または`sales.billing_number`が確定済み`billings`を指すか） | — |

**すべての状態カラムはキャッシュ列**であり、関連伝票の登録・取消・訂正と同一トランザクション内で更新する（`docs/architecture.md` 6章。判断理由は `docs/decisions.md` の「締め・請求・月次」節）。

---

## 3. 命名規則・運用

### 3.1. 命名規則

- **テーブル名・カラム名は `snake_case` とする。** C# 側のエンティティクラス名・プロパティ名は PascalCase とし、変換は EF Core の命名変換に任せる（`docs/architecture.md` 10章）。
- **エンティティクラス名は、ドメイン名だけの単純な命名とする: `Sales` / `Receipt`（締め入金） / `Billing`（請求データ。税単位を表す `Invoice` と語が衝突しないよう、ドメイン名は `Invoice` ではなく `Billing`）。** 税単位は `tax_unit` カラムの値で表す（2.8節）。
- **都度得意先の請求・入金は、構造が異なる業務概念として `Detail` を冠して別立てで命名する: `DetailInvoice`（明細請求書）/ `DetailReceipt`（明細入金）。** 締め請求・締め入金とは別テーブル（2.11節・2.13節）。明細請求書と売上明細行の連携テーブルは `DetailInvoiceSalesLine`。
- **ユーザー定義ストアドプロシージャには、プレフィックス `usp_` を付ける。**

### 3.2. DDL・スキーマ変更の運用

- **設計上の正はエンティティクラス定義とし、EF Core のマイグレーション機能は使用しない。** DDL は手書きして `scripts/` に連番SQLとして残し、SQLCMD で適用する（「Code-First」という語は、マイグレーションでDDLを生成する運用と誤解されるため使わない）。
- **スクリプトの構成**: `scripts/` は v1.0 時点のベースライン2本（`000_v1.0_schema.sql`＝全テーブル・制約・インデックス、`000_v1.0_seed.sql`＝採番系列・税率・入金方法・メニュー構成の初期データ）と、それ以降の変更を表す連番SQL（`052_xxx.sql` から）で構成する。本番・開発DBは v1.0 時点でベースライン相当の状態にあり、ベースラインは新規環境の構築にだけ使う。
- **適用済みDDLの管理**: 連番SQLは適用したものを削除・改変しない。スキーマを変更する際は新しい連番ファイルを追加する（戻す変更も新しい連番ファイルで行う）。`slip_number_sequences` に系列（`sequence_key`）を追加するときも、新しい連番SQLで INSERT する。
- **コードとDBの乖離防止**: 仕様変更等でプログラムを修正する際は、対応するライブDB（開発用DB）のテーブル・ストアドプロシージャの変更もコード修正と同一の作業内でSQLCMDを用いて追従させる。乖離が疑われる場合は `sys.columns` / `sys.tables` を SQLCMD で照会し、エンティティ定義と突き合わせて確認する。起動時のスキーマ検証は行わない（起動が遅くなるため）。
- **接続先の環境情報**: `docs/architecture.md` の「開発用データベース環境」を参照。
- **適用済みスクリプトの記録**: 適用履歴テーブルは持たない。適用済みの判定は「適用済みファイルは改変しない」運用と、`sys.tables`／`sys.columns` の照会で行う。環境（開発・本番）ごとに、どこまで適用したかを運用担当が記録に残す（最後に適用した連番と日時）。
- **適用方法**: 適用先のDBを明示し、常に `sqlcmd ... -d <DB名> -C -I -b -i scripts/NNN_xxx.sql` で適用する（`-I` はフィルタ付き一意インデックスに必要、`-b` はエラーで止めるため）。新規環境はベースライン2本の後に連番SQLを番号順に、既存環境は未適用の連番SQLだけを番号順に適用し、飛ばさない。手順は `docs/setup.md` 2章。
- **失敗時の戻し方**: 連番SQLは、1トランザクションで実行するか、再実行しても壊れない作りにする。途中で失敗した場合は、原因を直して同じスクリプトを再実行する。ベースラインは空のDBにしか適用できない（テーブルがあれば中止する）ので、失敗したらDBを作り直す。適用前にバックアップを取り、バックアップからのリストアが最後の手段になる。
- **本番と開発の区別**: 開発用DBは共有のライブDBで、本番DBとは別のサーバ・別の接続文字列を使う。連番SQLは開発DBで先に適用・確認してから、ユーザーの確認を得て本番へ適用する。
- **破壊的スクリプトの禁止**: `reset_test_data.sql`（得意先・商品・伝票等を全削除）と `seed_dev_data.sql`（開発用テストデータ投入）は**本番へ流さない**。`clear_for_delivery.sql`（伝票・取引系マスタを全削除）は本番の納品時に1回だけ実行したもので、再実行しない。実行前に、接続先サーバ・データベース名を必ず確認する。
- **バックアップ・リストア**: 本番のDBサーバ・バックアップ運用は未決定。方針は、日次のフルバックアップ（`BACKUP DATABASE bmcs_db`）を世代管理し、DBサーバとは別の場所にも保管する。SQL Server Express は SQL Server Agent が無いため、Windows のタスクスケジューラ＋`sqlcmd` で実行する。Express は1DBあたり10GBが上限で、超える前にエディションを見直す。DDL の適用・データ補正の前には、その都度バックアップを取る。リストアは、利用者が全員アプリを終了してから行う。

---

## 4. 暫定運用中の項目

DB 設計に直接影響する暫定運用中の項目を挙げる。方針が決まった場合、抽象化していないため該当箇所を直接修正する。

| 論点 | 現在の暫定 | 見直したときに影響する範囲 |
|---|---|---|
| 得意先の支払条件・与信限度額 | 項目を作っていない（設計資料に記載がなく推測になるため。`docs/design_document.md` の確認事項に記載） | `customers` への `ALTER TABLE` で追加 |

# bmcs_app アーキテクチャ

> 実装方針の正となる文書。

---

## 1. プロジェクト構成

**4層＝4プロジェクト。機能（受注・売上・請求…）はプロジェクトではなくフォルダで分ける。**

```
bmcs_app.sln
Directory.Build.props          … 全プロジェクト共通のビルド設定
src/
 ├─ bmcs_app/                  … プレゼンテーション層（WPF, exe）
 │   └─ Views/Menu/            … 機能別フォルダ。ViewModels/ も同じ構成にする
 ├─ bmcs_app.Application/      … 業務処理層
 ├─ bmcs_app.Infrastructure/   … データアクセス層
 └─ bmcs_app.Domain/           … ドメイン層
tests/
 ├─ bmcs_app.Domain.Tests/     … Domain の単体テスト（15章参照）
 └─ bmcs_app.Application.Tests/ … Application・Infrastructure の結合テスト（16章参照）
```

機能ごとに exe も分けない（4章参照）。判断理由は `docs/decisions.md` の「アーキテクチャ・層構成」節。

## 2. 層間の依存方向

**古典的レイヤード（一方向）。** インターフェースによる依存関係の逆転は行わない。

```
Presentation ──► Application ──► Infrastructure ──► Domain
      │                                               ▲
      └───────────────────────────────────────────────┘
```

| プロジェクト | 参照するもの | 役割 |
|---|---|---|
| `bmcs_app.Domain` | なし | エンティティ、enum、消費税計算などの純粋ロジック |
| `bmcs_app.Infrastructure` | Domain | EF Core の `DbContext`・マッピング、端末ローカル設定の読み書き |
| `bmcs_app.Application` | Domain, Infrastructure | 伝票登録・請求締め・入金消込などのユースケース。トランザクション境界を持つ |
| `bmcs_app`（WPF） | Domain, Application | View / ViewModel、DI 構成 |

- **リポジトリのインターフェースは作らない。** Application が `DbContext` を直接使う。
- **DB に依存しない単体テストの対象は Domain に集める**（消費税計算・端数処理・状態判定）。消込・締めは開発用DBに対する結合テストで担保する。

### 規約: Presentation は Infrastructure を参照しない

ViewModel が `DbContext` を直接触らず、DB アクセスは必ず Application 層を経由させる。

**この規約はコンパイラで強制されていない。** `ProjectReference` は推移的に伝播するため、`bmcs_app` の csproj が Infrastructure を参照していなくても、Application 経由で Infrastructure の型が見える。**コードレビューで担保する。**

判断理由（MSBuild で強制しない理由を含む）は `docs/decisions.md` の「アーキテクチャ・層構成」節。

## 2.5. 開発用データベース環境

| 項目 | 値 |
|---|---|
| サーバ | `172.16.3.171` |
| エディション | SQL Server 2022 Express（Windows Server 2022 上） |
| データベース | `bmcs_db` |
| 認証 | SQL 認証 |

接続アカウントは sysadmin（`bmcs_db` だけに権限を絞った専用ログインへの置き換えを推奨）。

## 3. ターゲットフレームワーク

| プロジェクト | TFM |
|---|---|
| `bmcs_app`（WPF） | `net10.0-windows` |
| Domain / Application / Infrastructure | `net10.0` |

- **下位3層には `-windows` を付けない。** WPF の型が下位層に入ることをコンパイラで防ぐ。
- 共通設定（`Nullable=enable`、`ImplicitUsings=enable`、`LangVersion=latest`、null 安全性の警告をエラー扱い）は `Directory.Build.props` に集約する。個別の csproj には TFM とプロジェクト固有の設定のみを書く。

判断理由は `docs/decisions.md` の「アーキテクチャ・層構成」節。

## 4. 複数画面の同時起動

売上入力と受注入力を同時に開くなど、**複数画面の並行利用を前提とする。** 次の2通りをどちらも許可する。

1. **1プロセス・複数ウィンドウ** … メニューから各画面を別ウィンドウとして開く。`App.xaml` の `ShutdownMode="OnLastWindowClose"` により、メインメニューを閉じても他の画面が開いている間はアプリを終了しない
2. **多重起動** … 同じ exe を複数起動する。多重起動の抑止は行わない

同時起動は単一 exe で実現し、機能ごとに exe を分けない。

**`DbContext` はウィンドウごとにスコープを分ける**。

実装は `src/bmcs_app/Services/WindowService.cs` が担う。`IServiceScopeFactory` でウィンドウ1つにつきスコープを1つ作り、`Window.Closed` でスコープを破棄する。**画面を追加する際は必ず `WindowService.Show<TWindow, TViewModel>()` を経由させ、`new` で直接ウィンドウを生成しない。** ウィンドウと ViewModel は `Scoped` で DI 登録する。

`Show<TWindow, TViewModel>(Action<TViewModel>? configure = null)` は `ShowDialog` と同じ位置づけの `configure` コールバックを持つ。呼び出し元の文脈（プレビュー対象の伝票No.等）を ViewModel へ渡すために使う。**`configure` は値を設定するだけに留め、非同期の初期化処理は行わない**（読込は各 `LoadAsync` で、`configure` が設定した値を見て行う）。

**帳票プレビューはこの「複数画面の並行利用」の例外として `ShowDialog`（モーダル）で開く。**

判断理由は `docs/decisions.md` の「アーキテクチャ・層構成」節。

### モーダルダイアログ（選択結果を返す画面）

共通検索モーダルのように「呼び出し元へ選択結果を返して閉じる」画面は、上記 `Show` とは別に `WindowService.ShowDialog<TWindow, TViewModel, TResult>(Action<TViewModel>? configure = null)` を使う。

- `TViewModel` は `src/bmcs_app/ViewModels/DialogViewModelBase.cs` の `DialogViewModelBase<TResult>` を継承する。`CloseWith(TResult? result)` を呼ぶと `Result` を設定し `CloseRequested` イベントを発火する。ViewModel は View を参照しない方針（11章）のため、実際に `Window.Close()` を呼ぶのは `ShowDialog` 側で `CloseRequested` を配線して行う。
- `Show` と同様にウィンドウ1つにつきスコープを1つ作り、`window.ShowDialog()` の完了後（`finally`）にスコープを破棄する。
- `configure` は、呼び出し元の文脈（対象得意先コード等）を ViewModel の生成後・表示前に設定するためのコールバック。
- キャンセル操作は `DialogViewModelBase<TResult>` が提供する `CancelCommand`（`CloseWith(default)`）を使う。呼び出し元は戻り値が `null` かどうかでキャンセルを判定する。
- 命名・配置は10章の規約どおり `Views/Common/{名前}Dialog.xaml` / `ViewModels/Common/{名前}DialogViewModel.cs`（`CustomerSearchDialog`/`ProductSearchDialog` が実装例）。

## 5. 各層の責務

| 層 | 置くもの | 置かないもの |
|---|---|---|
| **Domain** | エンティティ（EF Core の POCO を兼ねる）、enum、消費税・端数処理の計算、状態判定のロジック | DB アクセス、UI、DI、ファイル I/O。**副作用を持つコードを置かない** |
| **Infrastructure** | `DbContext`、Fluent API のマッピング設定、接続文字列の解決、ストアドプロシージャ呼び出し、端末ローカル設定ファイルの読み書き | 業務ルール（どの売上が請求対象か等）、WPF 依存のコード |
| **Application** | ユースケース（伝票登録、請求締め、入金消込…）、**トランザクション境界**、複数テーブルにまたがる整合更新、**帳票のデータ取得**（WPF 型を含まないプレーンな DTO を返す） | 画面の状態、`Window` や `Visibility` などの UI 概念 |
| **Presentation** | View（XAML）、ViewModel（画面状態・入力書式・コマンド）、DI 構成、ウィンドウ管理、**帳票のレンダリング・印刷・PDF出力・プレビュー**（`src/bmcs_app/Reports/`） | 業務ルール、SQL、`DbContext` の直接操作 |

補足:

- **Domain のエンティティを EF Core の POCO として兼用する。** 別途 DTO を作って詰め替えることはしない。
- **権限の制御はメニュー単位のみ。** `MenuTreeBuilder` が社員の権限レベルでメニューを出し分け、画面内・サービス内には権限判定を持たない。権限差が出る操作（請求締め解除・月次締め解除）は別画面（別メニュー項目）に分ける（`docs/decisions.md`）。
- **ViewModel は業務ルールを判断しない。** 「この売上は訂正できるか」の判定は Application 層に問い合わせ、ViewModel はその結果でボタンの有効・無効を切り替えるだけにする。
- **帳票の層配置**: 帳票の方式（`FixedDocument`/`FixedPage`/`PrintQueue`）は `docs/report-spec.md` が正。**帳票のデータ取得（DB読込・税額の組み立て等）は各業務領域フォルダ（10章の規約）の Application サービスが担い、WPF 型を含まないプレーンな DTO（例: `DeliveryNoteData`）を返す。レンダリング（`FixedDocument` の組み立て）・印刷・PDF出力・プレビューは Presentation 層の `src/bmcs_app/Reports/`にまとめて置く**（`Views/`・`ViewModels/`とは別の技術的フォルダ。`Services/`・`Behaviors/`・`Converters/`と同じ位置づけ）。

判断理由は `docs/decisions.md` の「アーキテクチャ・層構成」節。

## 6. トランザクション境界

**Application 層のユースケースメソッド1つ＝1トランザクション。** `SaveChangesAsync()` を呼ぶのは Application 層のみとする。

- **原則: 1ユースケース＝1回の `SaveChangesAsync()`。** EF Core は単一の `SaveChanges` を暗黙のトランザクションで実行するため、明示的なトランザクションは不要。入金登録と売上明細の消込ステータス更新（`docs/database-schema.md` が同一トランザクション内更新を要求）も、同じ `SaveChangesAsync()` にまとめれば満たせる。
- **明示的なトランザクション（`BeginTransactionAsync`）を使うのは次の場合に限る。**
  1. 1回の `SaveChanges` に収まらない処理（請求締めなど、大量データを分割保存する場合）
  2. ストアドプロシージャの実行と EF Core の更新を1つの整合単位にまとめる場合
  3. **伝票番号の採番と伝票登録を1つの整合単位にまとめる場合**（下記）
  4. **キャッシュ列を「書いた内容をDBから読み直して」再計算する場合**（入金消込）。
     `SettlementService.RecalculateForBillingGroupAsync`（`src/bmcs_app.Application/Receipt/`）は、
     入金明細（`receipts`／`detail_receipts`）から得意先の売上明細行の消込キャッシュ列
     （`sales.settlement_status`／`settled_amount`）を毎回全件から再計算する（docs/design_document.md 16章）。
     1ユースケース内で `SaveChangesAsync` を2回呼ぶ（①入金行の保存 → ②
     `RecalculateForBillingGroupAsync` 内部での消込キャッシュ列の保存）。`SettlementService` 自身は
     `BeginTransactionAsync`／`CommitAsync` を呼ばず、呼び出し元が開始した明示トランザクション
     に参加する（`OrderStatusService.ApplySalesQuantityDeltasAsync` と同じ構成）。明示
     トランザクションが開始されていない場合は `InvalidOperationException` を投げる
     （`SlipNumberService.NextAsync` と同じアサーション）。
  5. **導出データを「書いた内容をDBから読み直して」再構築する場合**（入金の訂正）。
     `ReceiptEntryService.UpdateAsync`は、明細行（支払手段の内訳）を更新した直後に
     `receipt_allocations`（請求への充当。導出データ）を全部論理削除して`SaveChangesAsync`を
     1回呼び、その後に`GetOutstandingBillingsAsync`（サーバー側クエリ）で請求残高を
     再取得して新しい充当を組み立てる。1ユースケース内で`SaveChangesAsync`を2回呼ぶ
     （詳細は`docs/design_document.md` 19章）。
- **ViewModel から複数のユースケースを呼んで1つの整合単位にしてはいけない。** 画面から2回呼べば2トランザクションになる。1つの整合単位が必要なら、Application 層にそれを1メソッドとして用意する。
- **伝票番号の採番は、伝票登録と同一トランザクション内で行う。**
  - 呼び出し順は「メモリ上でエンティティグラフを組み立てる → `BeginTransactionAsync` → `SlipNumberService.NextAsync` → 番号を明細行に代入 → `SaveChangesAsync`（1回） → `CommitAsync`」。**画面を開いた時点や入力開始時に採番してはならない。**
  - 同一トランザクション内で複数の採番系列（`SlipNumberKind`）を取得する場合は、**列挙値の宣言順で取得する。**
  - `SlipNumberService.NextAsync` は明示トランザクションが開始されていない場合 `InvalidOperationException` を投げる（`src/bmcs_app.Application/Common/SlipNumberService.cs` 経由で `src/bmcs_app.Infrastructure/Numbering/SlipNumberSequenceCommand.cs` が検証する）。
  - **アンビエントトランザクション（`System.Transactions.TransactionScope`）は使わない。**
  - **`EnableRetryOnFailure`（EF Core の自動リトライ）は使わない。**
- **`DbUpdateConcurrencyException` は Application 層で捕捉し、業務的な意味を持つ結果（「他のユーザーが更新しました」）に変換して返す。** ViewModel に EF Core の例外型を漏らさない。

判断理由は `docs/decisions.md` の「トランザクション・採番・非同期」節。

## 7. EF Core（LINQ）とストアドプロシージャの使い分け

**原則は LINQ。ストアドプロシージャは例外的に使う。**

| | 使うもの | 理由 |
|---|---|---|
| 単票の登録・更新・参照、一覧検索、得意先元帳のマージ | **LINQ** | EF Core を O/R マッパーとして使う方針。元帳はアプリ側の LINQ でマージする（`docs/database-schema.md`） |
| 請求締め・月次締めの一括集計、大量行の一括更新 | **LINQ。実測で遅い場合のみストアドプロシージャ** | LINQ だと全件をメモリに展開する、または N+1 クエリになりうるため |

- **判断の目安は「1回の処理で 1,000 行を超える更新・集計かどうか」。** それ未満は LINQ で書く。目安を超えても、まず LINQ で書いて実測し、実際に遅い場合にストアド化する。**推測でストアドを選ばない。**
- **ストアドに限らず、生SQL全般の呼び出しは Infrastructure 層に置く。** Application からは通常のメソッドとして呼ぶ。
  - 例: 伝票番号の採番（`src/bmcs_app.Infrastructure/Numbering/SlipNumberSequenceCommand.cs`）。`UPDATE ... OUTPUT` による「+1して読む」のアトミック実行で、ストアドプロシージャではないが同じ理由で Infrastructure に置く。
  - `dbContext.Database.SqlQuery<T>()` で `UPDATE ... OUTPUT` のように「派生テーブルの中では書けない」文を実行する場合は、必ず `ToListAsync()` で受け取る。`FirstOrDefaultAsync`/`SingleAsync`/`Take(1)` 等は使わない（EF が派生テーブルに包み、実行時エラーになる）。実装例は `SlipNumberSequenceCommand.IncrementAsync` を参照。
- **ストアドプロシージャは現在無い。** 作る場合は Infrastructure の `StoredProcedures/` に置き、名前に `usp_` を付ける（`docs/database-schema.md`）。追加・変更したストアドは DDL と同様に `scripts/` へ連番 SQL として残す（採番のような生SQLで、テーブル構造の変更を伴わないものは対象外）。
- **SQL ビューは使わない**（`docs/database-schema.md` の元帳方針と同じ理由）。

判断理由は `docs/decisions.md` の「トランザクション・採番・非同期」節。

## 8. 非同期処理の方針

- **DB アクセスは必ず非同期。** `ToListAsync()` / `FirstOrDefaultAsync()` / `SaveChangesAsync()` を使う。同期版は使わない。
- **`.Result` / `.Wait()` / `.GetAwaiter().GetResult()` は禁止。** UI スレッドでのデッドロックを招く。
- **`async void` は禁止**（例外を捕捉できずプロセスが落ちる）。ViewModel のコマンドハンドラは `async Task` にする。WPF のイベントハンドラのみ例外として許容する。
- **`ConfigureAwait(false)` は付けない。** 付ける／付けないを混在させず、統一して付けない。
- **`DbContext` はスレッドセーフではない。** 同一の `DbContext` に対する複数の操作を `Task.WhenAll` で並行実行してはいけない。並行させたい場合はスコープを分ける。
- **`CancellationToken` を呼び出し元から渡して実際にキャンセルさせるのは、長時間処理（請求締め・月次締め・帳票の一括発行）に限る。** 単票の登録・参照ではキャンセル導線をUIに設けない。ただし Application 層の非同期メソッドは `CancellationToken cancellationToken = default` を引数に持たせることを既定のシグネチャとする（`SalesService`／`OrderService`等、全サービス）。
- 1秒を超える可能性のある処理は進捗表示を出す。共通の仕組みは `ViewModelBase.RunBusyAsync`（処理中は `IsBusy` が立つ）を使う。
- **同じ画面のDB操作は `ViewModelBase` のゲートで1つずつ実行する。** `RunBusyAsync` は多重実行を無視し、実行はゲートを通る。処理中表示や多重実行の抑止が要らない照会・検索の入口（コード欄のEnter／Space、商品コードの照会など）は `RunExclusiveAsync` で包み、前の処理が終わるまで待って順番に実行する。ゲートは再入不可なので、`RunBusyAsync`／`RunExclusiveAsync` の中から、これらを経由するコマンドを呼ばない（内部処理は通常のメソッドを呼ぶ）。

判断理由は `docs/decisions.md` の「トランザクション・採番・非同期」節。

## 9. 楽観的排他制御（rowversion）の適用単位

**rowversion は全テーブルの各行に持たせる。** 売上・入金・受注は明細行1テーブル構成（`docs/database-schema.md`）なので、**物理的な適用単位は明細行**になる。

ただし業務上の編集単位は「伝票（同一伝票番号の明細行の集合）」であり、行単位の rowversion だけでは次の2つを検出できない。

1. 自分が変更しなかった明細行を、他のユーザーが変更した
2. 他のユーザーが同じ伝票に明細行を追加・削除した

そのため伝票の訂正では、以下を Application 層の共通処理として実装する。

- **読み込んだ明細行すべてを更新対象に含める。** 値が変わっていない行も rowversion の照合を受けるようにし、上記1を検出する。
- **保存時に伝票の明細行の集合を再取得し、読み込み時点と一致することを確認する。** 一致しなければ他のユーザーが追加・削除したと判断して更新を中止し、上記2を検出する。
- この2つは伝票種別ごとに書かず、**共通処理として1箇所に実装する**
  （`src/bmcs_app.Application/Common/SlipConcurrencyGuard.cs`。`EnsureLineSetUnchanged` が上記2、
  `TouchAll`（監査列を更新するだけで EF Core が該当行を Modified とマークする）が上記1を担う。
  競合は `SlipConcurrencyException` に変換する。受注・売上・入金・明細入金の訂正・取消
  （`OrderService`／`SalesService`／`ReceiptEntryService`／`DetailReceiptEntryService`）が利用する）。

その他:

- **マスタは1レコードが編集単位なので、rowversion がそのまま機能する。** 追加の考慮は不要。
- **請求データ・月次締めは rowversion だけに頼らない。** 「確定済みのものを再確定しない」「解除済みのものを再解除しない」といった状態遷移の前提条件を、更新前に必ず確認する。rowversion は同時更新を検出するだけで、業務的に不正な遷移は防げない。
- 競合を検出したときは、画面に「他のユーザーが更新しました。再読み込みしてください」と表示し、**自動マージや後勝ちでの上書きは行わない**。
- **派生（キャッシュ）列の再計算（`SettlementService.RecalculateForBillingGroupAsync`）では `TouchAll` を使わず、値が実際に変わった行だけを Modified にする。**

判断理由は `docs/decisions.md` の「トランザクション・採番・非同期」節・「入金・消込」節。

## 10. 命名・フォルダ規約

機能フォルダ名は全層で統一する: `Order`（受注）/ `Sales`（売上）/ `Billing`（請求）/ `Receipt`（入金）/ `Ledger`（元帳）/ `Closing`（月次締め）/ `Analysis`（分析・集計）/ `Master`（マスタ）/ `Common`（共通）

| 層 | 規約 |
|---|---|
| Presentation | `Views/{機能}/{画面名}Window.xaml`、`ViewModels/{機能}/{画面名}ViewModel.cs`。モーダルは `{名前}Dialog` |
| Application | `{機能}/{ユースケース名}Service.cs` |
| Domain | `Entities/`、`Enums/`、`Calculations/`（消費税計算など）、`Import/`（取込CSVの解析）、`Numbering/`（伝票番号の書式化） |
| Infrastructure | `BmcsDbContext.cs`、`Configurations/{エンティティ名}Configuration.cs`、`LocalSettings/`、`Numbering/`（採番の生SQL）、`StoredProcedures/`（ストアドを作る場合の置き場所） |

- C# のクラス名・プロパティ名は PascalCase、DB のテーブル名・カラム名は `snake_case`（`docs/database-schema.md`）。変換は Infrastructure 層のマッピング設定で行う。
- 画面の正式名称は `docs/design_document.md` の画面一覧を正とする。

### エンティティ・マッピングの実装方針

- **PascalCase ↔ snake_case の変換は `EFCore.NamingConventions`（`UseSnakeCaseNamingConvention()`）に任せる。** 列ごとに `HasColumnName` を書かない。数字を含む列名（`address1`／`address2` 等）も同じ規約に任せる。
- **テーブル名には `ToTable()` を必ず明示する。** DB のテーブル名は複数形の `snake_case`（`docs/database-schema.md` 2.0節）。
- **ナビゲーションプロパティは持たせない。**
- **ただし FK 関係は `HasOne<TPrincipal>().WithMany().HasForeignKey(...)` で登録する（ナビゲーションプロパティなしで）。** DB 側の FK 制約と対になる形で、全 FK 関係を登録する。
- **監査列は共通基底クラスで重複を排除する。** `TrackedEntity`（`CreatedBy`/`CreatedAt`/`UpdatedBy`/`UpdatedAt`）と、これを継承し `IsDeleted`/`RowVersion` を追加する `AuditableEntity` の2段構成。監査列の Fluent API 設定は共通拡張メソッド（`Configurations/AuditableEntityConfigurationExtensions.cs`）に集約する。**税単位別の共通基底クラス・拡張メソッドは持たない**（`sales`/`receipts`/`billings` は税単位で分けない1テーブル構成で、派生クラスが無い。`docs/database-schema.md` 2.8節）。
- **`decimal` は `HasPrecision(p, s)` を必ず明示する。**
- **`varchar`/`char` 列は `.IsUnicode(false)` を明示する。**
- **`date` 型は C# `DateOnly` にマッピングする。**
- **名前空間 `bmcs_app.Application.Receipt` の配下では、`bmcs_app.Domain.Entities.Receipt` 型を裸で参照できない。** `ReceiptEntity` 等のエイリアスを使う。

判断理由は `docs/decisions.md` の「EF Core マッピング」節。

## 11. MVVM の実装方針

- **`CommunityToolkit.Mvvm` を使う。** `ObservableObject` や `RelayCommand` を自作しない。
- **ViewModel は View を参照しない。** 別ウィンドウを開く操作は、Presentation 層内のウィンドウ管理サービス（`WindowService`）経由で行う。ViewModel が `new SalesWindow()` を書かない。
- **入力の書式（日付・金額のカンマ区切り等）と操作性（Enter でのフォーカス移動等）は共通のスタイル・ビヘイビアで実現する**（12章、13章）。画面ごとに個別実装しない。
- **入力値の形式チェックは ViewModel、業務ルールの検証は Application 層。** 「数値が入っているか」は ViewModel、「この得意先にこの税区分は登録できるか」は Application で判定する。
- **伝票明細行の ViewModel は画面ごとに複製しない。** `ViewModels/Common/SlipLineViewModel.cs` を受注入力・売上入力で共用する。行1つに対する UserControl（`Views/Common/SlipLineControl.xaml`）も同様に共用する。

## 12. 共通UIスタイル

MahApps.Metro を導入し、共通スタイルは `src/bmcs_app/Styles/`、書式整形は
`src/bmcs_app/Behaviors/FormattedTextBoxBehavior.cs`（金額・数量）・`DatePickerInputBehavior.cs`（日付）
に集約する（画面ごとに実装しない。11章参照）。

- **テーマ**: `Light.Blue`（MahApps 標準）。`App.xaml` で `Controls.xaml` / `Fonts.xaml` /
  `Themes/Light.Blue.xaml` を静的にマージする。実行時のテーマ切替は行わないため `ThemeManager` は使わない。
- **フォーカス中の背景色**: `Styles/Colors.xaml` の `FocusedInputBackgroundBrush`（`#FFFFF3C4`）。
  `TextBox` の暗黙スタイルに適用され、全画面で共通に効く。
- **ウィンドウ切替アニメーション**: 全ウィンドウで無効化する。
  画面を追加する際は、各ウィンドウのルート `mah:MetroWindow` 要素に
  `WindowTransitionsEnabled="False"` を必ず付ける（暗黙スタイルでの一括設定は効かない）。
- **日付入力**: 標準 `DatePicker`（`MahApps.Styles.DatePicker` を暗黙適用。全画面デザイン
  統一。TextBox・ComboBox・DatePicker の高さを揃える）を使う。
  **日付を保持する ViewModel プロパティは `DateTime?` で持つ**（時刻成分は必ず `00:00:00` に揃える。
  `string`・`DateOnly?` では持たない）。
  - `beh:DatePickerInputBehavior.IsEnabled` を暗黙 `DatePicker` スタイルに一律設定する
    （`src/bmcs_app/Behaviors/DatePickerInputBehavior.cs`）。8桁ベタ打ち（`20260101` 等）を受け付け、
    内部 `PART_TextBox` の入力を Enter確定／フォーカス離脱時に `yyyy/MM/dd` へ正規化し、
    解釈できない入力は直前の `SelectedDate` の表示へ巻き戻す（値の妥当性検証はしない。11章）。
    `FormattedTextBoxBehavior` と異なりオプトインにしない（13章の「暗黙スタイルで全画面自動適用しない」方針の例外）。
  - `FrameworkElement.Language` を `App.xaml.cs` の `OnStartup` で `ja-JP` に固定する（`DatePicker` の
    表示書式を `yyyy/MM/dd` にするため）。
  - 読み取り専用は `mah:ControlsHelper.IsReadOnly`（`DatePicker` に `IsReadOnly` プロパティは無い）。
    `IsEnabled` は使わない。
- **金額・数量書式**: `AmountTextBoxStyle` / `QuantityTextBoxStyle`。表示はカンマ区切り・
  右揃え、フォーカス中はカンマなしの生数値、blur時に `N{DecimalPlaces}` で再整形する。
  **画面上の数量・金額等の数値は小数点以下を表示しない（`DecimalPlaces`既定値0、`N0`書式による
  四捨五入＝`MidpointRounding.AwayFromZero`）。** 単価等の内部精度（`decimal(15,4)`等）はそのまま
  保持し、画面表示のみ丸める。
  帳票（納品書・請求書・明細請求書）も数量は同様に0桁（`N0`）に統一する。ただし**単価は帳票側のみ
  末尾の0を省いた最大小数4桁（`#,##0.####`）で表示する**（1,000.0000→1,000、12.5→12.5）。
  得意先元帳の単価も同じ書式。
  対象: `DeliveryNoteDocumentBuilder`／`InvoiceDocumentBuilder`／`DetailInvoiceDocumentBuilder`の
  `Quantity.ToString("N0")`、`UnitPrice.ToString("#,##0.####")`、`CustomerLedgerDocumentBuilder`の
  `UnitPrice?.ToString("#,##0.####")`。
- 数値として解釈できない入力はそのまま残す（このビヘイビアは書式のみを担当し、値の妥当性検証は
  ViewModel の責務とする。11章）。
- **入力欄の高さ統一（全画面デザイン統一）**: `TextBox`/`ComboBox`/`DatePicker` の暗黙スタイルに
  共通の `MinHeight`（`Styles/Metrics.xaml` の `InputControlHeight`）と
  `VerticalAlignment="Center"`・`VerticalContentAlignment="Center"` を設定する。`Button` には
  `MinHeight` のみ適用し、`VerticalAlignment=Center` は付けない。

判断理由は `docs/decisions.md` の「UI・入力・キーボード操作」節。

## 13. 共通キーボード操作ビヘイビア

11章の「Enter でのフォーカス移動」「検索モーダル・明細一覧の行選択・確定」は、
以下の2つの添付ビヘイビア（`src/bmcs_app/Behaviors/`）で実現する。

- **`EnterKeyNavigationBehavior`**: `IsEnabled` を画面ルート要素に付けると、`TextBox` にフォーカスが
  ある状態での `Enter` を次項目へのフォーカス移動として扱う（`Tab` と同じ挙動）。`TextBox` 以外
  （`Button` 等）では反応しないため、既定の `Enter` 挙動と衝突しない。
- **`RowActivationBehavior`**: `Command` を `ListBox`/`ListView`/`DataGrid` 等の `Selector` 系コントロールに
  付けると、行選択中に `Enter` を押したときに選択中の行を引数としてコマンドを実行する。
  上下矢印キーによる行選択自体は `Selector` の既定動作であり、追加実装はしていない。
  「転記」の具体的な処理（選択行のデータをどこにどう反映するか）は画面固有のコマンド実装に委ねる。
- **両ビヘイビアともオプトイン。** `FormattedTextBoxBehavior` と同様、暗黙スタイルによる全画面自動適用は
  行わない。使う画面のルート要素・対象コントロールに明示的に設定する。
  - **例外: `DatePickerInputBehavior` は暗黙 `DatePicker` スタイルで全画面一律適用する**（12章）。
- **コマンド実行前の入力確定（全画面共通）**: `App.xaml.cs` の `OnStartup` でクラスハンドラを登録し、
  フォーカス中の `TextBox` の `Text` バインディングを `UpdateSource()` で確定させる。
  - `Window` の `PreviewKeyDown`: `F1`〜`F12` の押下時。`F10`（保存）等の `KeyBinding` より先に走る。
  - `ButtonBase` の `Click`: ボタンのクリック時。ボタンのコマンドより先に走る。ファンクションキーボタン
    （`FunctionKeyButtonStyle`）は `Focusable=False` でクリックしてもフォーカスが移らないため必要。
  - これにより、入力欄にカーソルを置いたままファンクションキーまたはボタンで保存しても、編集中の値でコマンドが実行される。

判断理由は `docs/decisions.md` の「UI・入力・キーボード操作」節。

## 14. 現在操作中の社員コードの解決（ICurrentEmployeeContext）

全テーブルの監査列（`created_by`/`updated_by`）は社員コードを必須で持つ。
`src/bmcs_app.Application/Common/ICurrentEmployeeContext.cs`（`EmployeeCode` プロパティのみ）が
現在操作中の社員コードを返し、実装は `StartupArgsCurrentEmployeeContext` である。ショートカット引数の
1つ目を社員コードとして扱う（`App.xaml.cs` の `OnStartup` が `e.Args` を受け取り、
`ApplicationServiceCollectionExtensions.AddApplication(services, configuration, startupArgs)` へ渡す）。
引数が渡されない、または空白の場合は `0` とする。

社員コードの実在確認・権限レベルの取得は、ここでは行わない。実際に使う側（メインメニュー画面）が
`EmployeeService.GetByCodeAsync` を通じて解決する。存在しない社員コードが渡された場合は
権限レベル0（メニュー項目が1つも表示されない）として扱う。

## 15. 単体テストの構成

- **対象は Domain の純粋ロジックのみ**（2章）。DB アクセスを伴う処理は結合テストで担保する（16章）。
- **構成**: `tests/{テスト対象アセンブリ名}.Tests/`（例: `tests/bmcs_app.Domain.Tests/`）。
  テスト対象への `ProjectReference` のみを持つ。
- **フレームワークは xUnit v2。** `dotnet new xunit` の既定構成（`Microsoft.NET.Test.Sdk` /
  `xunit` / `xunit.runner.visualstudio` / `coverlet.collector`）をそのまま使う。
- **`Directory.Build.props` のカーブアウトは作らない。** ルートの設定（`Nullable`/`ImplicitUsings`/
  `WarningsAsErrors=nullable`）がそのまま継承される。テストプロジェクトの csproj には
  `TargetFramework`（Domain と同じ `net10.0`、`-windows` は付けない）とテスト固有の設定のみ書く。
- **実行**: プロジェクト単位で実行し、`bmcs_app.sln` 単位では実行しない。コマンドは `docs/setup.md` 4章。
- **テストメソッド名は日本語。**

判断理由は `docs/decisions.md` の「テスト」節。

## 16. 結合テストの構成

伝票番号の採番（同時登録でも採番が重複しない）・消込・締めなどの結合テストをここに集約する。

- **構成**: `tests/bmcs_app.Application.Tests/`。単一アセンブリの単体テストではなく、
  Application・Infrastructure・実機 SQL Server を縦串で検証するため、15章の
  `tests/{アセンブリ名}.Tests/` とは性質が異なる（**開発用DBへの接続が前提で、繋がらなければ
  落ちる**）が、命名は既存規約を踏襲する。
- **DI配線ごと検証する。** `ApplicationServiceCollectionExtensions.AddApplication` を通して
  サービスを解決する（`DevDatabaseFixture`、`tests/bmcs_app.Application.Tests/DevDatabaseFixture.cs`）。
  モックは使わない。
- **接続文字列**: `src/bmcs_app` と同じ（`docs/setup.md` 3章）。
- **テスト分離**: 実キー（`order_slip` 等）の `current_value` は変更しない。
  - 並列採番の重複・欠番なしを検証するテストのみ、`"__test_slip_number"` という
    業務キーと衝突しない使い捨てキーを使い、コミットする。
    フィクスチャが `InitializeAsync`/`DisposeAsync` で冪等に作成・削除する。
  - それ以外のテストは実キーを使うが、`BeginTransactionAsync` → 検証 → `RollbackAsync` で
    DBを無変化に保つ。
  - 並列実行するテストは、タスクごとに独立したスコープ（＝独立した `DbContext`）を使う。
  - 自前で `BeginTransactionAsync`→`SaveChangesAsync`→`CommitAsync` を行うユースケース
    （新規登録・訂正・取消系のサービス）を呼ぶテストは、使い捨てデータ（`__` 接頭辞のキー）を
    コミットし、`finally` で物理削除する。
    トランザクションを開始しないメソッド（`SettlementService`）は、外側を包んで `RollbackAsync` する方式が使える。
  - 生SQL・`ExecuteUpdateAsync` で行を書き換えた後に同じ `DbContext` でユースケースを呼ぶ場合は、
    間に `ChangeTracker.Clear()` を挟む。
- **実行**: `docs/setup.md` 4章（15章と同様プロジェクト単位）。

判断理由は `docs/decisions.md` の「テスト」節。

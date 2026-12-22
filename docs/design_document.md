# bmcs_app 設計資料（画面・機能ごとの設計と未確定事項）

> 画面・機能ごとの設計（要点一覧と章別の実装方針）と、DB以外の未確定事項をまとめる。データベースに関する情報は `docs/database-schema.md` に記載する（本資料には書かない）。
>
> 画面は名称で参照する。

## 目次

- [1. やりたいことの要点（画面ごと）](#1-やりたいことの要点画面ごと)
- [2. 未確定事項（確定したら該当章へ反映する）](#2-未確定事項確定したら該当章へ反映する)
- [3. 共通検索モーダルの実装確定事項](#3-共通検索モーダルの実装確定事項)
- [4. 受注入力の明細行グリッド](#4-受注入力の明細行グリッド)
- [5. 受注入力画面](#5-受注入力画面)
- [6. 売上入力画面](#6-売上入力画面)
- [7. 受注の状態遷移](#7-受注の状態遷移)
- [8. 売上入力画面の拡張](#8-売上入力画面の拡張)
- [9. 請求締め処理](#9-請求締め処理)
- [10. 締め解除処理](#10-締め解除処理)
- [11. 明細請求書発行](#11-明細請求書発行)
- [12. 明細請求書の取消](#12-明細請求書の取消)
- [13. 請求フェーズの構造上の制約](#13-請求フェーズの構造上の制約)
- [14. メインメニュー画面](#14-メインメニュー画面)
- [15. ジャーナル系画面の伝票No入力欄の挙動](#15-ジャーナル系画面の伝票no入力欄の挙動)
- [16. 入金消込サービスの実装](#16-入金消込サービスの実装)
- [17. 入金入力画面の実装](#17-入金入力画面の実装)
- [18. 明細入金画面の実装](#18-明細入金画面の実装)
- [19. 入金の取消・訂正の実装](#19-入金の取消訂正の実装)
- [20. 消込キャッシュの整合性](#20-消込キャッシュの整合性)
- [21. 得意先元帳・現在残高](#21-得意先元帳現在残高)
- [22. 帳票基盤・納品書の実装](#22-帳票基盤納品書の実装)
- [23. 請求書・明細請求書の実装](#23-請求書明細請求書の実装)
- [24. 受注の訂正](#24-受注の訂正)
- [25. ジャーナル系の日付制限](#25-ジャーナル系の日付制限)
- [26. 受注入力の過去伝票複写](#26-受注入力の過去伝票複写)
- [27. 入金方法マスタ](#27-入金方法マスタ)
- [28. 請求集約の設計](#28-請求集約の設計)
- [29. 月次締め処理](#29-月次締め処理)
- [30. コピー機売上CSV取込](#30-コピー機売上csv取込)
- [31. クエリ実行](#31-クエリ実行)
- [32. 得意先／商品／単価・掛率マスタ](#32-得意先商品単価掛率マスタ)
- [33. 担当者別売上・粗利](#33-担当者別売上粗利)
- [34. 得意先別・商品別売上・粗利](#34-得意先別商品別売上粗利)
- [35. 消費税率マスタ](#35-消費税率マスタ)
- [36. 仕入先マスタ](#36-仕入先マスタ)
- [37. 仕入先／商品／原価マスタ](#37-仕入先商品原価マスタ)
- [38. 商品マスタExcel取込](#38-商品マスタexcel取込)
- [39. 得意先マスタExcel取込](#39-得意先マスタexcel取込)
- [40. コピー機マスタExcel取込](#40-コピー機マスタexcel取込)
- [41. 得意先／商品／単価・掛率マスタExcel取込](#41-得意先商品単価掛率マスタexcel取込)
- [42. 仕入先マスタExcel取込](#42-仕入先マスタexcel取込)
- [43. 社員マスタExcel取込](#43-社員マスタexcel取込)

---

## 1. やりたいことの要点（画面ごと）

| 画面 | 目的 |
|---|---|
| メインメニュー | 起動時パラメータで渡された社員コードから権限を判定し、その権限に応じてメニューを出し分け、各機能へ遷移 |
| 受注入力 | 注文を仮伝票として先行登録。入荷・在庫引当ができるまでは売上（売掛金）を発生させない（引当数量の扱いはproduct-spec.md共通業務ルール6を参照）。過去伝票の複写入力にも対応（26章）。店頭在庫数は表示しない（在庫管理はスコープ外） |
| 売上入力 | 都度売上・受注からの売上確定・返品/値引を扱い、納品書を発行。過去伝票の複写入力にも対応 |
| 入金入力（締め） | 締め得意先の入金を登録し、古い請求から自動で消込。振込手数料は入金方法「振込手数料」の行で登録する |
| 明細入金 | 都度得意先向け。売上伝票 or 明細請求書を指定してピンポイント消込。伝票単位（都度）の得意先は売上伝票をまるごと指定する（一部入金不可・明細請求書の指定なし） |
| 請求締め処理 | 締め対象得意先の期間内売上・入金を集計して請求データを確定し、請求書を一括発行 |
| 締め解除処理 | 管理者権限のみ。確定済み請求データを解除済にし、売上の請求状態を未請求へ戻す。**請求締め処理とは別画面（別メニュー項目）とする**（画面内アクションではなく画面分離で権限差を表現する） |
| 明細請求書発行 | 都度得意先（内税明細単位）の「未発行かつ未入金」の売上をまとめて選び、宛名を都度書き換えて1枚の請求書を発行。伝票単位（都度）の得意先は対象外 |
| 得意先元帳 | 得意先ごとの売上・入金明細と残高推移を時系列表示。現時点のリアルタイム残高も常時表示。伝票プレビューは`readOnly`モードの売上/入金画面を再利用（プレビュー専用の別画面は用意しない。21-6章参照） |
| 月次締め処理 | 全得意先の月次売掛残高を集計・確定（確定後はロックされ編集不可） |
| 月次締め解除処理 | 管理者権限のみ。確定済み月次締めを解除済にする。**月次締め処理とは別画面（別メニュー項目）とする**（締め解除処理と同じ理由） |
| 売上・粗利分析 | 暦月単位の売上・原価・粗利を、担当者別（33章）・得意先別・商品別・仕入先別（34章）のタブで切り替えて都度集計・表示（保存しない）。メニューは「分析」 |
| 納品書一括発行 | 納品書未発行の売上を伝票日付の期間で一覧し、選択した伝票の納品書をプレビューなしで連続印刷して発行記録を付ける（22-3章） |
| 共通検索モーダル | 得意先・商品の検索モーダル。商品検索は「マスタから」「過去の取引履歴から」の2軸、最大6件を伝票へ一括転記。マスタ軸は商品コード・名称・カナ・JANコードが検索対象 |
| マスタ管理 | 得意先・商品・銀行・**入金方法（27章）**・コピー機（30章）・得意先／商品／単価・掛率（32章）・**仕入先（36章）**・**仕入先／商品／原価（37章）**・社員・**自社情報（適格請求書発行事業者の登録番号等）**の各種マスタ管理 |
| システム管理 | プリンタ設定（保存先はproduct-spec.md参照）、メニューマスタ管理（14章）、クエリ実行（31章）、消費税率マスタ管理（35章）、商品マスタExcel取込（38章）、得意先マスタExcel取込（39章）、コピー機マスタExcel取込（40章）、得意先／商品／単価・掛率マスタExcel取込（41章）、仕入先マスタExcel取込（42章）、社員マスタExcel取込（43章） |

---

## 2. 未確定事項（確定したら該当章へ反映する）

**未確定事項の入口はこの章**。種類ごとの所在は次のとおり。

| 種類 | 所在 |
|---|---|
| DB設計以外の未確定事項 | この章（下記） |
| DB設計に影響する暫定運用中の項目（支払条件／与信限度額） | `docs/database-schema.md` 4章 |
| 採用理由の記録が無い設計判断 | `docs/decisions.md` 末尾の「要確認（理由の記録が無い項目）」 |

以下はDB設計以外の未確定事項。

- **在庫・発注との連携インターフェース**: スコープ外だが「連携する部分は考慮」という方針のみ確定。実際にどのような形で連携するか（DB直接連携／API／ファイル連携等）、受注入力画面の「発注データへ回す」ボタンが具体的に何をすべきかは未定義。
- **得意先マスタの支払条件・与信限度額の要否**: `docs/database-schema.md` 4章参照。

---

## 3. 共通検索モーダルの実装確定事項

- **商品検索モーダル「過去の取引履歴から」の対象データ**: 売上のみ（`sales`）。`orders`（受注）は対象外。
- **履歴から転記する単価**: 履歴行の単価（過去の実売価格）。「マスタから」軸は商品マスタの単価。
- **仕入先・原価（商品検索の時点で決まる）**: 「マスタから」軸は商品マスタに仕入先別原価を LEFT JOIN した一覧で、有効な原価行がある商品は仕入先ごとの行のみ、無い商品は仕入先なし（標準原価）の1行。商品コード → 仕入先コードの順に並べ、仕入先のコード・名称も検索対象にする。列は仕入先・原価を持つ。選んだ行の仕入先とその原価が明細へ転記される（詳細は `docs/database-schema.md` 2.2節）。「過去の取引履歴から」軸は前回の売上行の仕入先を使い、原価は現在の原価マスタから解決する（有効な原価が無ければ仕入先なし・標準原価）。履歴は商品×仕入先ごとの最新行を1行にする。
- **一括転記のカゴ**: 同じ商品でも仕入先が違えば別の行として積める（仕入先ごとに原価が違うため）。同じ商品・同じ仕入先の重複は拒否する。
- **履歴軸の得意先スコープ**: 呼び出し元画面で選択済みの得意先のみ。得意先が未選択の場合は履歴タブを無効化し、「先に得意先を選択してください」と案内する。
- **履歴軸はカナ検索非対応**: 売上テーブルに商品カナ列がないため。「マスタから」軸のみコード・名称・カナ・JANコード・規格で検索できる。
- **既知の制約（性能）**: 得意先・商品検索とも、マスタ全件をロードしたうえでのメモリ内絞り込み。商品検索の「マスタから」は、表示を先頭1,000件（商品→仕入先の順）までに制限し、超えたときは検索欄の横に「絞り込んでください」と案内する。同じ上限と案内は、件数が多くなりうる得意先検索・商品検索（商品マスタ向け）・機番検索・伝票検索の各モーダルにも適用する（`SearchResultLimit`。伝票検索は新しい順の先頭）。件数が少ない担当者・銀行口座・入金方法・仕入先の検索には適用しない。ロード自体が重くなる規模になったら、両方まとめてサーバ側絞り込みに変更する。

判断理由は `docs/decisions.md` の「アーキテクチャ・層構成」節（全件ロード）・「UI・入力・キーボード操作」節（1,000件の上限）。

---

## 4. 受注入力の明細行グリッド

- **単価の初期値転記**: 商品を選ぶと、①得意先／商品／単価マスタ → ②得意先／商品／定価掛率マスタ（商品マスタの定価×掛率。定価が0なら0）→ ③商品マスタ（得意先の税区分〔`tax_unit`〕に応じた外税単価／内税単価）の順に検索した単価が単価欄に入る。以後は手入力で上書きできる。各マスタの仕様・計算方法は `docs/database-schema.md` 2.2節・2.6-3節・2.6-4節（マスタ行と税率の取得は `UnitPriceService`〔Application〕が得意先・伝票日付ごとに1回で行い、商品ごとの決定は `IUnitPriceCalculator`〔`src/bmcs_app.Domain/Calculations/`〕が行う。得意先を変えても入力済みの行の単価は再計算しない）。商品検索モーダルのマスタ軸も同じ判定で単価列を表示し、単価列ヘッダ（「単価(税抜)」／「単価(税込)」）で転記元を明示する。
- **商品名の手入力**: 商品を選んだ後は、商品名欄をマウスで選んで手入力で上書きできる（Tab/Enterのカーソル移動順には含めない）。変更を確定する（欄を離れる）と、商品名の末尾に「.」を付けて、マスタのままの名称と区別できるようにする。すでに末尾が「.」なら重ねて付けず、空にした場合は元に戻す。商品名は200文字までなので、「.」を付けると超える場合は本文を切り詰める。受注で変えた商品名は売上化でもそのまま引き継ぐ（スナップショットのため）。商品を選び直すとマスタの名称に戻る。
- **明細行 ViewModel は受注・売上で共用する**: `src/bmcs_app/ViewModels/Common/SlipLineViewModel.cs` を受注入力・売上入力の両方から使う。専用画面ごとにコピーは作らない。
- **レイアウト・キー操作**: 受注入力と売上入力で共通の明細行パターンを使う。
  - 列幅（左から）: 行番号36 / 商品コード110 / 商品名可変 / 区分68（売上入力のみ。受注入力は空欄）/ 数量72 / 単価88 / 仕入先110 / 原価80 / 定価80 / 金額96 / 税率56 / 行摘要130 / 削除28。列ヘッダは受注入力・売上入力の各画面にも同じ幅で置く。
  - 商品コード欄で `Space` → 商品検索モーダルを開く、`Enter` → 入力済みコードで直接引き当てる。
  - **仕入先欄**（表示のみ。編集不可）: 商品検索モーダルで選んだ行の仕入先の名称が入る（長い名称は省略表示し、ツールチップに全文を出す。コードは表示しない）。仕入先を変えたいときは商品を選び直す（検索リストの仕入先別の行から選ぶ）。仕入先を持たない行（標準原価）は空欄。仕入先欄は Tab／Enter のカーソル移動順に含めない。
    - **商品コードの直接入力（`Enter`）**は検索モーダルを通らないため、商品の主仕入先とその原価（なければ標準原価）にする。
    - **受注から売上化・過去伝票の複写・訂正の読込**では、保存済みの仕入先と原価をそのまま引き継ぎ、解決し直さない（仕入先が無効化されていても表示し、そのまま保存できる）。
  - 定価は表示のみ（編集不可）。商品マスタの定価（税抜）を参考に出す。伝票には保存せず、商品の選択時と保存済み明細の読込時（受注から売上化・複写・訂正）に商品マスタの現在値を引く。内税の得意先でも税抜のまま出す。
  - 原価・金額・税率は表示のみ（編集不可）。原価は商品の選択でだけ決まる。金額は `数量×単価` を得意先の端数区分で1円に丸めた値（`ConsumptionTaxCalculator.CalculateLineAmount`）。
  - 商品検索モーダルの一括転記（最大6件）は、1件目を呼び出した行へ、残りは後続の空行を埋める／なければ直後に挿入する。転記後は常に末尾に空行を1行維持し、確定後は数量欄へフォーカスを移す。

---

## 5. 受注入力画面

ツールバー・ヘッダー・明細・フッター集計・StatusBarで構成する。この構成の項目のうち、`orders` エンティティに列がない、または機能自体が未実装のものは、**枠（コントロール）だけ用意し `IsEnabled="False"` で使用不可にしている**（非表示にはしない）。

| 項目 | 状態 | 理由 |
|---|---|---|
| 受注日付・得意先（コード+名称、Space/Enter対応）・明細行・フッター集計・保存(F10)・新規(F3) | **実装済み** | `orders` の列に対応する |
| フッターの粗利 | **実装済み** | 粗利（税抜金額 − 原価×数量の合計）がマイナスのとき赤字で表示する（`IsGrossProfitNegative`）。0は通常色 |
| 受注No. | 新規入力時は採番前のため空欄（ウォーターマーク「自動採番（SPACEで検索）」）で、**採番は保存時にトランザクション内で1回だけ**行う。既存受注は、受注No.を入力して`Enter`で読み込むか、`Space`で伝票検索モーダル（8-0章）から選ぶ（読み込み・修正・複写は24章・26章） | 採番は保存時にトランザクション内で1回だけ行う方針（`docs/architecture.md` 6章）であり、画面を開いた時点や入力中に採番しない |
| 得意先名の編集 | **実装済み**。得意先コード検索後、名称を直接書き換えられる（宛名の都度書き換え方式。`sub_customer_id`行を参照） | 学校のクラス・先生等の宛名の柔軟性を、子得意先マスタではなく名称欄の都度上書きで実現する |
| 得意先名の編集（諸口得意先） | **未実装** | `Customer` に「諸口」相当のフラグがない |
| 担当者（コード＋名称） | **実装済み** | その受注自体の担当者を `orders.employee_code` に保存する（任意項目。伝票単位の値として全行に複写）。得意先を選ぶと得意先マスタの営業担当（`Customer.SalesEmployeeCode`）が初期値として入り、修正できる。コード欄は `Space` で社員マスタの検索モーダル、`Return` で社員コードの直接照会（無効化された社員は入力できない）。訂正でも変更できる。過去伝票の複写では複写元の担当者を引き継ぐ。なお画面右上の「営業担当」は得意先マスタの営業担当の表示で、伝票の担当者とは別概念 |
| 摘要（伝票摘要） | **実装済み** | ジャーナル系テーブル（`sales`／`receipts`／`detail_receipts`／`orders`）に `slip_remarks` 列があり、同一伝票の全明細行に複写して保存する（`docs/database-schema.md` 1章） |
| 行摘要（明細行摘要） | **実装済み** | `line_remarks` 列に保存する。`src/bmcs_app/Views/Common/SlipLineControl.xaml` の行摘要 TextBox は売上入力とも共用する |
| 受注状態バッジ | **実装済み**。新規入力中は「未売上」、既存受注を読み込んだ場合は読込内容の受注状態（未売上／一部売上／売上完了／中止）を表示する | 状態遷移ロジックは`OrderStatusService`（7章）、既存受注の読み込みは8-1章・24章 |
| 前の受注／次の受注（ナビゲーション） | **実装済み** | 受注No順（論理削除除外）に移動する。画面を開いた直後・新規状態は「最新伝票の次」の位置で、「次」は使用不可・「前」で最新伝票を表示する。先頭伝票の表示中は「前」が使用不可。最新伝票で「次」を押すと新規状態に戻る |
| 中止（F8） | **実装済み**。読み込んだ既存受注を`OrderStatusService.CancelSlipAsync`で伝票単位に中止する（7章）。物理削除はしない | 伝票は物理削除しない方針（取消は`is_deleted`または状態で表す）のため、F8は物理削除ではなく中止として動作する。既存受注を読み込んでいて中止済みでない場合のみ有効 |
| `sub_customer_id`（宛名） | **入力欄なし** | 画面項目として扱わない。宛名は得意先名称欄（`CustomerName`）の都度書き換えで扱う。`sub_customer_id`列は残すが、入力欄は作らず参照・更新する処理もない（判断理由は `docs/decisions.md` の「マスタ・宛名・請求集約」節） |

実装ファイル: `src/bmcs_app.Application/Order/OrderService.cs`（新規登録ユースケース。採番と登録を同一トランザクションで行う）、`src/bmcs_app/ViewModels/Order/OrderEntryViewModel.cs`、`src/bmcs_app/Views/Order/OrderEntryWindow.xaml`。

過去伝票の複写入力は26章を参照。

`src/bmcs_app/Behaviors/EnterKeyNavigationBehavior.cs` は、Enterキーで次項目へフォーカス移動する処理を `PreviewKeyDown`（トンネリング）でコンテナに実装しているため、`TextBox.InputBindings` に一致する `Enter` の `KeyBinding` がある場合はフォーカス移動を行わない。同ビヘイビアを使う全画面に共通の挙動（判断理由は `docs/decisions.md` の「UI・入力・キーボード操作」節）。

---

## 6. 売上入力画面

受注入力画面（5章）と同じ構成で実装している。スキーマ上存在しない項目は枠のみ用意し無効化している。都度売上の直接入力に加え、受注からの売上確定・返品値引・過去伝票の複写・訂正・取消を扱う（8章）。

| 項目 | 状態 | 理由 |
|---|---|---|
| 売上日付・得意先（コード+名称、Space/Enter対応）・明細行・フッター集計・保存(F10)・新規(F3) | **実装済み** | `sales` の列に対応する。明細行は`SlipLineViewModel`を受注入力と共用する |
| フッターの粗利 | **実装済み** | 粗利（税抜金額 − 原価×数量の合計）がマイナスのとき赤字で表示する（`IsGrossProfitNegative`）。0は通常色 |
| 得意先名称の上書き | **実装済み**（TwoWay、保存は`this.CustomerName`） | 宛名の都度書き換え方式。受注入力画面と同じ仕組み |
| 受注No. | **実装済み**。`Space`で受注検索モーダル、`Return`で受注No.直接読込（8-1章） | `sales.order_slip_number`／`order_line_number`列で受注行に紐付ける |
| 請求状態・消込状態の表示 | **実装済み**。新規入力中は固定表示「未請求」「未消込」、既存伝票を読み込んだ場合は実際の状態を表示 | 新規登録では`BillingStatus=Unbilled`／`SettlementStatus=Unsettled`が常に正しい。請求状態・消込状態の枠は、伝票の状態カラム（`BillingStatus`／`SettlementStatus`）に対応させている |
| 編集ロック（保存/取消の無効化） | **実装済み** | ロック判定は請求締め・月次締め・入金済み等に基づき、既存伝票の読み込み時に行う（8-4章）。新規伝票は定義上ロック対象外 |
| 印刷（F11） | **実装済み**。既存伝票を読み込んでいる場合のみ有効（納品書）。新規保存の直後は発行確認ダイアログから印刷する | 帳票エンジンはWPF FixedDocument方式（`docs/report-spec.md`） |
| 前の売上／次の売上（ナビゲーション） | **実装済み** | 売上No順に移動する。挙動は受注入力画面と同一 |
| 削除（F8。伝票の取消） | **実装済み**。読み込んだ既存売上を`SalesService.CancelSlipAsync`で取消す。編集ロック中は無効 | 物理削除はせず、`is_deleted`で取消を表す（8-4章） |
| 担当者 | **実装済み** | その売上自体の担当者を `sales.employee_code` に保存する（任意項目。受注入力画面と同じ入力方法・初期値）。受注を参照して売上化するときは受注の担当者を引き継ぐ。1つの売上に複数の受注を読み込んだ場合は、最初に読み込んだ受注の担当者を採用し、2件目以降で担当者が異なれば値を変えずにステータスバーへ警告を出す。受注側が未設定なら得意先の営業担当（初期値）のままにする。納品書には印字しない |
| 摘要・行摘要 | **実装済み** | `sales.slip_remarks`／`line_remarks`に保存する |

### 保存時の税額確定ロジック

**税額カラムの分岐処理は`SalesTaxAmountAssigner`（`src/bmcs_app.Domain/Calculations/SalesTaxAmountAssigner.cs`）に一本化し、`SalesService.CreateAsync`から呼ぶ。** ViewModelには置かない。得意先の税区分（`tax_unit`）に応じて次のように確定する（DBのCHECK制約`CK_sales_tax_amount_by_tax_unit`と対応）。

- 請求単位（1）: `slip_tax_amount`／`tax_amount`ともにNULL（請求締め時に一括計算するため）
- 伝票単位（2）: 伝票全体で1回だけ計算した`slip_tax_amount`を全行に複写（`tax_amount`はNULL）
- 内税明細単位（3）: 明細行ごとに`tax_amount`を確定（`slip_tax_amount`はNULL）
- 伝票単位（都度）（4）: 伝票単位（2）と同じ（伝票全体で1回だけ計算した`slip_tax_amount`を全行に複写）

同じ分岐は受注からの売上確定・返品値引・複写入力・訂正（8章）でも必要になるため、`sales`への書き込み口である`SalesService`を必ず経由させることで、どの経路でも正しい税額が確定するようにしている。`BillingNumber`は`SalesTaxAmountAssigner`では扱わず、新規登録専用の`SalesService.CreateAsync`が無条件にNULLを設定する（既存の請求紐付けを消してしまう経路が訂正にはないようにするため）。

実装ファイル: `src/bmcs_app.Application/Sales/SalesService.cs`、`src/bmcs_app.Domain/Calculations/SalesTaxAmountAssigner.cs`、`src/bmcs_app/ViewModels/Sales/SalesEntryViewModel.cs`、`src/bmcs_app/Views/Sales/SalesEntryWindow.xaml`。メインメニューへの導線はメニュー構成マスタ駆動（`screen_key="sales_entry"`）。

---

## 7. 受注の状態遷移

`orders.order_status`（未売上／一部売上／売上完了／中止）と`sales_confirmed_quantity`を更新する処理は、サービス層（`OrderStatusService`）が担う。売上登録・取消からの呼び出しは8-1章、受注入力画面の既存受注の読み込みと中止(F8)は5章・8章・24章を参照。

### 仕様

1. **中止（`OrderStatus.Cancelled`）は終端状態で、解除しない**（`docs/product-spec.md`の遷移定義。誤って中止した場合は新規に受注を入力し直す）。
2. **中止の操作単位は伝票単位のみ。** 明細行単位の中止APIは無い。

判断理由は `docs/decisions.md` の「編集ロック・取消」節（受注）。

### 実装構成

- **`src/bmcs_app.Domain/Calculations/OrderStatusCalculator.cs`**: `Determine(orderQuantity, salesConfirmedQuantity)` で状態を判定する純粋関数。副作用なし。`Cancelled`はここでは導出しない（中止は終端状態のため）。
- **`src/bmcs_app.Application/Order/OrderStatusService.cs`**: 新規登録専用の`OrderService`とは責務を分ける。
  - `ApplySalesQuantityDeltasAsync`: 正のデルタ＝売上化、負のデルタ＝売上取消（逆遷移）を1メソッドで扱う。**トランザクションを開始せず`SaveChangesAsync`も呼ばない**（呼び出し元の売上登録・取消ユースケースが、伝票登録と同一の`SaveChangesAsync`1回に含めて保存する。`docs/architecture.md`6章）。呼び出し時に明示トランザクションが開始されていなければ`InvalidOperationException`（`SlipNumberSequenceCommand`と同じ理由）。受注数量超過・マイナス残・中止済み行への売上化・存在しない行・デルタの重複指定は`OrderOperationException`。
  - `CancelSlipAsync`: 伝票単位の中止。単独のユースケースとして`SaveChangesAsync`を1回呼ぶ。売上完了済みの明細行を含む受注・既に中止済みの受注は`OrderOperationException`。`SalesConfirmedQuantity`は変更しない（分納済みの実績を残す）。

`ApplySalesQuantityDeltasAsync`は`SalesService`が売上登録・取消と同一トランザクション・同一`SaveChangesAsync`から呼ぶ（8-1章）。

---

## 8. 売上入力画面の拡張

売上入力画面は「受注からの売上確定」「返品・値引」「過去伝票の複写」「既存伝票の訂正・取消」を扱う。
受注入力画面（5章）も「既存受注の読み込み」と「中止（F8）」を扱う（7章）。

### 8-0. 共通の前提: 伝票検索モーダル

受注No.／売上No.の検索には、`CustomerSearchDialog`と同じ作りの共通モーダルを1つ使う
（`src/bmcs_app/Views/Common/SlipSearchDialog.xaml`／`ViewModels/Common/SlipSearchDialogViewModel.cs`）。
伝票の種類ごとに画面を作らず、`SlipSearchTarget`（受注・売上・明細請求書・入金・明細入金）で対象を切り替える。
全件ロード後にメモリで絞り込む方式（`CustomerSearchDialogViewModel.ApplyFilter`と同じ）。
選択結果は**伝票番号の文字列のみ**を返し、実体の読み込みは呼び出し元が自分のクエリサービス
（`SalesQueryService`／`OrderQueryService`。いずれも伝票単位にサマリ化した検索結果を返す）で行う。

### 8-1. 受注からの売上確定

- `SalesService.CreateAsync`は、明細行の`OrderSlipNumber`／`OrderLineNumber`から
  受注デルタをサービス側で導出して`OrderStatusService.ApplySalesQuantityDeltasAsync`を呼ぶ
  （同一トランザクション・同一`SaveChangesAsync`。7章）。
  デルタは`(受注伝票番号, 受注行番号)`ごとに**合算してから**渡す（同じ受注行を複数の売上行が
  参照するケースで、`ApplySalesQuantityDeltasAsync`の重複キー拒否に引っかからないため）。
- 受注の消化に算入するのは`SlipType.Sales`の行のみ。**返品・値引行を受注に紐付けることは
  禁止**とし（`SalesService`が`SalesOperationException`で拒否）、受注由来の売上を返品したい
  場合は元の売上行を直接訂正する（8-4）運用とする。
- 売上入力画面の受注No.欄は、`Space`で伝票検索モーダル（`Target=Order`）、`Return`で
  直接読込。読込時は受注の**残数量**（`受注数量 - 売上化済数量`）を明細行へ転記し、税率は
  **売上日付**で再解決する（単価・原価は受注のスナップショットを引き継ぐ）。中止・売上完了済みの
  受注は検索結果から除外する（`OrderQueryService.SearchAsync`の既定挙動）。
- **売上日付は、紐づく受注の受注日以降でなければならない（同日は可）**: 受注日より前の売上日付は
  登録できず、訂正で受注日より前へ変更することもできない。判定は
  `SalesService.CheckSlipDateAgainstOrdersAsync`（新規登録・訂正の入口が拒否し、売上入力画面は
  保存前に同じ判定でメッセージを出す）。受注に紐づく行が無い都度売上は対象外。複数の受注を読み込んだ
  伝票は、最も新しい受注日が下限になる。
- **受注入力画面**: 受注No.欄から既存受注を読み込める（訂正は24章）。
  中止（F8）は`OrderStatusService.CancelSlipAsync`による伝票単位の中止（7章）で、受注状態バッジも読込内容に追従する。

#### 中止済み受注への負のデルタ

`OrderStatusService.ApplySalesQuantityDeltasAsync`は、`OrderStatus.Cancelled`の明細行への
**正のデルタ（売上化）は拒否するが、負のデルタ（売上取消）は許可する**。
状態は`Cancelled`のまま維持し、`未売上`／`一部売上`へは戻さない
（中止は終端状態。`docs/product-spec.md`）。

判断理由は `docs/decisions.md` の「編集ロック・取消」節（受注・返品・値引）。

### 8-2. 返品・値引

マイナス数量・マイナス金額＋伝票区分カラム（`slip_type`）で表す。

- **`sales.slip_type`は明細行ごとに選択する**。同一伝票内に売上行と値引行を混在できる。
- **値引行も商品コードは必須**とする（値引専用の擬似商品コードは作らない）。
- `src/bmcs_app.Domain/Calculations/SalesSlipTypeRules.cs`に正規化ロジックを1箇所へ集約する。
  - `NormalizeQuantity`: ユーザーは常に正の数量を入力し、符号は区分（売上／返品／値引）から
    機械的に決まる。
  - `NormalizeCostPrice`: **値引の原価は常に0**。返品は商品原価をそのまま使う（原価もマイナス計上）。
    `SlipLineViewModel.CostPrice`自体は書き換えず、正規化は粗利計算・保存時の2箇所の境界でのみ適用する。
- `SalesService.CreateAsync`／`UpdateAsync`は保存前に次の2つを検証する。
  - `Math.Sign(Quantity) == Math.Sign(Amount)`（数量と金額の符号が一致しない行は
    `SalesOperationException`。Application層は検証するだけで書き換えない）。
  - 返品・値引行に受注紐付けがないこと（8-1参照）。
- `ConsumptionTaxCalculator`はマイナス金額を網羅している
  （`TaxRounding.RoundToYen`が絶対値で丸めて符号を戻す）。
- `ProductHistoryQueryService.SearchAsync`は`!IsDeleted && SlipType == SlipType.Sales`の
  行だけを対象とする（返品・値引行や論理削除された行〔8-4〕は単価候補に出さない）。
- 明細行UI（`SlipLineControl.xaml`）は区分列（幅68、`EnumDisplayConverter`で表示）を持つ。
  `orders`には伝票区分の概念がないため、受注入力画面では区分欄を表示しない（列幅は売上入力と揃える。
  `SlipLineViewModel.IsSlipTypeVisible`をホストが画面単位で設定）。

判断理由は `docs/decisions.md` の「編集ロック・取消」節（返品・値引）。

### 8-3. 過去伝票の複写入力

- `SalesEntryViewModel.CopyFromPastSlipCommand`（ツールバー）→ 伝票検索モーダル（`Target=Sales`）
  →`SalesQueryService.GetSlipAsync`→ 新規登録として明細行へ展開。
- **複写するもの**: 得意先、明細行（商品・数量・単価・原価・区分・行摘要）、伝票摘要。
- **複写しないもの**: 伝票番号（新規採番）、伝票日付（当日）、受注リンク、請求状態・消込状態・
  消込済金額・請求番号・納品書発行状態（すべて新規登録の初期値）。
- 税率は新しい売上日付で再解決する（単価は複写元の値を維持し、同じ取引条件の再現を優先する）。

### 8-4. 既存伝票の訂正・取消

元伝票の直接修正とする（赤伝方式は採用しない。`docs/product-spec.md` 共通業務ルール5）。

- `SalesService.UpdateAsync`: 行の追加・更新・削除（論理削除）を1回でまとめて扱う。
  1. 明細行の集合を再取得し、読込時点の行番号集合と比較（`SlipConcurrencyGuard.EnsureLineSetUnchanged`）。
     不一致なら他ユーザーの行追加・削除とみなし`SlipConcurrencyException`。
  2. 訂正前の状態で編集ロック（下記4条件）を判定。該当すれば`SalesOperationException`。
  3. 受注デルタを（訂正前数量→訂正後数量の差分として）収集する。
  4. 既存行は**ホワイトリスト方式**で上書き可能な列だけコピーする（伝票日付・得意先名・区分・
     商品・数量・単価・金額・原価・税種別・税率・受注リンク・摘要）。**得意先コード・税区分・
     請求/消込関連の状態カラム・監査列は対象外**（`BillingNumber`は`CreateAsync`だけが
     無条件にNULLを設定し、`UpdateAsync`は一切触らない）。
  5. 読込時にあったが今回の一覧にない行は`IsDeleted=true`（物理削除しない）。
     新規追加行は現在の最大行番号+1を採番する（主キーが(伝票番号,行番号)のため、
     既存行の番号は詰め直さない）。
  6. **訂正後（新状態）でも編集ロックを再判定する**（伝票日付を確定済みの月次締め年月へ
     動かす訂正を防ぐため）。該当すれば保存前に`SalesOperationException`で中止する。
  7. `SlipConcurrencyGuard.TouchAll`で読込済み全行（削除された行を含む）を更新対象に含め、
     値を変えていない行もrowversion照合を受けさせる（docs/architecture.md 9章）。
  8. `SalesTaxAmountAssigner.Assign`には**`IsDeleted=false`の行だけ**を渡す（取消済み行を
     含めると伝票単位の合計税額・内税明細単位の行別税額が狂うため）。全行削除の場合は
     `Assign`を呼ばない（`CancelSlipAsync`と同じ状態になるため）。
- `SalesService.CancelSlipAsync`: 伝票取消。全明細行を`IsDeleted=true`にし、受注デルタを
  負方向に戻す。ロック判定・排他制御は`UpdateAsync`と同じ。伝票の取消は`is_deleted`で表す
  （`docs/database-schema.md` 2.8節）。
- **編集ロック判定**（`SalesEditLockEvaluator`。Domain純粋関数＋`SalesEditLockService`が
  `monthly_closings`／`detail_invoice_sales_lines`を照会）は`docs/product-spec.md` 共通業務ルール5の
  4条件のいずれかに該当する場合にロックとする。①`billing_number`が確定済み請求を指す（請求締め）
  ②明細請求書発行済み（`detail_invoice_sales_lines`に連携している。13章参照）
  ③対象年月の`monthly_closings`が確定済み（月次締め）④`settlement_status`=消込完了（入金済み）。
  理由文言を返すのみで、ViewModelは業務判断をせずそのまま表示する（docs/architecture.md 5章）。
- **伝票単位の楽観的排他制御の共通処理**（`SlipConcurrencyGuard`。docs/architecture.md 9章）を
  `src/bmcs_app.Application/Common/`に置き、`EnsureLineSetUnchanged`／`TouchAll`の2メソッドを
  提供する。伝票種別ごとに書かない。
- 売上入力画面: 売上No.欄を入力可能とし（`Space`で検索モーダル、`Return`で直接読込）、
  請求状態・消込状態の表示は実際の値にバインドし、編集ロック中は保存・削除を無効化して
  理由をステータスバーに表示する。削除（F8。伝票の取消）は`CancelSlipAsync`を呼ぶ。
  前／次ナビゲーションは6章のとおり。担当者は `sales.employee_code` に保存する
  （得意先の営業担当が初期値。修正可。受注からの売上化では受注の担当者を引き継ぐ）。

---

## 9. 請求締め処理

締め得意先（`tax_unit`＝請求単位／伝票単位、`closing_day ≠ 0`）の期間内売上・入金を集計し、
`billings`へ請求データを確定する。確定時に`sales.billing_number`を書き込むことで、編集ロック条件①
（請求締め済み）が発火する。

### 9-1. 締め日の決定

`ClosingDateResolver.Resolve(year, month, closingDay)`（`src/bmcs_app.Domain/Calculations/`）が
`(対象年月, 締め日区分)`から実際の締め日（`DateOnly`）を求める。`closingDay = 99`は当月末日、
`closingDay`がその月の日数を超える場合（31日締めの2月等）も当月末日に丸める。`closingDay = 0`
（都度得意先）は締め対象外のため呼び出し不可（`ArgumentOutOfRangeException`）。

### 9-2. 集計期間 ― 売上と入金で下限の扱いが非対称

| | 下限 | 上限 | 二重集計を防ぐ手段 |
|---|---|---|---|
| 売上（`sales`） | なし | 締め日 | `billing_number IS NULL`（集計済みマーカー） |
| 入金（`receipts`） | 前回確定`billings`の締め日 + 1日 | 締め日 | 期間で区切る |

前回締め日より前の日付で後から登録された売上も、未請求である限り次回の締めで拾われる。
判断理由は `docs/decisions.md` の「締め・請求・月次」節。

**残存リスク（既知・許容）**: 前回締め日より前の日付で**後から登録された入金**は、どの締めの
期間にも入らず永久に拾われない。対処は締め解除（10章）→再締め。

前回確定`billings`＝同一`customer_code`／`billing_status`＝確定／`is_deleted`＝偽のうち
`closing_year_month`が最大のもの。存在しなければ前回残高0・入金の下限なし。

集計対象は締め対象の得意先（請求集約先または単独得意先）1件ではなく、その請求集約グループ
（請求集約先＋全請求集約元）の売上・入金全体（28章）。前回確定`billings`の照会は、`billings`が
請求集約先にしか作られないため対象得意先自身のコードで行う。

### 9-3. 金額の組み立て

```
current_billing_amount = previous_balance - receipt_amount + sales_amount + tax_amount
```

- `receipt_amount`は期間内の`receipts`の`amount`（支払手段の内訳の行単位の値）の単純合計
  （`docs/database-schema.md` 2.8節）。
- `sales_amount`／`tax_amount`／税率別内訳5カラムは9-4の税額計算から得る。

### 9-4. 税額計算 ― `ConsumptionTaxCalculator`を税単位で使い分ける

| `tax_unit` | 使うメソッド |
|---|---|
| 請求単位 | `CalculateExternalTaxBuckets`→`ToSummary`（請求全体で(税種別,税率)ごとに1回だけ丸める） |
| 伝票単位 | `CalculateExternalTaxPerSlip`（伝票ごとに確定した税額を積み上げる） |
| 内税明細単位・伝票単位（都度） | 対象外（`closing_day = 0`のCHECK制約により自然に除外。サービス側でも明示的に弾く） |

伝票単位は、再計算した伝票税額の合計が保存済み`slip_tax_amount`の合計と一致することを
検証する（不一致は`BillingClosingException`）。端数区分（`rounding_type`）は登録後変更不可
なので本来一致するはずであり、不一致はデータ異常を意味する。

返品・値引行（`slip_type`＝2／3）はマイナス金額のままそのまま含める（`ConsumptionTaxCalculator`
はマイナス対応済み）。

### 9-5. 二重締め防止 ― アプリ側とDB側の二段構え

**アプリ側**: 確定前に同一`customer_code`×`closing_year_month`の確定済み`billings`が無いこと
を確認する。あればその得意先をスキップする（理由付きで結果に含める）。あわせて、より新しい
`closing_year_month`の確定済み`billings`が既にある場合も拒否する（締め順序の逆転防止）。

**DB側**: フィルタ付き一意インデックス`UQ_billings_customer_closing_ym_confirmed`
（`ON billings (customer_code, closing_year_month) WHERE billing_status = 1 AND is_deleted = 0`）。
解除済み（`billing_status = 2`）は対象外なので、締め解除→再締めで新番号を採番できる（10章）。
判断理由は `docs/decisions.md` の「締め・請求・月次」節。

### 9-6. 締め対象にしない得意先

締め確定の挙動（9-7の一覧が確定済み請求データのみを表示するのとは別の話）:

- 対象売上・対象入金が無く、かつ前回残高も0 → `billings`を作らない（空の請求書を出さない）。
- 対象が無くても前回残高≠0 → 繰越請求として`billings`を作る。

### 9-6-1. 実装

- `src/bmcs_app.Application/Billing/BillingClosingService.cs`が本体。得意先ごとの集計を
  1つのprivateメソッドに集約し、`PreviewAsync`（保存しない読み取り専用の事前確認）・
  `ConfirmAsync`（同条件で再集計してから確定）の両方から呼ぶ（金額を出す経路を1本にする）。
  `ConfirmAsync`はプレビュー結果を引数に取らない（判断理由は `docs/decisions.md` の「締め・請求・月次」節）。
  `PreviewAsync`は請求締め処理画面からは呼ばれず、結合テストの検証でのみ使われる。
- トランザクション境界は`docs/architecture.md` 6章のとおり。伝票番号（`SlipNumberKind.Billing`）
  の採番が複数得意先分必要になるため明示トランザクションで包み、`SaveChangesAsync`は最後に
  1回だけ呼ぶ（6章が「請求締め」を明示トランザクションの例として挙げている）。
- 画面（`Views/Billing/BillingClosingWindow.xaml`／`ViewModels/Billing/BillingClosingViewModel.cs`）
  は確定済み請求データの一覧・再印刷が主役で、入力は一覧の抽出条件である請求日のみ（年を4桁で入力〔初期値は今年〕し、その年の請求締め済み日付をコンボボックスから選ぶ。初期値は今日に一番近い日付。`InvoiceService.GetBillingDatesAsync`）。
  締めの実行は「締め確定」ボタンで開く締確定ダイアログ（`BillingClosingConfirmDialog`）で行う。
  ダイアログはラジオボタンで対象を選ぶ。①**締日**（得意先マスタに実在する`closing_day`から選択）
  ②**個別指定**（「得意先を選択...」で`ClosingCustomerSelectDialog`を開き、締め得意先の請求集約先
  から選択。選ばれた得意先だけを一覧し、「得意先検索」で既存の得意先検索ダイアログから1件ずつ追加する。`BillingClosingService.ConfirmAsync(customerCodes, closingDate)`）。請求日（締め切り日）も
  ダイアログで指定する。対象年月は別入力にしない（請求日から導出する）。
  実行に成功するとダイアログを閉じ、メイン画面がその請求日の確定済み一覧を表示する。
  月次締め（29章）は全得意先一括のためこの対象選択とは無関係。

### 9-7. 一覧＝確定済み請求データの照会（請求書の再印刷）

**一覧は「これから締めたらどうなるか」の集計プレビューではなく、`billings`に実在する確定済み
請求データを請求日（`billing_date`）だけで抽出したもの。** 締め日区分は抽出条件に使わない。
抽出条件（`InvoiceService.GetByBillingDateAsync`）:
`billing_date`一致・`billing_status = 1`（確定）・`is_deleted = 0`。解除済み(`billing_status = 2`)は
表示しない。未確定の請求日を選んだときは1件も表示しない。

確定前の集計プレビューは持たない。
締確定ダイアログの「締め実行」は実行前に確認ダイアログを挟む（`BillingReleaseViewModel`
と同型）。確認後の実行中は進捗バー（処理済み得意先数／対象得意先数）を表示し、キャンセル（Esc含む）を無効にする。

一覧は拡張選択（`SelectionMode="Extended"`、Ctrl/Shiftクリック。チェックボックス列は持たない）
で複数行を選べる。条件行の「すべて選択」「選択解除」ボタンで全行の選択・解除もできる
（`ListView.SelectAll()`／`UnselectAll()`をコードビハインドから呼ぶ。選択状態はView→VM一方向同期のため）。選択した行はまとめて1つの`FixedDocument`に連結して
1回のプレビューダイアログで印刷でき、これが請求書の再発行手段になる
（`PagedReportDocumentBuilder.BuildInto`、`BillingClosingViewModel.PrintCommand`）。
F11／ボタン／行のダブルクリック・Enter（`RowActivationBehavior`）のいずれも「選択中の
全行を印刷」になり、`PrintCommand`はパラメータを取らない（選択の同期は`MultiSelectionBehavior`が担う）。

判断理由は `docs/decisions.md` の「帳票」節（請求締め処理画面の一覧）。

---

## 10. 締め解除処理

確定済み`billings`を解除済（`billing_status = 2`）にし、紐付く`sales`行の`billing_number`を
`NULL`、`billing_status`（`BillingLinkStatus`）を未請求へ戻す。管理者権限のみの操作のため、
請求締め処理（9章）とは別画面（別ウィンドウ）として提供する。

**解除の指定単位は請求番号1件ではなく、請求日（`billing_date`）。** 指定した請求日に確定済みの`billings`を
すべてまとめて解除する。`billing_date`は締める側が締め切り日を
そのまま書いた値（9章）であり、締め1回を一意に指す。判断理由は `docs/decisions.md` の「締め・請求・月次」節。

### 10-1. 解除できる対象の制約 ― 締め順序の逆転防止と対になる制約

**解除できるのは、同一得意先の確定済み`billings`のうち`closing_year_month`が最も新しいものに
限る。** 判定は9-5と対称で、
「同一`customer_code`／`billing_status`＝確定／`is_deleted`＝偽のうち`closing_year_month`が
最大のもの」を求め、それが解除対象自身でなければ拒否する（`BillingReleaseException`）。

解除後は、その1つ前の確定済み`billings`が再び「最新の確定済み」になるため、連鎖的に古い方から
順に解除していくことができる。

**指定した請求日の対象が複数件（複数得意先）ある場合、1件でもこの制約に違反すれば
解除処理全体を中止し、何も更新しない（All-or-nothing）。**
一部だけ解除してスキップするという扱いはしない。

その他の拒否条件:

- 指定した請求日に確定済みの`billings`が1件も存在しない。

### 10-2. 実装

- `src/bmcs_app.Application/Billing/BillingReleaseService.cs`が本体。`PreviewAsync`
  （画面表示用の読み取り専用取得。指定した請求日の確定済み`billings`一覧と、各件の
  `BlockReason`＝解除できない理由を返す）と`ReleaseByBillingDateAsync`（解除の確定）を持つ。
  `ReleaseByBillingDateAsync`は9章の`ConfirmAsync`と同じく明示トランザクションで包み、
  対象全件の`BlockReason`を先に判定してから（1件でも非nullなら`SaveChangesAsync`前に
  例外を投げてロールバックする）、`billings`本体と紐付く`sales`行をまとめて同一トランザクション
  内で更新する。締め順序の逆転判定は対象得意先分をまとめて1クエリで行う。
- **充当済みの入金（`receipt_allocations`）は解除時に付け替えない**（16章「既知の限界」）。
  解除で外れた売上行の消込キャッシュ列は`SettlementService.RecalculateForBillingGroupAsync`で
  未消込へ戻す。
- 画面（`Views/Billing/BillingReleaseWindow.xaml`／`ViewModels/Billing/BillingReleaseViewModel.cs`）
  は9章の`BillingClosingWindow`と同型で、請求日選択欄（年を4桁入力→その年の請求締め済み日付をコンボボックスで選択）を持ち、条件変更時に自動でプレビュー
  （一覧表示）を再取得する。一覧（得意先・税区分・締め年月・前回残高・入金額・売上額・
  消費税・今回請求額・確定日時・備考）は読み取り専用で、対象の中に`BlockReason`を持つ行が
  1件でもあれば「解除実行」（F8）を無効化する。取消系の操作のため、実行前に得意先マスタの
  無効化と同様の確認ダイアログ（Yes/No）を挟む。解除成功後は画面を起動直後の状態へ戻す
  （`docs/product-spec.md` UI/UX節「登録後のリセット」）。
- 権限判定（管理者専用）は、メニュー単位（メニュー構成マスタで権限レベル9。14-4）で行う。画面内アクション単位の権限チェックは持たない。

---

## 11. 明細請求書発行

都度得意先（`tax_unit = 3` 内税明細単位）の未請求かつ消込完了でない売上明細行を数件選び、
`detail_invoices`／`detail_invoice_sales_lines`へ確定する。採番系列は`SlipNumberKind.DetailInvoice`。

**伝票単位（都度）（`tax_unit = 4`）の得意先は明細請求書の対象外。** 発行候補（`BuildCandidateQuery`）に含めず、画面で得意先を選んだ時点でステータスバーに理由を表示して候補を出さない。`IssueAsync`も`tax_unit = 4`の得意先を業務例外で拒否する（判断理由は `docs/decisions.md` の「入金・消込」節）。

### 11-1. 対象条件 ― 連携テーブルの存在が唯一の正

共通業務ルール2（`docs/product-spec.md`）のとおり、対象条件は**未請求かつ消込完了でない**
売上明細行（`tax_unit = 3`）。「未請求」の判定は`sales.billing_status`（キャッシュ）ではなく
**`detail_invoice_sales_lines`に連携行が存在しないこと**で行う（`billing_status`はその写し）。
判断理由は `docs/decisions.md` の「締め・請求・月次」節。

この抽出条件は`DetailInvoiceService.BuildCandidateQuery`（private）に1本化し、画面表示用の
`GetCandidatesAsync`と、発行時にトランザクション内で再確認する`IssueAsync`の両方から使う
（9章「金額を出す経路を1本にする」と同じ方針）。

### 11-2. 税額計算・二重請求防止

税額計算には`ConsumptionTaxCalculator.CalculateInternalTaxPerLine`
（XMLコメントに「明細請求書用」と明記）を使う。返品行（`slip_type`=2）を含めても
マイナス金額のまま計算に含まれ、符号対称な端数処理により元の売上の税額をちょうど打ち消す。

発行時は、再計算した明細行ごとの税額合計が保存済み`sales.tax_amount`の合計と一致することを
検証する（9-4が伝票単位で行っている検証と対称。端数区分は登録後不変のため、本来一致するはず
のデータ異常を検出する）。

二重請求防止は`detail_invoice_sales_lines`のDB側UNIQUE制約（`UQ_detail_invoice_sales_lines_sales_line`）
とアプリ側の事前チェック（11-1の対象条件クエリを発行直前にトランザクション内で再実行）の二段構え。
`detail_invoice_sales_lines`はrowversionを持たず、この再確認とDB側のUNIQUE制約が排他制御の担保になる
（`docs/architecture.md` 9章）。

**`tax_unit = 3`の締め請求データ（`sales.billing_number`）は常にNULLのまま。** `CK_sales_billing_number_by_tax_unit`
により内税明細単位は締め請求データを持てないため、発行時に更新するのは`sales.billing_status`
（`BillingLinkStatus.Billed`）のみで、紐付けは連携テーブルのみで行う。

### 11-3. 実装

- `src/bmcs_app.Application/Billing/DetailInvoiceService.cs`が本体。`GetCandidatesAsync`
  （画面表示用、保存しない）・`GetByNumberAsync`（既存分の読み取り専用取得。明細は連携テーブル
  経由で売上ジャーナルから組み立てる）・`IssueAsync`（発行の確定）を持つ。`IssueAsync`は
  伝票番号の採番（`SlipNumberKind.DetailInvoice`）を伴うため明示トランザクションで包む
  （`docs/architecture.md` 6章）。
- 画面（`Views/Billing/DetailInvoiceIssueWindow.xaml`／`ViewModels/Billing/DetailInvoiceIssueViewModel.cs`）
  は左＝取込候補／右＝請求書明細の2ペイン構成。一覧は`ListView`＋`GridView`で、候補行↔明細行の移動は
  `RowActivationBehavior`によるEnter／ダブルクリックと、同じコマンドを再利用する「選択した行を
  追加 ▶」／「◀ 除外」ボタンの両方から行える。
- 一覧画面は持たず、明細請求書No.を直接入力してEnterで既存分を読み込む方式（得意先／商品マスタと
  同じコード直接入力方式）。明細請求書No.欄でSpaceを押すと検索モーダルを開ける
  （15-2章）。既存分を読み込んだ場合は読み取り専用表示にする（訂正は12章の取消→再発行で行う）。
- 宛名（`addressee_name`）は宛名専用の入力欄で、得意先コード確定時に得意先名を初期値として転記し、
  手入力で上書きできる。
- 発行成功後は完了メッセージを出して画面を起動直後の状態に戻す（`docs/product-spec.md` UI/UX節
  「登録後のリセット」）。
- 削除 (F8) は明細請求書の取消（12章）、印刷 (F11) は明細請求書の印刷（23章）で、いずれも
  ツールバーとキーバインドから使える。
- 前後の請求書ナビゲーション・登録件数表示・上書き保存（Upsert）は持たない。

判断理由は `docs/decisions.md` の「締め・請求・月次」節（明細請求書）。

---

## 12. 明細請求書の取消

11章（発行）と対になる、明細請求書の取消。別画面にはせず、11章の画面（`DetailInvoiceIssueWindow`）
の「削除 (F8)」で行う。判断理由は `docs/decisions.md` の「締め・請求・月次」節。

### 12-1. 連携行は物理削除する

`docs/database-schema.md` 2.14節のとおり、取消では`detail_invoice_sales_lines`の該当行を
**物理削除**する。ヘッダー（`detail_invoices`）は物理削除せず`invoice_status`を取消済（`2`）にし
`cancelled_at`／`cancelled_by`を立てるだけに留める（締め解除と同じ非破壊方式）。

連携行を削除すると、`DetailInvoiceService.BuildCandidateQuery`（11-1節）の
「どの明細請求書にも連携していない」という条件が自動的に真に戻るため、対象の売上明細行は
何もしなくても次回の候補に再び現れる。`UQ_detail_invoice_sales_lines_sales_line`も解放される
ため、同じ行を新しい明細請求書へ再発行できる（取消後に同じ売上を再度請求できる）。
副作用として、取消済みの明細請求書を`GetByNumberAsync`で読み込むと明細行は0件になる
（連携行自体が残っていないため）。ヘッダーの確定金額（`SalesAmount`／`TaxAmount`／`TotalAmount`
等）は取消後もスナップショットとして残るため、金額の追跡はヘッダー側で行う。

### 12-2. 取消の拒否条件（二重取消の防止に加えて2つ）

締め解除（10章）と異なり、**締め順序の制約は無い**。以下の場合は取消を拒否する。

1. **連携先の売上明細行に消込済み（一部消込・消込完了のいずれか）の行が含まれる場合。**
2. **この明細請求書を指定した明細入金（`detail_receipt.target_type=2`）が存在する場合**
   （`FK_detail_receipts_detail_invoices`）。

排他制御はヘッダーの`RowVersion`（`DetailInvoice : AuditableEntity`）に委ね、`SaveChangesAsync`の
`DbUpdateConcurrencyException`を`DetailInvoiceException`へ変換する。`SlipConcurrencyGuard`
（`docs/architecture.md` 9章）は使わない。

判断理由は `docs/decisions.md` の「締め・請求・月次」節（拒否条件）・「トランザクション・採番・非同期」節（排他）。

### 12-3. 実装

- `DetailInvoiceService.CancelAsync`（11章の`IssueAsync`と同じクラス）。
  ヘッダー取得→取消済みチェック→明細入金ガード→連携行・売上行取得→消込済みチェック→
  ヘッダー更新・連携行削除・売上行の`BillingStatus`復帰→保存、の順で明示トランザクション内で行う。
- 画面（`DetailInvoiceIssueViewModel`）: 既存分読込時に`LoadedInvoiceStatus`を保持し、
  削除（F8。明細請求書の取消）は`IsExistingLoaded && LoadedInvoiceStatus == Issued`のときだけ有効（取消済み・新規時は
  無効）。実行前に`MessageBox`でYes/No確認（締め解除と同じ取消系操作の既定パターン）。
  成功後は画面を起動直後の状態に戻す（`docs/product-spec.md` UI/UX節「登録後のリセット」）。

---

## 13. 請求フェーズの構造上の制約

9〜12章（締め・解除・発行・取消）の機能間の組み合わせと、請求と売上訂正・取消（8章）の
相互作用について、現在の構造と制約を整理する。

### 13-1. 締め請求と明細請求は構造的に分離している

締め得意先（`tax_unit`＝請求単位／伝票単位。9・10章が対象）と都度得意先（`tax_unit`＝内税明細
単位〔11・12章が対象〕／伝票単位（都度）〔明細請求書の対象外〕）は`customer.tax_unit`（登録後不変）で完全に分離され、`sales.tax_unit`も
これをスナップショットする。`BillingClosingService.BuildCandidatesAsync`は
`TaxUnit.Invoice || TaxUnit.Slip`の得意先のみを対象にし、`DetailInvoiceService.BuildCandidateQuery`
は`TaxUnit.Line`のみを対象にするため、**同じ売上明細行が締め請求と明細請求の両方に載る経路は
構造的に存在しない**。`CK_customers_tax_unit_closing_day`（内税明細単位・伝票単位（都度）⇔`closing_day=0`）により、
都度得意先が締め処理の対象得意先抽出条件（`closing_day`一致）に紛れ込むこともない。

締め順序（9-5）と解除順序（10-1）は対称な判定で、前回残高チェーンが破綻しない。二重締めは
アプリ側チェック＋フィルタ付き一意インデックス、二重請求はアプリ側再確認＋UNIQUE制約の
二段構えで、いずれもDB側の最終防衛線がある。`receipt_amount`の伝票単位重複計上も
`GroupBy(ReceiptSlipNumber).First()`で回避している。

### 13-2. 売上の編集ロックは明細請求書発行済みを含む4条件

売上の編集ロック（`SalesEditLockEvaluator`）の判定順は
①請求締め（`billing_number`）→②明細請求書発行済み→③月次締め→④消込完了
（`docs/product-spec.md`共通業務ルール5・`docs/database-schema.md` 1章）。
②は、いずれかの明細行が`detail_invoice_sales_lines`に連携していることを指す。

②が必要な理由は `docs/decisions.md` の「編集ロック・取消」節（売上の編集ロック）。

DBアクセス（`detail_invoice_sales_lines`の存在確認）は`SalesEditLockService.EvaluateAsync`が
行い、判定ロジック自体は純粋関数（`SalesEditLockEvaluator.Evaluate`）のまま維持する。
`SalesService.UpdateAsync`／`CancelSlipAsync`は`SalesEditLockService`経由のため、訂正後の再判定にも
自動的に効く。

### 13-3. EF例外は業務例外へ変換し、ViewModelは例外を握りつぶさない

`docs/architecture.md`は「`DbUpdateConcurrencyException`はApplication層で捕捉し、ViewModelに
EF Coreの例外型を漏らさない」と規定している。`BillingClosingService.ConfirmAsync`は
`DbUpdateException`（二重締めのユニーク制約違反）・`DbUpdateConcurrencyException`（rowversion競合）
を`BillingClosingException`へ、`BillingReleaseService.ReleaseByBillingDateAsync`は
`DbUpdateConcurrencyException`を`BillingReleaseException`へ、`DetailInvoiceService`は
`IssueAsync`／`CancelAsync`とも`DetailInvoiceException`へ変換する。3つの例外クラスは
`(string message, Exception? inner = null)`のシグネチャで揃えている。

請求系3画面のViewModel（`BillingClosingViewModel`・`BillingReleaseViewModel`・
`DetailInvoiceIssueViewModel`）は業務例外に加えて`catch (Exception)`のフォールバックを持つ
（`SalesEntryViewModel`／`OrderEntryViewModel`と同じ形）。fire-and-forgetで呼ぶ
`BillingClosingViewModel`の`_ = RefreshAsync()`（9-7節参照）と
`DetailInvoiceIssueViewModel`の`_ = ApplyCustomerAsync(...)`は、各メソッド内部でtry/catchして処理する
（判断理由は `docs/decisions.md` の「トランザクション・採番・非同期」節）。

### 13-4. 既知の制約（対応しない）

入金の下限に関するリスク（前回締め日より前の日付で後から登録された入金が拾われない）は
9-2を参照。

**`sales.billing_status`とリンクの一致にDB側の防波堤は持たない。**
`billing_status`（請求済／未請求）と実際の紐付け（`tax_unit`1/2は`billing_number`、
`tax_unit=3`は`detail_invoice_sales_lines`の存在。`tax_unit=4`は常に未請求）の一致は、アプリのトランザクションだけが
担保しており、DB側のCHECK制約は無い（判断理由は `docs/decisions.md` の「締め・請求・月次」節）。

---

## 14. メインメニュー画面

メインメニューは**タイル型**で、カテゴリ（親）ごとのカードに機能（子）を全件常時表示する（折りたたみなし）。
カードは`WrapPanel`で横に並べ、ウィンドウ幅に収まらない分は次の行へ折り返す（幅を狭めると縦1列に積まれる）。
初期サイズは幅1000×高さ720（`MainMenuWindow.xaml`）、カード幅は220。カテゴリ見出しは全カテゴリ同じ薄い青の帯で、
カテゴリごとの色分けはしない。表示内容はメニュー構成マスタ（`menus`）で決まる。

### 14-1. 前提: 起動時の社員コード

`ICurrentEmployeeContext`の実装は`StartupArgsCurrentEmployeeContext`（ショートカット引数の1つ目を
社員コードとして使う。引数なしは開発用に`EMP001`へフォールバック）。詳細は`docs/architecture.md` 14章。
権限レベルの異なる社員コードで起動すると表示メニューが変わる。

### 14-2. メニュー構成マスタの編集範囲

「メニューマスタ管理」画面（管理者専用、`screen_key="menu_master"`、`MenuMasterWindow`／`MenuMasterViewModel`、
更新は`MenuService.UpdateAsync`）から編集できるのは、既存項目の**表示名・表示順・必要権限レベル（子のみ）**
だけ。項目の追加・削除、`screen_key`・親子関係の変更は画面から行わず、`scripts/`の新しい連番SQLで該当行だけを
INSERT／UPDATEする（`menus`を全件削除して投入し直さない）。
更新は`row_version`による楽観的排他で、変更はメインメニューの次回起動時に反映される。
`menus.is_default_expanded`（初期展開）はタイル型では使わないため画面から編集せず、DBの列だけ残している。
メニューの構成データは開発用テストデータ（`scripts/seed_dev_data.sql`）とは別のSQLで投入する。
判断理由は `docs/decisions.md` の「元帳・画面」節。

### 14-3. 階層・権限フィルタの実装

- `MenuTreeBuilder`（Domain/Calculations、純粋関数）が`menus`の全行と社員の権限レベルから
  「カテゴリ（親）→表示可能な機能（子）」の階層を組み立てる。子の
  `required_permission_level ≦ 社員の権限レベル`のものだけを残し、表示できる子が1件も無い
  カテゴリはメニュー自体を表示しない（単体テスト`MenuTreeBuilderTests`）。
- `MenuService.GetMenuTreeAsync`（Application/Master）が`menus`全行（論理削除除く）を取得する
  だけで、フィルタは行わない（フィルタはDomain層の責務）。
- `MainMenuViewModel.LoadAsync`が`ICurrentEmployeeContext.EmployeeCode`から
  `EmployeeService.GetByCodeAsync`で社員名・権限レベルを取得し、上記フィルタを適用して
  `Categories`（画面表示用の`MenuCategoryDisplayItem`/`MenuItemDisplayItem`）を組み立てる。
  社員コードが見つからない場合は権限レベル0として扱い、警告メッセージを表示する
  （メニューが1件も表示されない状態になる）。
- 画面遷移は`screen_key`文字列を`switch`する`OpenMenuItemCommand`に一本化している
  （個別の`OpenXxxCommand`は持たない）。未知の`screen_key`は警告メッセージを表示し、
  例外にしない（`menus`データの入力誤りに対する防御）。

### 14-4. 実装済み画面のみを対象にする

メニューには、メニュー構成マスタ（`menus`）に登録した実装済みの画面だけを表示する（画面の一覧は1章）。

権限レベルは、締め解除処理・月次締め解除処理・社員マスタ・自社情報・メニューマスタ管理を9（管理者専用）、
それ以外を1（一般）とする。権限レベルはメニューマスタ管理画面（14-2）で変更できる（コード変更は不要）。
判断理由は `docs/decisions.md` の「編集ロック・取消」節（締め解除・月次締め解除）・「認証・監査」節（権限レベル9）。

---

## 15. ジャーナル系画面の伝票No入力欄の挙動

伝票No入力欄の操作仕様（空欄`Enter`＝新規登録モードで次の入力欄へ、伝票No入力`Enter`＝読込、
存在しない伝票Noはエラー表示のみ、`Space`で検索ダイアログ）は`docs/product-spec.md` UI/UX節
「ジャーナル系画面の伝票No入力欄の挙動」を参照。対象は売上入力・受注入力・明細請求書発行・
入金入力の4画面（入金入力の画面レイアウトも他3画面に合わせ「伝票No（左）→日付（右）」）。
本章は実装方式を記す。

### 15-1. フォーカス移動は ViewModel 起点の1機構に統一

`EnterKeyNavigationBehavior`（Enterをタブ相当として扱う添付ビヘイビア）は伝票No欄の
ためには変更しない。

`ViewModelBase`の`FocusRequested`イベント（`RequestFocus(string focusKey)`）と、
`Behaviors/FocusBehavior.cs`の`FocusKey`添付プロパティを使う。伝票No欄で空欄`Enter`／読込成功の
両方から同じ`RequestFocus(key)`を呼び、対応する`FocusKey`を持つ入力欄（売上入力→`"SlipDate"`、
受注入力→`"OrderDate"`、明細請求書発行→`"IssueDate"`）へフォーカスを移す。
判断理由（不採用案を含む）は `docs/decisions.md` の「UI・入力・キーボード操作」節。

売上入力の受注No.欄（受注からの売上確定）も同じパターンで、`FocusKey="CustomerCode"`
（得意先コード欄）へ移動する。

**例外**: 明細請求書発行で既存分を読み込んだ場合（`IsExistingLoaded = true`）は請求日付・得意先・
宛名がすべて`IsReadOnly`になるため、フォーカスを請求書No欄に留める（`RequestFocus`を呼ばない）。

### 15-2. 明細請求書の検索モーダル

明細請求書発行画面の`Space`キー伝票検索は、既存の汎用検索モーダル
（`Views/Common/SlipSearchDialog.xaml`）を使う。

- `SlipSearchTarget.DetailInvoice`を対象とする。
- 検索は`SalesQueryService`/`OrderQueryService`と対称な`DetailInvoiceQueryService.SearchAsync`
  （読み取り専用）が担う（`DetailInvoiceService`には置かない。判断理由は `docs/decisions.md` の「アーキテクチャ・層構成」節）。
- **宛名（`AddresseeName`）でも検索できる**。`SlipSearchItem`の得意先名欄に得意先名と宛名が異なる場合
  `"得意先名（宛名）"`の形で併記し、共通のキーワード一致ロジックで宛名も検索対象にする
  （判断理由は `docs/decisions.md` の「締め・請求・月次」節）。
- 取消済み（`DetailInvoiceStatus.Cancelled`）も検索結果に含める（`GetByNumberAsync`と同じ扱い）。
- `EnumDisplayConverter`が`DetailInvoiceStatus`を日本語（発行済／取消済）で表示する。
- 明細請求書発行画面のルート`Grid`に`EnterKeyNavigationBehavior.IsEnabled="True"`を設定する。

---

## 16. 入金消込サービスの実装

`SettlementService`が`sales.settlement_status`/`settled_amount`（消込キャッシュ列）を
入金データから導出して書き戻す。呼び出し元は売上訂正・取消、締め解除、入金入力（17章）・
明細入金（18章）・入金の取消訂正（19章）の各ユースケース。

### 16-1. 仕様

1. **消込対象額は売上明細行の`amount`をそのまま使う。** 請求単位・伝票単位（外税）は税抜
   金額、内税明細単位は税込金額（`amount`が既に税込）であり、消費税分は明細行レベルの
   消込には載せない。例: 明細6,000円＋4,000円＝10,000円の請求（税1,000円）に全額11,000円
   入金すると両行とも消込完了になり、残1,000円（税額分）は行に載らない。
   **例外: 伝票単位（都度）（`tax_unit=4`）は、伝票の最終行（行番号が最大の行）だけ対象額を
   `amount + slip_tax_amount`にする。** 明細入金が伝票まるごとで税込合計を充当するため、税額を
   どこかの行に載せないと全額入金でも消込完了にならない（18章）。
2. **振込手数料差額（`fee_adjustment_amount`）は消込済金額に含める。** 売上明細行への
   充当額は`allocated_amount + fee_adjustment_amount`。入金側自身の充当状態
   （`AllocationStatus`）の判定には含めない。手数料差額を入力する画面は無く、入金入力・明細入金は
   常に`0`で登録する（振込手数料は入金方法「振込手数料」の行で登録する。product-spec.md共通業務ルール4）。
3. **締め入金（`receipts`）は`billings`単位で充当するが、キャッシュ列は`sales`明細行にある。**
   `billing_number`へ充当した額を、その`billing_number`を持つ売上明細行へ伝票日付→伝票
   番号→行番号の古い順に配分する。

判断理由は `docs/decisions.md` の「入金・消込」節（配分アルゴリズム・消込対象額）。

### 16-2. アーキテクチャ: 得意先スコープの再計算方式

`SettlementService`は**入金データ（`receipts`／`receipt_allocations`／
`detail_receipts`）から得意先単位で毎回全件再計算して書き戻す**（差分は適用しない。請求集約グループへの展開は28章）。
消込整合性レビュー（20章）も同じ関数を「実態」の定義として使う。
判断理由は `docs/decisions.md` の「入金・消込」節（消込の計算方式・スコープ）。

公開メソッドは`SettlementService.RecalculateForBillingGroupAsync(string customerCode)`の
1本のみ。得意先が締めか都度か（`TaxUnit`が請求単位／伝票単位か、内税明細単位／伝票単位（都度）か）で締め得意先向け（`RecalculateClosingAsync`）・都度得意先向け
（`RecalculateDetailAsync`）に内部分岐する。

`RecalculateForBillingGroupAsync`は入金入力・明細入金・入金の訂正・取消のほか、
`BillingReleaseService.ReleaseByBillingDateAsync`（締め解除）と`SalesService.UpdateAsync`／`CancelSlipAsync`
（売上の訂正・取消）の`SaveChangesAsync`後・`CommitAsync`前にも呼ばれる。締め解除では
`sales.billing_number`が外れた行が充当先を失い未消込へ戻る。売上訂正・取消では、一部消込の行を
金額を減らす方向へ訂正できる（編集ロック条件4は`FullySettled`のみが対象）ため、消込済金額が
新しい金額を超えて取り残らないよう、実際の入金データに基づき新しい金額へ丸め直される。

### 16-3. 配分アルゴリズム（返品・値引の符号を正しく扱う）

対象額（`amount`）はマイナス（返品・値引行）を含みうる。
`SettlementAllocator.Allocate`（`src/bmcs_app.Domain/Calculations/`）は次の3分岐で、
全額充当・過入金・不足の各ケースを扱う（判断理由は `docs/decisions.md` の「入金・消込」節）。

1. `pool == 0` → 全行0。
2. 対象額の合計（`netTarget`）が`pool`と同符号かつ`|pool| >= |netTarget|` → 各行を
   対象額のとおりに配分する（返品・値引行も含めて全額消込完了になる。超過分は行に
   載せない）。
3. それ以外（不足） → `pool`と同符号の行だけに、呼び出し元が整列した順（伝票日付→
   伝票番号→行番号の古い順）で`min(残額, 残対象額)`を配分する。符号が異なる行は0の
   まま据え置く（返品行を消し込むには全額充当が必要）。

### 16-4. 直接指定と明細請求書経由の合算順序

都度得意先（内税明細単位）の売上明細行は、明細入金の「直接指定」と「明細請求書経由」の
両方から同時に充当されうる（`docs/database-schema.md` 2.11節）。`RecalculateDetailAsync`
は**直接指定分を先に確定し、残額（`amount - 直接充当額`）を明細請求書経由の配分に回す**
（判断理由は `docs/decisions.md` の「入金・消込」節）。

伝票単位（都度）（`tax_unit=4`）は明細請求書経由が無いため、直接指定分だけで確定する。対象額は16-1の例外（最終行に`slip_tax_amount`を含める）に従う。

### 16-5. トランザクション境界と監査列

再計算方式は「入金行を保存→DBを読み直して再計算」という構造上、1ユースケース内で
`SaveChangesAsync`を2回呼ぶ（①呼び出し元の入金行保存 → ②`SettlementService`内の
消込キャッシュ列の保存）。これは`docs/architecture.md` 6章の明示トランザクションの許容ケースの
1つ。`SettlementService`自身は`BeginTransactionAsync`/`CommitAsync`を呼ばず、呼び出し元が開始した
明示トランザクションに参加する（`OrderStatusService`と同じ構成）。明示トランザクションが開始
されていない場合は`InvalidOperationException`を投げる（`SlipNumberService.NextAsync`と同じ
アサーション）。

キャッシュ再計算は**値が実際に変わった行だけ**をModifiedにする（`SlipConcurrencyGuard.TouchAll`は使わない。
`docs/architecture.md` 9章。判断理由は `docs/decisions.md` の「入金・消込」節）。

### 16-6. 名前空間の衝突に関する注意

`SettlementService`は`src/bmcs_app.Application/Receipt/`（名前空間`bmcs_app.Application.Receipt`）に置くため、
エンティティ`Receipt`の参照には注意が要る（`docs/architecture.md` の名前空間`bmcs_app.Application.Receipt`の項）。

### 16-7. 既知の限界（対応しない）

- **解除済み`billings`を指したままの`receipts`行は`allocated_amount`が入力データとして
  残る。** `SettlementService`は入力データ（`allocated_amount`／`fee_adjustment_amount`）
  を書き換えず、締め解除も充当を付け替えない。解除で外れた売上行の消込キャッシュ列だけが
  再計算で未消込へ戻る。後にその入金を訂正すると、再構築時の充当先は確定済み`billings`のみが
  対象になるため、別の確定済み`billings`があればそちらへ、無ければ前受行へ回る
  （19章19-5節）。
- 返品・値引行を明細入金から直接指定する場合の符号の組み合わせ: `docs/decisions.md` の「入金・消込」節参照。

---

## 17. 入金入力画面の実装

締め得意先（請求単位／伝票単位）専用の新規登録画面。都度得意先（内税明細単位／伝票単位（都度））の入金は明細入金画面
が担う。

### 17-1. 仕様

判断理由は `docs/decisions.md` の「入金・消込」節（締め入金）。

1. **`receipts`の明細行は支払手段の内訳（入金方法＋金額＋行摘要）とする。**
   入金先口座は行単位（入金方法マスタの
   `requires_bank_account`が立つ行のみ）、手形期日も行単位（`requires_bill_due_date`が立つ行のみ）
   で持つ。
2. **請求への充当（`billing_number`／`allocated_amount`／`fee_adjustment_amount`）は
   `receipt_allocations`テーブルへ分離し、画面には表示しない内部データとする。** 保存時に`receipts`の明細行合計額を
   確定済み`billings`の未消込残額へ古い順に自動配分し、`receipt_allocations`へ書き込む（配分
   ロジックは16章の`SettlementAllocator`）。
   詳細なテーブル定義は`docs/database-schema.md` 2.10節・2.10-1節を参照。
3. **画面には請求残高（得意先確定時点の未収額合計）を表示する。** 充当先の一覧は表示しない。
4. **機能は新規登録、既存伝票番号による読込、読込後の訂正・取消。** 訂正・取消の詳細は19章。
5. **振込手数料差額（`fee_adjustment_amount`）は入力しない。** 本画面が新規登録する充当行は常に`0`。
   振込手数料は入金方法「振込手数料」の明細行として登録する（product-spec.md共通業務ルール4）。

## 18. 明細入金画面の実装

都度得意先（内税明細単位〔`tax_unit=3`〕／伝票単位（都度）〔`tax_unit=4`〕）専用の新規登録画面。締め得意先（請求単位／伝票単位）の
入金は入金入力画面が担う。消込サービス（`SettlementService`、16章）・明細請求書発行・
`detail_receipts`テーブル・採番系列と組み合わせ、`detail_receipts`へ書き込む唯一の入口になる。

### 18-1. 仕様

| # | 論点 | 仕様 |
|---|---|---|
| 1 | 充当先の粒度 | 売上伝票タブ＝**売上明細行**単位（`target_type=1`）、明細請求書タブ＝**明細請求書まるごと1行**（`target_type=2`）。請求書単位とするのは`docs/database-schema.md` 2.11節のスキーマに合わせるため |
| 2 | 明細行の金額 | **読み取り専用**（常に対象の全額または残額を充当）。手入力での減額はしない |
| 3 | 手形期日 | **画面に持たない**。`detail_receipts`に`bill_due_date`列が無いため、入金方法の選択肢から手形（`requires_bill_due_date=1`）を除外する（18-2参照） |
| 4 | 前受金 | **無し**。充当先がNULLの行は作らない（入金入力画面の前受・過入金行とは対照的） |
| 5 | 手数料差額 | 常に`0`（入力しない。17章5） |
| 6 | 訂正・取消 | 新規登録＋既存伝票番号による読込に加え、読込後の訂正・取消が可能（19章） |

**1・2の帰結（既知の制約）**: 「明細請求書の一部の売上だけ入金があった」ケースは、請求書タブではなく**売上伝票タブから
該当売上明細行を個別に取り込んで対応する**（直接指定を先に確定する16-4の配分で正しく処理される）。

判断理由は `docs/decisions.md` の「入金・消込」節（明細入金）。

**伝票単位（都度）（`tax_unit=4`）の得意先の扱い**（判断理由は `docs/decisions.md` の「入金・消込」節）:

| # | 論点 | 仕様 |
|---|---|---|
| 1 | 明細請求書タブ | 使えない（`target_type=2`は無い）。得意先を確定した時点でタブを無効にする |
| 2 | 売上伝票タブの粒度 | **伝票まるごと**。上段リストは伝票単位（税込合計）で表示し、取り込むと伝票の全行が明細行（`target_type=1`）になる |
| 3 | 明細行の金額 | 各行の`amount`、伝票の最終行（行番号が最大の行）だけ`amount + slip_tax_amount`。合計が伝票の税込合計になる。一部入金はできない |
| 4 | 複数伝票 | 1回の入金で複数の伝票を取り込める |
| 5 | 税額の見せ方 | 充当額（3）は変えず、**画面表示だけ**で税額を行から分ける。右の明細リストは各行を税抜で表示し、リスト下に「伝票消費税」と「税込合計」のフッタを出す（上段の伝票リストの残額は税込）。左の入金登録は各行（最終行を含む）の金額を税抜で表示し、フッタの《今回入金額》の上に「伝票消費税」（取り込んだ伝票の合計。右のフッタと同じ見た目）を出す。税額は最終行の入金に載っているため、入金方法・口座は最終行のものが適用される。《今回入金額》は税込のまま（各行の金額＋伝票消費税＝今回入金額）。読込（訂正）時は`sales.slip_tax_amount`を引いて同じ表示にする |

### 18-2. 候補条件・拒否条件

骨格は、候補条件2本＋トランザクション内再確認＋`receipt_amount = Σallocated`＋同一tx内
`SettlementService.RecalculateForBillingGroupAsync`呼び出しである（`DetailReceiptEntryService`）。
その上で次の条件を課す。

1. **候補条件は「未消込または一部消込」とする。** 売上伝票タブの候補金額は**残額**（`sales.amount − sales.settled_amount`）
2. **`Σallocated_amount`（=`receipt_amount`）が0になる保存は拒否する。**
3. **`Σallocated_amount`は0より大きい値のみ許可する**（入金入力画面と同じ規則）。行単位のマイナス
   （返品・値引の売上明細行を直接指定するケース）は許可し、正の行との差引を認める。返品行
   単独・返品合計が正の行を上回るケースは保存時に拒否される（その返品は将来の売上と相殺
   するまで「未消込」のまま残る）
4. **金額ゼロを候補から除外する。** 売上明細行の残額が0、明細請求書の`total_amount = 0`は
   候補にしない
5. **明細請求書タブの「この請求書を指す明細入金が存在しない」条件に`!IsDeleted`を付ける。**
6. **保存時に`detail_invoice.total_amount == Σ(連携先売上明細行のamount)`を照合し、不一致なら
   丸めずに拒否する。**
7. **入金方法が振込以外の行は`bank_account_code`を必ず`null`にする**
8. **入金方法の選択肢から手形（`requires_bill_due_date=1`）を除外する。** 除外は入金方法マスタのフラグで表現し
   （27章）、専用フラグは持たない。手形を含まない選択肢（現金／振込／相殺等）のみ表示する
9. **同時実行制御は既存のrowversion楽観的排他に委ねる（追加のロックは実装しない）。** 2人が同じ売上明細行に
   同時に全額入金しようとした場合、`SettlementService.RecalculateForBillingGroupAsync`が対象の
   `Sales`行をtracking付きで読み込み・更新するため、後にコミットする側はrowversion不一致で
   `DbUpdateConcurrencyException`→`SlipConcurrencyException`で弾かれる。`detail_receipts`自体に一意制約は付けない

10. **伝票単位（都度）（`tax_unit=4`）の得意先は、明細請求書を指定した行を拒否する。** 売上伝票の直接指定は、伝票の全行がそろい、各行の充当額が18-1の「伝票単位（都度）の扱い」3のとおりであることを保存時に検証し、満たさなければ拒否する（一部の行だけ・一部の金額だけの入金を拒否）。候補は全行が未消込の伝票に限る

判断理由は `docs/decisions.md` の「入金・消込」節（明細入金）。

### 18-3. 実装構成

- `DetailReceiptEntryService`（Application/Receipt）: `GetSalesLineCandidatesAsync`／
  `GetDetailInvoiceCandidatesAsync`（画面表示用の候補取得）、`SaveNewAsync`（新規登録。金額は
  利用者の入力に頼らずトランザクション内で候補条件を再実行してサーバー側で確定する）、
  `GetByNumberAsync`（読込）、訂正・取消（19章）
- `DetailReceiptQueryService`（Application/Receipt）: 伝票検索モーダル用の検索
  （`ReceiptQueryService`と対称）。`SlipSearchTarget.DetailReceipt`
- `DetailReceiptEntryViewModel`／`DetailReceiptLineViewModel`（Presentation/Receipt）:
  入金入力画面の明細行パターンと、明細請求書発行画面の候補→明細取込パターンを合成
- `DetailReceiptEntryWindow.xaml`（Presentation/Receipt）: 左＝入金登録の明細行、右＝上段タブ
  （売上伝票／明細請求書）＋下段の選択伝票明細。売上伝票タブは行単位で取込み、明細請求書タブは請求書単位（上段リストの行から
  まるごと取込み、下段は参考表示・読み取り専用）
- メインメニューに「入金 > 明細入金」（`screen_key = detail_receipt_entry`、`menu_code = MNU_DETAIL_RECEIPT`）

## 19. 入金の取消・訂正の実装

`ReceiptEntryService`／`DetailReceiptEntryService`は`UpdateAsync`（訂正）・`CancelSlipAsync`（取消）・
`EvaluateEditLockAsync`（編集ロック判定）を持ち、入金入力・明細入金の両画面の「取消 (F8)」・保存(F10)
に配線される。消込の巻き戻し自体は16章の`SettlementService.RecalculateForBillingGroupAsync`
（得意先単位の全件再計算）を呼ぶだけで実現する（売上入力の`SalesService.UpdateAsync`／
`CancelSlipAsync`と同じ設計）。

### 19-1. `receipts`の編集ロックに請求締めスナップショット条件を加える

`BillingClosingService.BuildCandidatesAsync`（9章）は締め処理時に`receipt.Amount`の合計を
`billing.CurrentBillingAmount`へスナップショットとして焼き込み、以後再計算しない。
このため`receipts`の編集ロックには月次締めに加えて「請求締めスナップショット」条件を課す。
`detail_receipts`には追加条件は不要。判断理由は `docs/decisions.md` の「編集ロック・取消」節（入金の編集ロック）。

### 19-2. 編集ロック方針

| 伝票 | ロック条件 |
|---|---|
| `receipts`（締め入金） | (a) 月次締め: `customer_code`＋`receipt_date`の年月に対応する確定済み`monthly_closings`が存在する（判定は`MonthlyClosedService.IsClosedAsync`に集約。請求集約先の確定も含む）。(b) 請求締めスナップショット: `receipt_date <= MAX(その得意先の確定済みbilling.billing_date)` |
| `detail_receipts`（明細入金） | 月次締めのみ |

判定結果の型は既存の`SalesEditLock`（`bmcs_app.Domain.Calculations`の
readonly record struct）を再利用する。専用の編集ロック判定クラス（`SalesEditLockService`
相当）は置かず、`ReceiptEntryService.EvaluateEditLockAsync`／`DetailReceiptEntryService.
EvaluateEditLockAsync`として各サービスの public メソッドに実装する（判断理由は `docs/decisions.md` の
「編集ロック・取消」節）。

請求締めスナップショットに抵触して訂正・取消できない場合は、締め解除してから操作する
（`BillingReleaseService.ReleaseByBillingDateAsync`は最新の確定`billings`のみ解除可能という既存制約と整合する）。

### 19-3. 明細入金（detail_receipt）の訂正は充当先の追加を許さない

訂正で変更できるのは入金日付・伝票摘要（伝票単位）、各行の入金方法・入金先口座・行摘要、および
**行の削除**のみ。新しい充当先（売上明細行・明細請求書）の追加はできない（追加したい場合は
別伝票で登録する）。`DetailReceiptLineCorrection`（訂正用の行入力型）は`TargetType`等の充当先
フィールドを持たない。

**伝票単位（都度）（`tax_unit=4`）の得意先は、行の削除を売上伝票まるごとでしか行えない。** 1つの売上伝票に対応する行の一部だけを削除すると一部入金になるため、残る行が売上伝票ごとに全行そろっていることを保存時に検証し、満たさなければ拒否する。

**既存行の`AllocatedAmount`／`FeeAdjustmentAmount`は訂正時に再計算せず、読込時の
値をそのまま保持する。** 候補判定（`BuildSalesLineCandidateQuery`／`BuildDetailInvoiceCandidateQuery`）
も再実行しない。判断理由は `docs/decisions.md` の「入金・消込」節（明細入金）。

`receipts`（締め入金）は候補概念が無く充当は完全に内部自動計算のため、訂正は金額・入金方法・
行の追加削除すべて自由（`receipt_allocations`は訂正のたびに全面再構築する。19-4節）。

### 19-4. `UpdateAsync`の実装（行単位の差分方式）

売上入力の`SalesService.UpdateAsync`と同じ「行単位の差分」方式を採る（判断理由は `docs/decisions.md` の
「入金・消込」節〔明細入金〕）。

**`ReceiptEntryService.UpdateAsync`の処理順**（`receipts`本体は行単位の差分、`receipt_allocations`は
全面再構築）:

1. `ValidateLines`（新規登録と共通）
2. 対象`receipts`行を取得 → `SlipConcurrencyGuard.EnsureLineSetUnchanged` → 編集ロック判定（訂正前）
3. 行diff（更新・論理削除・追加）を適用
4. 編集ロック判定（訂正後。新しい`receipt_date`で再判定）
5. 対象伝票の`receipt_allocations`を全部論理削除 → **ここで`SaveChangesAsync`を1回呼ぶ**
6. `GetOutstandingBillingsAsync`で請求残高を再取得 → 新しい合計額で`BuildAllocationLines`を実行 →
   新しい`receipt_allocations`行を追加
7. `SaveChangesAsync` → `SettlementService.RecalculateForBillingGroupAsync` → コミット

手順5で`SaveChangesAsync`を挟む（`docs/architecture.md` 6章の「1ユースケース内で複数回
`SaveChangesAsync`」の許容ケース。理由〔罠〕は `docs/decisions.md` の「トランザクション・採番・非同期」節）。

**`DetailReceiptEntryService.UpdateAsync`は単一フェーズ**（候補クエリを一切呼ばないため、
`SaveChangesAsync`を挟む必要がない）:

1. 対象`detail_receipts`行を取得 → `SlipConcurrencyGuard.EnsureLineSetUnchanged` → 編集ロック判定（訂正前）
2. 入力に無い既存行番号を含んでいたら（＝追加しようとした）例外
3. 既存行を`DepositMethodCode`／`BankAccountCode`／`LineRemarks`で上書き、入力に無い既存行は論理削除
   （全行削除になる場合は例外。「取消をご利用ください」と案内する）
4. **`receiptAmount = Σ AllocatedAmount`（生き残った行のみ）を生き残る全行へ書き直す**
   （伝票単位の全行同値不変条件を保つ。一部の行だけ論理削除すると崩れるため）
5. 編集ロック判定（訂正後）→ `TouchAll` → `SaveChangesAsync` →
   `SettlementService.RecalculateForBillingGroupAsync` → コミット

### 19-5. 締め解除済み`billings`への再充当は付け替えない

`receipts`の訂正で`receipt_allocations`を全面再構築する際、`GetOutstandingBillingsAsync`は
`BillingStatus.Confirmed`の`billings`のみを対象にする。したがって、訂正前に確定済み`billings`へ
充当されていた`receipts`が、その後`billings`が締め解除された状態で訂正されると、
再構築後の`receipt_allocations`はその`billings`を対象外にする（別の確定済み`billings`があれば
そちらへ、無ければ前受行へ回る）。締め解除は既存の`receipt_allocations`を付け替えない（16章「既知の限界」、判断理由は
`docs/decisions.md`の「締め・請求・月次」節）ため、この挙動になる。

### 19-6. ViewModelの構成

`ReceiptEntryViewModel`／`DetailReceiptEntryViewModel`は、`SalesEntryViewModel`のパターンに
合わせた構成とする。

- `IsExistingLoaded`（既存伝票を読み込んだか。得意先コードの読取専用化にのみ使う）と
  `IsEditLocked`（`EvaluateEditLockAsync`の結果）を分離し、`IsEditable`（プレビューモードでなく、
  かつ`!IsExistingLoaded || !IsEditLocked`。ロックされていなければ既存伝票も編集できる）と
  `IsHeaderLocked`（`= !IsEditable`。ヘッダー欄の入金日付・摘要の`IsReadOnly`に使う）を合成プロパティとして持つ。
- `LookupAsync`（伝票No.欄でのEnter読込）は、得意先を`customerService.GetByCodeAsync`で再取得
  して`_customer`へセットする（`CanSave`の前提）。
- 保存(F10)は`_loadedXxxNumber`（読込中の伝票番号）の有無で新規登録／訂正を分岐し、取消(F8)を
  `CancelSlipAsync`に配線する。`DetailReceiptEntryViewModel`は`CanAddNewTarget =>
  _loadedDetailReceiptNumber is null`により、F2（候補からの取込）を訂正モードでは常に不可にする
  （19-3節）。
- 得意先コード欄のみ`IsExistingLoaded`を使い、訂正モードでも得意先の付け替えは不可とする。

## 20. 消込キャッシュの整合性

消込キャッシュ列（`sales.settlement_status`／`sales.settled_amount`／`receipt.allocation_status`／
`detail_receipt.allocation_status`の4つ）は、入金明細の実集計と常に一致していなければならない。
この一致を成り立たせる構造上の根拠（20-1・20-2）、不変条件（20-4）、回帰検知の仕組み（20-3）、
既知の制約（20-5）を本章にまとめる。判断理由は`docs/decisions.md`の「入金・消込」節。

### 20-1. キャッシュ列の書き手

上記4カラムへの代入は`SettlementService`（`ApplySettlement`／`ApplyReceiptAllocationStatus`／
`ApplyDetailReceiptAllocationStatus`）の1箇所に限られる。例外は新規追加行への一時的な
プレースホルダ2箇所のみである。

- `SalesService.UpdateAsync`の新規行追加ループ（`SettlementStatus.Unsettled`／`SettledAmount = 0m`）
- `ReceiptEntryService`／`DetailReceiptEntryService`の新規保存（`AllocationStatus.Unallocated`）

いずれも値を書いた**同一トランザクション内**で必ず`SettlementService.
RecalculateForBillingGroupAsync`が呼ばれる（各メソッドの末尾）ため、プレースホルダのまま
コミットされることはない。

### 20-2. 再計算を呼ばない書き込み経路が値を狂わせない根拠

`RecalculateForBillingGroupAsync`を呼ばない書き込み経路のうち、消込キャッシュに影響しうるものは
次の3つである。いずれも呼ばなくても値は狂わない。

- **`BillingClosingService.ConfirmAsync`**（締め処理）: 対象の`sales`行へ新しい`billing_number`を
  割り当てる（`billing_number = NULL` → 新規`billing_number`）が、`RecalculateClosingAsync`は
  `billing_number`ごとにグループ化し、`billing_number IS NULL`の行は`pool`を常に`0`として扱う
  （グルーピングキーが`null`かどうかで分岐しており、`receipt_allocations`の内容を見ない）。
  新しく確定した`billing_number`は同一トランザクション内で今まさに作られたものであり、それを指す
  `receipt_allocations`が事前に存在することはあり得ない（`billings`へのFK制約上、存在しない
  `billing_number`を指す`receipt_allocations`は作れない）ため、締め前後で対象行の`pool`は`0`の
  まま変化しない。
- **`DetailInvoiceService.IssueAsync`**（明細請求書発行）: 対象の`sales`行を`detail_invoice_
  sales_line`で明細請求書に連携させる。`RecalculateDetailAsync`は連携済みの行を「直接指定分 +
  請求書経由の残額配分」で計算するが、発行直後の請求書には`detail_receipts`が存在し得ない
  （FK制約上、存在しない請求書番号を指す`detail_receipts`は作れない）ため`pool = 0`となり、
  請求書経由の配分は常に`0`。連携前（直接指定のみで計算）と連携後（直接指定 + 0）の結果は
  同じになる。
- **`DetailInvoiceService.CancelAsync`**（明細請求書取消）: 連携解除の前提として「連携先の
  売上明細行がすべて未消込（`SettlementStatus.Unsettled`）」を既存ガードで強制している
  （取消時のチェック、12章）。連携解除の前後で対象行が
  「請求書経由（pool=0のため寄与0）」から「非連携（直接指定のみ）」に移るだけであり、
  ガードにより連携解除前の値が既に`0`であることが保証されているため、値は変化しない。

新しい書き込み経路を追加するときは、この3経路と同様に「呼ばなくても値が狂わない」根拠を
確認するか、`RecalculateForBillingGroupAsync`を呼ぶこと。

### 20-3. 再計算差分ゼロの回帰テスト

`SettlementService.RecalculateForBillingGroupAsync`は「値が実際に変わった行だけ」を更新する設計
（`docs/architecture.md` 9章）であるため、キャッシュ列が実態と一致していれば、どの得意先に対して
呼んでも更新件数は0件になる。`tests/bmcs_app.Application.Tests/Receipt/SettlementPhaseReviewTests.cs`
は開発用ライブDBの全得意先に対して再計算を呼び、更新件数0件を確認する恒久的な回帰テストである
（得意先ごとにトランザクションを開始・ロールバックし、データは変更しない）。新しい書き込み経路が
再計算の呼び出しを漏らした場合、このテストの実行時にいずれかの得意先に差分が出て検出できる。

### 20-4. 整合性の不変条件

20-3はプロダクションコードの計算ロジック（`SettlementStatusCalculator`／
`AllocationStatusCalculator`）自体に誤りがあった場合には検出できない。計算ロジックを経由しない
生SQLで次の不変条件を確認でき、いずれも該当0件でなければならない。

対象額（`target`）は16-1のとおり`amount`だが、伝票単位（都度）（`tax_unit=4`）の伝票の最終行だけ
`amount + slip_tax_amount`になる（`SettlementTargetCalculator`）。

```sql
WITH t AS (
  SELECT s.settled_amount, s.settlement_status,
         s.amount + CASE WHEN s.tax_unit = 4 AND s.line_number = (
                       SELECT MAX(o.line_number) FROM dbo.sales o
                       WHERE o.sales_slip_number = s.sales_slip_number AND o.is_deleted = 0)
                     THEN s.slip_tax_amount ELSE 0 END AS target
  FROM dbo.sales s WHERE s.is_deleted = 0)
-- sales: settled_amount が対象額を超えていないか
SELECT COUNT(*) FROM t WHERE ABS(settled_amount) > ABS(target);
-- sales: settlement_status とカラム値の不整合（WITH は1文にしか効かないので、同じ WITH t を付けて実行する）
SELECT COUNT(*) FROM t WHERE settlement_status <> (
  CASE WHEN settled_amount = 0 OR target = 0 THEN 1
       WHEN SIGN(settled_amount) = SIGN(target) AND ABS(settled_amount) >= ABS(target) THEN 3
       ELSE 2 END);
-- receipt / detail_receipt: allocation_status と伝票ごとの充当額合計から導いた状態の不一致（JOINで集計）
-- detail_receipt: receipt_amount が同一伝票の全行で同値であること
```

---

## 21. 得意先元帳・現在残高

### 21-1. スコープ

サービス層（元帳データのマージ）＋ViewModel＋View（画面）までを範囲とする。現在残高の表示は21-5、伝票プレビューは21-6を参照。

印刷は「印刷」ボタンから行う。画面の得意先・期間の元帳を取り直して帳票にし、帳票プレビュー画面を開く
（そこから印刷・PDF保存。`docs/report-spec.md` 2-3節）。元帳を表示していない間（得意先未指定）は押せない。

### 21-2. 残高・消費税・入金の表し方

判断理由は`docs/decisions.md`の「元帳・画面」節。

- **残高は税込。消費税を独立した明細行として時系列に挿入する。** `tax_unit=1`は請求締め済み区間は
  `billing.tax_amount`（確定値）を`billing_date`の行、未締め区間は
  `ConsumptionTaxCalculator.CalculateExternalTaxBuckets`で仮計算した額を期末日付の行として挿入する。
  `tax_unit=2`・`4`は伝票ごとの`slip_tax_amount`をその伝票の直下に1回だけ挿入する。`tax_unit=3`は
  `amount`が既に税込なので消費税行を作らない。
- **入金の残高影響は常に入金日付の独立行で発生させる。** 都度得意先の売上行の右側には
  「入金日付・入金No」を消込の**証跡**として表示するが金額は載せない（`ReceiptAmount`をnullの
  ままにする）。
- 1つの売上明細行に複数の入金が証跡として紐づく場合、2件目以降は売上側の列を空欄にした行として
  直下に続ける。
- 繰越は**全期間積み上げ**で算出する。`monthly_closings`／`billing.previous_balance`を起点に
  使わない。
- 解除済みデータ（`billing.billing_status=2`）は残高計算の対象外（product-spec.md「解除済＝集計
  対象外」）。

### 21-3. アーキテクチャ

マージ・時系列化・残高推移・仮計算税・消込証跡はすべて Domain の純粋関数に置き、Application層は
クエリして渡すだけにする（`SalesEditLockEvaluator`と同じ方針）。月次締めも同じ関数を使う。

- `src/bmcs_app.Domain/Calculations/CustomerLedgerBuilder.cs`: マージ本体。`Build(CustomerLedgerInput)`
  が`CustomerLedgerResult`（先頭が繰越行のエントリ一覧＋各種合計）を返す。仮計算消費税は
  `ProvisionalTaxAsOf(customer, salesLines, asOf)`という**日付の関数**として定義し、期間境界
  （`PeriodFrom`の前日／`PeriodTo`）で差分を取る。
- `src/bmcs_app.Domain/Calculations/LedgerReceiptPairing.cs`: 都度得意先の消込証跡を作るための
  紐づけ。**表示専用であり残高計算には使わず、金額の按分を一切行わない**（残高は
  `DetailReceipt.AllocatedAmount`を明細入金行ごとの独立行として計上する）。直接指定（`target_type=1`）はエンティティが対象を直接持つため単純な参照、明細請求書指定
  （`target_type=2`）は連携する**すべて**の売上明細行に証跡として結びつける（どの明細行にいくら
  充当されたかの厳密な按分は行わない）。
- `src/bmcs_app.Application/Ledger/CustomerLedgerQueryService.cs`: `GetAsync(customerCode, from, to)`が
  得意先の全期間・未削除の売上・入金・（締め得意先のみ）確定済み請求を読み、`CustomerLedgerBuilder`に
  渡す。**`receipt_allocations`は一切参照しない**（21-4参照）。請求集約グループの分岐（請求集約先は
  グループ全体の`Sales`／`Receipts`を渡す、請求集約元は取引履歴のみモードでSales行のみを返す）は
  28-9節を参照。

### 21-4. 既知の制約・責務分担

判断理由は`docs/decisions.md`の「元帳・画面」節。

- **元帳は`receipt_allocations`を参照しない。** 締め解除後に解除済み`billings`を指す充当行が
  残っていても、元帳には影響しない。
- **元帳が正、`billings`は締め時点のスナップショットである。** 元帳の残高と
  `billing.current_billing_amount`がずれても、検出して例外を投げない。請求締め済み・月次締め済みの
  期間への新規登録・日付変更は25章（請求締め分）・29章（月次締め分）で禁止している。
- **税計算の不整合は元帳側で検査しない。** `tax_unit=2`の`slip_tax_amount`のずれは
  請求締め（`BillingClosingService.CalculateTaxSummary`）が検出する。

### 21-5. 現在残高の表示

得意先元帳画面（`CustomerLedgerViewModel`）は**検索期間とは独立した**「現在残高」
（本日時点の残高）を表示する。得意先確定時（`ApplyCustomerAsync`）と表示(F5)実行時
（`SearchCommand`）の両方で`CustomerLedgerQueryService.GetBalanceAsOfAsync`
（`GetAsync(code, asOf, asOf).ClosingBalance`と同値）を呼んで都度再計算する。期間From/Toを
過去の月に変更しても「現在残高」自体は連動しない（「前月繰越／今回」集計とは別の独立表示）。
ウィンドウ間の変更通知は持たず、開いたままの画面は他画面の更新を自動では反映しない。

### 21-6. 伝票プレビュー

判断理由は`docs/decisions.md`の「UI・入力・キーボード操作」「元帳・画面」節。

**方針**: 専用のプレビュー画面は作らず、既存の売上入力（`SalesEntryWindow`）・入金入力
（`ReceiptEntryWindow`）・明細入金（`DetailReceiptEntryWindow`）を読み取り専用（プレビュー）
モードで開く。元帳の行を`Enter`／ダブルクリックで活性化する
（`RowActivationBehavior`、`CustomerLedgerViewModel.OpenSlipPreviewCommand`）と対応する画面が
非モーダル・毎回新規ウィンドウで開く（既存の`WindowService.Show`と同じ方式）。

**行の種別→開く画面の対応**（`OpenSlipPreview`）:

| 行の種別 | 開く画面 | 補足 |
|---|---|---|
| `Sales`かつ`SalesSlipNumber`あり | 売上入力 | |
| `Sales`かつ`SalesSlipNumber`なし（消込証跡の継続行。都度得意先のみ） | 明細入金 | 実体は`ReceiptSlipNumber`に入った`detail_receipts`番号 |
| `Receipt` | 得意先が都度（`TaxUnit`が内税明細単位／伝票単位（都度））なら明細入金、それ以外は入金入力 | `ReceiptSlipNumber`は`receipts`/`detail_receipts`どちらの番号かを区別する情報を持たないため、税区分で分岐する（登録後不変） |
| `ConsumptionTax`かつ`SalesSlipNumber`あり（伝票単位） | 売上入力 | |
| `ConsumptionTax`（請求単位の確定額・未締め仮計算）／`OpeningBalance` | 開かない | 辿れる伝票が無い。ステータスバーに理由を表示するのみ |

**`WindowService.Show`の`configure`パラメータ**（`ShowDialog`と同じ位置づけ）は、
プレビュー対象の伝票No.（`PreviewSlipNumber`）をセットするだけの薄いコールバックとし、
実際の読込（DBアクセス）は行わない。読込は各`LoadAsync`の末尾で
`PreviewSlipNumber`を見て行う。

**読み取り専用化は3画面それぞれに個別実装する**（共通基底クラスは作らない）。入金入力・明細入金は既存の`IsExistingLoaded`/`IsEditLocked`/`IsEditable`/
`IsHeaderLocked`の枠組みに`!IsPreviewMode`を混ぜ、売上入力は`IsEditable`/`IsHeaderLocked`を
持つ。**編集ロック中（`IsEditLocked`）の既存UXはプレビューとは別の機能であり、変えない**
（編集ロック中でも入力欄自体は触れて保存だけ不可、という挙動）。

`New`・検索モーダル・伝票読込・複写・保存・取消の各コマンドは、`CanExecute`
（`private bool CanEdit => !IsPreviewMode`を合成）で塞ぐ。取消系コマンド（`DeleteSlipAsync`）は
`CanExecute`とコマンド本体先頭の`if (IsPreviewMode) return;`の二重で防御する。

明細行グリッドは`IsEnabled="{Binding IsEditable}"`で`ItemsControl`ごと無効化する（明細行全体が
灰色になる）。入金入力・明細入金の`IsEnabled`バインドは`ScrollViewer`ではなく内側の`ItemsControl`に
付ける（編集ロック中の既存伝票でもスクロールできる）。

**Escで閉じられる**（3画面それぞれの`.xaml.cs`の`PreviewKeyDown`で`IsPreviewMode`のときだけ
`Close()`する。通常の編集セッションは対象外）。

**既知の制約**:
- プレビューを開いた後に元伝票が削除・取消されていた場合、空欄・無効化・タイトル「プレビュー」の
  ウィンドウが残る。プレビューは新しいDIスコープ・DbContextで開くため常に最新DBを見に行く設計
  であり、元帳表示時点のスナップショットと食い違うことは正常な業務オペレーションとして許容する。
- `WindowService.Show`は`Owner`を設定しない（`ShowDialog`と異なる）ため、同じ行を複数回活性化すると
  同じ伝票のプレビューが複数枚開く。非モーダル・毎回新規ウィンドウという方針の範囲内として許容する。
- プレビュー中の伝票No.欄等は`IsReadOnly`のみで`KeyBinding`自体は残るため、`Enter`を押しても
  次項目へフォーカス移動しない（`EnterKeyNavigationBehavior`は独自の`KeyBinding`を持つ要素を
  スキップするため）。`Tab`は機能する。
- `CustomerLedgerBuilder`が生成する`LedgerEntryKind`は`OpeningBalance`/`Sales`/`ConsumptionTax`/
  `Receipt`の4種のみで受注（`orders`）の行は無いため、`OrderEntryWindow`はプレビューモードを
  持たない。

---

## 22. 帳票基盤・納品書の実装

### 22-1. スコープ

帳票基盤（全帳票が同じ仕組みで出力できること）と、それを使う納品書を対象とする。

### 22-2. 関連資料

- 実装構成（`ReportPagination`・`DeliveryNoteService`・`ReportDocumentBuilder`・`ReportPrintService`・
  `ReportPreviewDialog`等）、納品書のレイアウト・税単位別の税額計算・フッター表示・適格請求書として
  扱わないこと: `docs/report-spec.md` 2章（2-0・2-1節）。
- 得意先元帳の帳票（毎ページ繰越フッター、`CustomerLedgerDocumentBuilder`）: `docs/report-spec.md` 2-3節。
- 層配置: `docs/architecture.md` 4章補足・5章補足。
- 判断理由（帳票エンジンの選定、保存直後の印刷導線、`MarkIssuedAsync`の`ReloadAsync`、
  `DocumentViewer`の`ControlTemplate`、A4寸法と`PrintTicket`、`Foreground`の明示など）:
  `docs/decisions.md`の「帳票」節。

### 22-3. 納品書一括発行画面

`DeliveryNoteBulkIssueWindow`／`DeliveryNoteBulkIssueViewModel`。メニュー「受注・売上＞納品書一括発行」（`screen_key=delivery_note_bulk_issue`、権限レベル1）。

- 一覧は`DeliveryNoteService.GetUnissuedAsync`（`delivery_note_issued_at IS NULL`の売上を伝票単位に集約、伝票日付の古い順）を画面表示時に全件ロードし、絞り込みはメモリで行う。条件は伝票日付の期間（任意、空欄は無制限）と得意先コード（1社、完全一致、空欄は全社。直接入力のほか、SPACEまたは「...」ボタン（得意先元帳と同じ表記）で得意先検索モーダル`CustomerSearchDialog`から選べる。税単位の制限なし）で、**条件を変えた時点で即座に再適用する**（検索ボタンは無い）。「再読込」ボタンはDBから読み直す。
- 初期状態は全行選択。チェックを外した伝票は発行しない。「全選択」「全解除」と「一括発行」の対象は、絞り込み後に表示されている行だけ。「一括発行」は確認ダイアログの後、選択行を順に`GetAsync`→`DeliveryNoteDocumentBuilder`→`ReportPrintService.Print`→成功時のみ`MarkIssuedAsync`で処理する。プリンタは納品書の既存のプリンタ設定に従う。
- 1枚失敗しても続行し、行ごとの「結果」列に「発行済」または失敗理由を表示する。発行済の行は選択が外れ、同じ画面内で再実行しても重複発行されない。失敗行は選択が残り、そのまま再実行できる。

---

## 23. 請求書・明細請求書の実装

### 23-1. スコープ

締め得意先向け「請求書」・都度得意先向け「明細請求書」の印刷を実装している。`ReportKind.Invoice`／
`ReportKind.DetailInvoice`は帳票基盤（`PrinterSettings`の4項目に対応）に用意されている。

適格請求書の記載事項（発行者の名称・登録番号／取引年月日／取引内容と軽減税率の付記／
税率ごとに区分した対価の額と適用税率／税率ごとの消費税額／交付を受ける者の名称）は
すべて満たす。レイアウト詳細・帳票基盤の共通化内容は`docs/report-spec.md` 2-2節を参照
（重複させないためここには書かない）。判断理由は`docs/decisions.md`の「税・端数」「帳票」節。

### 23-2. 税率別内訳の「適用税率」表示

`billings`／`detail_invoices`は税種別区分ごとの確定金額（標準税率・軽減税率・非課税の
固定5カラム）のみを保持し、税率(%)そのものは持たない（`docs/database-schema.md` 2.12・
2.13節）。適格請求書は税率ごとの対価の額に加えて「適用税率」自体も法定記載事項であるため、
このままでは印字できない。

一方、明細を構成する`sales`行は税単位によらず必ず`tax_rate`をスナップショットとして持つ
（2.9節）。そこで`ConsumptionTaxCalculator.ResolveConfirmedBuckets`（Domain、純粋関数）が、
**金額はヘッダーの確定値をそのまま使い、税率(%)ラベルだけを該当する税種別区分を持つ
明細行から拝借する**方式で内訳（`TaxRateBucket`）を組み立てる（明細行から金額を丸め直さない）。

対価額・税額がともに0の区分は表示しない（`CalculateExternalTaxBuckets`と同じ「0円の
区分は載せない」扱い）。明細行に該当区分が無い場合（下記23-3の締め解除済み・取消済み）は
税率0でフォールバックする。

### 23-3. 締め解除済み・取消済みを指定した場合の挙動

締め解除（`BillingReleaseService`）は`sales.billing_number`を`NULL`に戻し、明細請求書の
取消（`DetailInvoiceService.CancelAsync`）は`detail_invoice_sales_lines`を物理削除する
（12-1節）。どちらもヘッダーは非破壊のため、解除済み・取消済みの番号を指定して
印刷すると**明細0件・ヘッダーの確定金額のみ**が返る（12章の明細請求書の取消と同じ挙動。
請求書側も同様に扱う）。印刷自体は禁止しない。

明細請求書のみ、取消済み（`InvoiceStatus = Cancelled`）は画面の印刷ボタンを無効化する
（F8の`CanCancel`が発行済みのみ許可するのと対称。取消済みは明細0件になり印刷の実用性が
低いため）。締め得意先の請求書は`InvoiceService.GetByNumberAsync`自体は確定・解除済みの
どちらでも取得できるが、請求締め処理画面の一覧（9-7節）は確定済みしか
表示しないため、その画面からは解除済みを選んで印刷することはできない。

### 23-4. 請求書の印刷導線: 請求締め処理画面

請求書の印刷導線は、専用の発行画面を新設せず、請求締め処理画面（`BillingClosingWindow`）の
結果一覧から選択行を印刷する方式とする。締め確定後も画面を起動直後の状態へリセットせず、
入力条件・結果一覧をそのまま残す。

`BillingClosingViewModel.ConfirmAsync`は確定後に`Results.Clear()`／
`ResetConditionsToDefault()`／`RefreshPreviewAsync()`を呼ばない。次のバッチ（別の締め日区分・
請求日）に進みたい場合は入力条件を変更すればよく、自動再取得
（`OnSelectedClosingDayChanged`／`OnClosingDateChanged`）がその時点で一覧を置き換える。
一覧の抽出条件・選択方式・印刷コマンド（`PrintCommand`、F11・行のダブルクリック／Enter）は
9-7節を参照。

### 23-5. 実装構成

- **Domain**: `ConsumptionTaxCalculator.ResolveConfirmedBuckets`（純粋関数）。
- **Application** (`Billing/`): `InvoiceData`／`InvoiceLine`、`InvoiceService`
  （`GetByNumberAsync`）、`DetailInvoiceData`／`DetailInvoiceLine`、
  `DetailInvoiceService.GetPrintDataAsync`。`DetailInvoiceSalesLineItem`は印刷に必要な
  `Specification`／`UnitName`を持つ。
- **Presentation** (`Reports/`): `InvoiceDocumentBuilder`／`DetailInvoiceDocumentBuilder`。
  `ReportDocumentBuilder`（基底）が`BuildCustomerBlock`／`BuildCompanyInfoBox`
  （代表者印字対応）／`BuildBillingBankAccountsBox`（23-6節参照）／`BuildBreakdownRow`／
  `BuildLabelValue`／`BuildTotalRow`を提供し、`DeliveryNoteDocumentBuilder`も同じ
  ものを使う。
- **配線**: `DetailInvoiceIssueViewModel.PrintCommand`（発行済み読込時のみ有効）＋発行直後の
  確認ダイアログ。`BillingClosingViewModel.PrintCommand`（一覧で選択行がある場合のみ有効）。

### 23-6. 関連事項

- 得意先元帳の帳票要件（毎ページ繰越フッター）と専用のプリンタ設定
  （`ReportKind.CustomerLedger`・`customerLedgerPrinter`）は`docs/report-spec.md` 2-3節を参照。
- 納品書は適格請求書として扱わない（`docs/report-spec.md` 2-1節）。
- 請求書・明細請求書の振込先は得意先ごとに使い分ける。`bank_accounts`は自社の振込先口座
  マスタであり、得意先マスタ`bank_account_code1`／`bank_account_code2`（最大2件）から
  紐づけて請求書・明細請求書へ印字する。帳票側は発行者情報ボックスの直下に固定行数（見出し1行＋2行。1口座1行・
  口座名義は印字しない）の枠を置き、紐づけ0〜1件でも高さがずれないようにする。改ページ用の
  高さ見積り（`FullHeaderHeight`）の詳細は`docs/report-spec.md` 2-2節を参照。
- 請求書のフォーマットは得意先ごとに選ぶ（得意先マスタ`invoice_format`。A＝残高を印字する／B＝残高を
  印字しない）。B でも請求データ（`billings`）は前回請求額・入金額・今回請求額を持ち、印字だけを
  変える（請求締め処理画面の一覧・元帳・入金消込は区分によらない）。印字の詳細は`docs/report-spec.md` 2-2節を参照。

## 24. 受注の訂正

### 24-1. 受注の修正可否

受注入力画面で既存受注を呼び出して修正できるのは、**未売上（`order_status`＝未売上）の伝票のみ**。
一部売上・売上完了・中止済みは読込・表示のみで修正できない（`docs/database-schema.md` 1章・
`docs/product-spec.md`共通業務ルール5と同じ）。`orders`は編集ロック4条件のいずれにも
該当しない（請求・消込の対象外）が、この修正可否だけを別途持つ。判断理由は`docs/decisions.md`の「受注」節。

### 24-2. 編集可否の判定: `OrderEditLockEvaluator`

`SalesEditLockEvaluator`と同形のDomain純粋関数だが、Application層のラッパー
（`SalesEditLockService`相当）は作らない。

判定順は中止済み→売上完了→一部売上で、状態ごとに異なる文言を返す
（`OrderStatusService.CancelSlipAsync`の文言分けに合わせている）。`OrderService.UpdateAsync`と
`OrderEntryViewModel`の両方がこの関数を直接呼ぶ（ViewModelがDomainの純粋関数を直接呼ぶのは
既存パターン。`ConsumptionTaxCalculator`と同様、判定式の正が1箇所にあれば
`docs/architecture.md` 5章「ViewModelは業務ルールを判断しない」の趣旨を満たす）。

### 24-3. `OrderService.UpdateAsync` — 売上側との差異

`SalesService.UpdateAsync`と同じ構成（追跡クエリで現行行を再取得→`SlipConcurrencyGuard`で
排他検出→編集ロック判定→既存行はホワイトリストで上書き・一覧に無い行は論理削除・新規行は
`Max(line_number)+1`で採番→保存）だが、次の点が異なる。

- **明示トランザクションを開始しない**（暗黙トランザクション。`SaveChangesAsync`は1回のみ）。
- **訂正後の編集ロック再判定をしない。**
- **税額確定（`SalesTaxAmountAssigner`相当）・消込再計算（`SettlementService`相当）を行わない。**
  `orders`は税額列を持たず、消込の概念もないため。
- **全行削除を拒否する。** `OrderOperationException("訂正で全行を削除することはできません。
  中止（F8）をご利用ください。")`で拒否する（売上の`UpdateAsync`は全行削除を許容する）。
- **`OrderQuantity >= SalesConfirmedQuantity`の検証をしない**（修正可能なのは未売上限定のため）。

**ホワイトリスト15列**: `OrderDate, CustomerName, ProductCode, ProductName, Specification,
UnitName, OrderQuantity, UnitPrice, Amount, CostPrice, TaxCategory, TaxRate, SlipRemarks,
LineRemarks, InternalRemarks`。除外: `CustomerCode`（得意先は変更不可）、`SubCustomerId`（UIが値を持たず常に
null。将来値を持つようになったときに静かに消えるのを防ぐ）、`AllocatedQuantity`（在庫連携スコープ外）、
`OrderStatus`／`SalesConfirmedQuantity`（所有者は`OrderStatusService`のみ）、監査列、
`RowVersion`。既存行のコピー時に`IsDeleted = false`を明示設定する（下記24-5）。

排他例外は`SlipConcurrencyGuard`が投げる`SlipConcurrencyException`を使う。
`OrderConcurrencyException`は`OrderStatusService.CancelSlipAsync`専用で、両者は
DbUpdateConcurrencyExceptionの変換先として並存する（`OrderEntryViewModel`は保存で前者、中止で後者を捕捉する）。

### 24-4. 画面側: 得意先コードのReadOnly化（受注・売上共通）

`OrderService.UpdateAsync`・`SalesService.UpdateAsync`はいずれも`CustomerCode`の変更を無視する。
受注入力・売上入力の画面では**訂正モード中（`IsCorrectionMode`）は得意先コード欄を`IsReadOnly`にし、
得意先検索コマンドを`CanExecute`で無効化する。コード照会コマンド（`Return`）は無効化せず、
訂正モードでは照会せずに担当者欄へフォーカスを送るだけにする**（無効化すると`Return`の欄送りも
止まり、フォーカスが得意先コード欄に留まるため）。得意先**名**欄は編集可のまま
（宛名の都度書き換え。ホワイトリスト対象）。得意先を誤って登録した伝票は、取消（受注は中止）して
正しい得意先で登録し直す（過去伝票の複写を使える）。

修正不可（一部売上・売上完了・中止済み）の受注を読み込んだ場合は、ヘッダー入力欄
（受注日付・得意先名・摘要）と明細`ItemsControl`・行追加ボタンを`IsEnabled="{Binding
IsEditable}"`（`IsEditable => !IsEditLocked`）で読取専用にする。受注No.欄自体は常に
編集可のままにし（別の受注を検索・読込できるようにするため）、保存ボタンは
`CanSave`（`_loadedOrderSlipNumber is null ? !IsSaved : !IsEditLocked && !IsReloadRequired`）
で無効化する。

### 24-5. 保存失敗後のChangeTracker汚染対策（受注・売上共通）

次の2点で対策する（判断理由は`docs/decisions.md`の「トランザクション・採番・非同期」節）。
①`ApplyLineValues`（受注・`SalesService`の両方）で既存行コピー時に`IsDeleted = false`を明示設定する。
②ViewModel側（`OrderEntryViewModel`・`SalesEntryViewModel`の両方）で、訂正モード中の保存が例外で
失敗したら`IsReloadRequired`を立てて再読込まで保存を封じる。

### 24-6. 受注入力画面の検索では売上化できない受注も表示する

`OrderQueryService.SearchAsync`は既定（`excludeUnavailableForSales = true`）で「全行が中止または
売上完了」の受注を検索結果から除外する（売上入力画面の受注No.検索用）。受注入力画面のSPACE検索
（`OrderEntryViewModel.OpenOrderSlipSearch`）も同じ`SlipSearchDialogViewModel`を共有するが、
**受注入力画面では売上完了・中止済みの受注も検索できる**（直接番号入力でも読込できる）。

`SlipSearchDialogViewModel.IncludeUnavailableOrders`（既定`false`）が
`OrderQueryService.SearchAsync`の`excludeUnavailableForSales`引数へ`!IncludeUnavailableOrders`として
渡される。`OrderEntryViewModel`の検索（`OpenOrderSlipSearch`）と過去伝票複写の検索のみ`true`を設定し、
`SalesEntryViewModel.OpenOrderSlipSearch`（受注からの売上確定用）は既定の`false`のまま
（売上化できない受注を候補に出さない）。

## 25. ジャーナル系の日付制限

### 25-1. 目的

請求集計（請求締め）された日を含め、集計前の日付の新規売上・入金は登録できない
（例: 9/30締めなら10/01以降のみ）。編集ロック（既存行の編集・訂正の禁止）ではこの新規登録を
防げないため、新規登録・日付変更の入口を本章で禁止する。判断理由は`docs/decisions.md`の「締め済み判定・日付制限」節。

### 25-2. 対象範囲

- **対象画面は売上入力・入金入力の2画面のみ。** 明細入金（都度得意先専用）・受注入力は対象外。
- **都度得意先（`tax_unit=3`／`4`）は制限しない。** `billings`を1件も持たないため、税単位で分岐せずとも
  自動的に無制限になる。
- **月次締め（`monthly_closings`）は本章の対象外。** 月次締めの日付検証は29章。

### 25-3. 判定ルール: `BillingClosedDateEvaluator`

`src/bmcs_app.Domain/Calculations/BillingClosedDateEvaluator.cs`（Domain純粋関数、
`SalesEditLockEvaluator`と同形）。

```
最小日付 = (対象得意先の確定済みbillingのうち最大のbilling_date) + 1日
確定済みbillingが無ければ制限なし（null）
```

`billing_status = Confirmed`のみを対象にする（`Released`＝締め解除済みは対象外。締め解除すれば
その期間に再度登録できる）。

DBアクセスは`src/bmcs_app.Application/Billing/BillingClosedDateService.cs`が担う。クエリは
`ReceiptEntryService.EvaluateEditLockAsync`が使うものと同一（対象得意先の確定済み`billings`のうち
最新の`billing_date`）だが、判定結果は共有せず別クラスにしている。

### 25-4. 強制ポイント

| 対象 | 検証する日付 |
|---|---|
| `SalesService.CreateAsync` | 新規登録の伝票日付 |
| `SalesService.UpdateAsync` | 訂正後の伝票日付（過去へ動かす経路も塞ぐ） |
| `ReceiptEntryService.SaveNewAsync` | 新規登録の入金日付 |
| `ReceiptEntryService.UpdateAsync` | 訂正後の入金日付 |

いずれも編集ロック判定（`lockResultBefore`／`lockResultAfter`）の直後で行い、
違反時は各サービスの例外型（`SalesOperationException`／`ReceiptEntryException`）を使う。
取消（`CancelSlipAsync`）は日付を変えないため対象外（編集ロックが担当）。

### 25-5. 画面側: `DisplayDateStart`は利便性のみ、最終的な検証はApplication層

`SalesEntryViewModel.MinimumSlipDate`／`ReceiptEntryViewModel.MinimumReceiptDate`を
`DatePicker.DisplayDateStart`にバインドし、カレンダーから締め済み日以前を選べなくする。
**画面側の制御は利便性のみであり、最終的な検証は25-4のApplication層が担う**（`BlackoutDates`は使わない）。

得意先確定時（`ApplyCustomerAsync`）に最小日付を取得し、現在の伝票日付がそれより前なら**自動で
最小日付へ補正し`StatusMessage`で通知する**。既存伝票の読込（訂正モード）
では最小日付は表示用に設定するのみで、読込んだ日付は書き換えない。保存時にも同じ最小日付との
比較を行い、二重防御とする。

---

## 26. 受注入力の過去伝票複写

売上入力画面の複写（8-3章）と同様の機能を受注入力画面にも持つ。`OrderEntryViewModel.CopyFromPastSlipCommand`は売上（`SalesEntryViewModel.CopyFromPastSlipCommand`）と同じ処理を持つ。

- ツールバーに「複写」ボタンを置く（`OrderEntryWindow.xaml`）→ 伝票検索モーダル（`Target=Order`）
  → `OrderQueryService.GetSlipAsync`で明細取得 → 新規登録として明細行へ展開。
- **複写するもの**: 得意先、明細行（商品・数量・単価・原価・税区分・行摘要）、伝票摘要、社内摘要。
- **複写しないもの**: 受注No.（新規採番）、受注日付（当日）、受注状態・引当数量・売上確定数量
  （すべて新規登録の初期値。`BuildEntity`が常にゼロ初期化するため複写ロジック側では何もしない）。
- 税率は複写後の受注日付（当日）で再解決する（単価は複写元の値を維持）。
- 受注には伝票区分（`SlipType`）の概念がないため、売上側複写にあるこの項目のコピーは対象外。
- 複写元の検索は`IncludeUnavailableOrders = true`とし、売上完了・中止済みの受注も選べる（24-6節）。
- コマンドに`CanExecute`ガードは付けない。売上側は`IsPreviewMode`（読取専用プレビュー）中の
  複写を禁止しているが、受注入力画面にはプレビューモードという概念自体が存在しないため、
  `NewCommand`等と同じ無条件コマンドとしている。訂正モード中に押すと`New()`により新規状態へ
  リセットされる（売上側で編集中に複写した場合と同じ挙動）。

---

## 27. 入金方法マスタ

入金方法（現金・振込・手形・相殺等）は`deposit_methods`マスタで管理する。利用者はコード修正・再ビルドなしに入金方法を追加・改称できる。判断理由は`docs/decisions.md`の「入金方法マスタ」節。振込手数料は入金方法「振込手数料」の行として登録する（`product-spec.md`共通業務ルール4）。

### 27-1. 項目と制約

- **付随項目の必須制約はマスタのフラグで表す（`requires_bank_account`／`requires_bill_due_date`）。**
  「振込＝口座必須・期日NULL／手形＝期日必須・口座NULL／それ以外＝両方NULL」という対応関係のうち、
  「口座と期日が同時に埋まらない」という単一テーブルで表現できる部分だけをCHECK制約
  （`CK_receipts_bank_account_bill_due_date_exclusive`）とし、「入金方法によってどちらが
  必須か」という他テーブル参照が要る部分はアプリ層（`ReceiptEntryService.ValidateLinesAsync`／
  `DetailReceiptEntryService.ValidateLineFieldsAsync`）のみで担保する。トリガーは作らない。
- **`detail_receipts`の手形除外**: `requires_bill_due_date=1`の入金方法を選択肢から除外するだけで足り、専用フラグは持たない（18章参照）。
- **列名は`deposit_method_code`（varchar(10)、FK）。** FK列の命名規約（`bank_account_code`等と同じ
  `<マスタ名>_code`）に揃える。
- **入金方法名のスナップショットは持たない。** `CustomerLedgerEntry.DepositMethodName`は
  `CustomerLedgerQueryService`が都度`deposit_methods`（`IsDeleted`で絞らない。過去の入金が
  無効化済みの入金方法を参照していても名称解決できるようにするため）を読み、
  `CustomerLedgerBuilder`がコード→名称の辞書で解決する。

### 27-2. 画面

- 入金方法マスタ画面は`BankAccount`マスタ一式と同じパターン（コード直接入力＋
  Space検索モーダル＋Enter読込）。メニュー: 「マスタ管理」配下の`MNU_DEPOSIT_METHOD`。
- 入金入力画面・明細入金画面のComboBoxはマスタ全件をロードする（`BankAccounts`
  と同じ`ObservableCollection`供給パターン）。行ViewModelは`SelectedValue`ではなく
  `SelectedItem`でマスタ行のエンティティ自体を保持し、`RequiresBankAccount`／`RequiresBillDueDate`
  を直接読んで付随欄の表示制御を行う。

---

## 28. 請求集約の設計

### 28-1. 背景・スコープ

各地に支店を持つ会社で、各支店の売上を本社に一括請求したいという業務要件（本支店間以外の取引先でも同じ運用を採る可能性あり）。得意先マスタの `billing_customer_code`（請求得意先コード）が得意先コードと一致すれば単独で請求し、異なればその得意先の売上は指し先の得意先の請求書にまとめて計上する。

用語は**「請求集約先」（他の得意先の分もまとめて請求される得意先）／「請求集約元」（請求が他の得意先に集約される得意先）**とし、「親得意先」「子得意先」は使わない。`sub_customer_id`（学校のクラス・先生等の宛名を都度書き換える仕組み。子得意先マスタは作らない）とは別概念である（`docs/database-schema.md` 1章・`docs/product-spec.md` 共通業務ルール3参照）。判断理由は`docs/decisions.md`の「マスタ・宛名・請求集約」「締め得意先の請求集約に関わる消込・元帳」節。

機能全体はDB・得意先マスタ・請求締め・締め解除・消込・入金入力・得意先元帳・請求書帳票の8領域にまたがる。

### 28-2. 確定した業務ルール

| # | 決定 |
|---|---|
| 1 | 対象は締め得意先のみ（`tax_unit`=1 請求単位／2 伝票単位）。都度得意先（`tax_unit`=3／4）は請求集約元になれない |
| 2 | 請求集約先と請求集約元は `closing_day`・`tax_unit`・`rounding_type`がすべて一致していなければならない |
| 3 | 請求データ（`billings`）は請求集約先にだけ作る。請求集約元の売上は請求集約先の`billing`に取り込み、`sales.billing_number`に請求集約先の請求番号を書く。請求集約元には`billings`を一切作らない |
| 4 | 入金は請求集約先にだけ入る。入金入力画面で請求集約元を指定したら業務例外で拒否する |
| 5 | 売掛残高の管理は請求集約先に集約する（請求集約元では残高を管理しない） |
| 6 | 得意先元帳: 請求集約先は配下の請求集約元の売上も含めて表示する（残高を正しくするため必須）。請求集約元は取引履歴（売上）のみを表示し、残高・繰越は表示せず「請求・残高は請求集約先◯◯に集約」と案内する |
| 7 | 請求得意先コードは、確定済み`billings`に取り込まれた売上が1件でもある得意先は変更不可。それ以外は変更できる（`closing_day`/`tax_unit`/`rounding_type`と異なり、新規登録時限定ではない） |
| 8 | 請求集約元の請求集約元は不可（階層は2段まで） |
| 9 | 月次締めは請求集約元ごとに個別集計する（`docs/database-schema.md` 2.16節、29章） |

DB制約の具体的な実現方式（計算列を使った複合自己参照FK）は `docs/database-schema.md` 1-1節・2.1節を参照。

### 28-3. 8領域への影響方針（一覧）

スコープキーを「得意先」から「請求集約グループ」（請求集約先＋全請求集約元）に広げる。請求・入金・消込・残高に関わる処理だけがグループ単位になり、**売上・受注・納品書・商品単価履歴など伝票そのものを扱う処理は`customer_code`単位のまま変えない**。

| 領域 | 方針 |
|---|---|
| DB | `customers.billing_customer_code` ＋ 計算列2本 ＋ 複合自己参照FK ＋ CHECK制約で「集約先の存在」「孫の禁止」「締日/税区分/端数区分の一致」「都度得意先は集約元不可」をすべてDB側で強制 |
| 得意先マスタ | 請求得意先コード欄、リンク検証、業務ルール7の変更可否判定、集約元を持つ得意先の無効化禁止 |
| 日付制限 | `BillingClosedDateService`は請求集約先を解決してから`billings`を引く |
| 消込 | `SettlementService.RecalculateForBillingGroupAsync`の対象クエリ（`sales`/`receipts`/`receipt_allocations`）をグループの得意先コード集合に広げる。配分ロジック自体（`billing_number`でのグルーピング）はグループ専用の処理を持たず、請求集約元の売上を合算する |
| 入金入力 | `ReceiptEntryService.GetClosingCustomerAsync`で請求集約元を業務例外で拒否 |
| 請求締め | `BillingClosingService`の締め対象ループを請求集約先のみに絞り、売上・入金の抽出をグループ集合に広げる |
| 締め解除 | `BillingReleaseService`は請求集約に固有の処理を持たない。再計算は消込のグループスコープで行われる（28-7節） |
| 得意先元帳 | `CustomerLedgerBuilder`に「取引履歴のみ」モードを持つ。請求集約先では未締め区間の仮計算税もグループ売上＋請求集約先の端数区分で計算し、締め処理の結果と一致し続けるようにする |
| 請求書帳票 | `InvoiceDocumentBuilder`で明細を「見出し行・明細行・小計行」に平坦化。集約していない請求書は見出し行・小計行を出さず明細のみ（`docs/report-spec.md` 2-2-1節） |

**請求集約に固有の処理を持たない（`customer_code`単位のまま、または請求集約と無関係）もの**:
- `SalesEditLockEvaluator`: 売上行自身の`billing_number`を見るため、請求集約元の売上もロックされる
- `DeliveryNoteService`（納品書）: 実際に納品した請求集約元宛に出す
- 受注（`OrderService`等）: `billings`・`receipts`と無関係
- 明細請求書（`tax_unit`=3専用）・明細入金（`tax_unit`=3／4専用）: 都度得意先は請求集約元になれない
- 商品単価履歴（`ProductHistoryQueryService`）: 請求集約元ごとの購買実績を見る
- 月次締め: 28-2節#9のとおり請求集約元ごとに個別集計する

### 28-4. 既知の制約（`receipts`）

`CustomerService.HasBillingChangeLockAsync`は請求済み売上・確定済み`billings`・有効な請求集約元の3点しか見ず、`receipts`の有無を見ない。そのため過去に単独で入金（前受金・締め解除後の入金残）を受けた得意先を後から請求集約元へ変更できる。この入金は、消込（`SettlementService`）・請求締め（`BillingClosingService`）・得意先元帳（`CustomerLedgerQueryService`）がいずれもグループ全体の`receipts`を対象にすることで、請求額・消込・残高から漏れない（28-6・28-7・28-9節）。

### 28-5. DB・得意先マスタ

DBスキーマ・エンティティ・EF構成の詳細は `docs/database-schema.md` 1-1節・2.1節を参照。

**得意先マスタ画面**: 請求得意先コード欄は既存のコード欄と同じ入力作法（`Space`で検索モーダル、`Return`でコード照会）。入力可否は`closing_day`等（新規登録時のみ）と異なり、業務ルール7に基づき「新規登録時は常に入力可・更新時は`CustomerService`の判定結果に従う」という二段構えで制御する。締めたことのない得意先を請求集約元に変更するときは、画面側で変更前に確認ダイアログを出す（未請求売上がすべて次回の請求集約先の請求に合算される）。

**バリデーション（`BillingAggregationValidator`、Domain純粋関数）**: 得意先2件と真偽値から拒否理由を返す。`SalesEditLockEvaluator`と同じ形。検証項目は28-2節#1・2・8（締め得意先限定・3項目一致・孫の禁止）。DB制約と二重に持つ。

### 28-6. 日付制限・消込のグループスコープ拡張

**消込（`SettlementService`）**: 対象クエリを請求集約グループへ広げている（`RecalculateForBillingGroupAsync`）。グループ解決は`RecalculateClosingAsync`内（`TaxUnit`分岐より後）で`customers.Where(c => c.BillingCustomerCode == customer.BillingCustomerCode)`の1クエリで行い、都度得意先（CHECK制約により常に単独グループ）はこのクエリ自体を通らない。`sales`/`receipts`/`receipt_allocations`の3クエリは、グループが1件（単独得意先）なら等値比較、2件以上なら`Contains`に分岐する。配分本体（`billing_number`でのグルーピング、`SettlementAllocator.Allocate`）はグループ専用の処理を持たない。

**日付制限（`BillingClosedDateService`）**: `GetLatestConfirmedBillingDateAsync`は`billings`を引く前に対象得意先の`BillingCustomerCode`（請求集約先）を解決する。`ReceiptEntryService.EvaluateEditLockAsync`も、コンストラクタ注入済みの`billingClosedDateService`を呼ぶ（同一クエリを手書きで重複させない）。

**入金入力（`ReceiptEntryService`／`ReceiptEntryViewModel`）**: 業務ルール4（入金は請求集約先にだけ入る）を`GetClosingCustomerAsync`（Application）と`ApplyCustomerAsync`（Presentation）の両方に実装している（都度得意先拒否と同じ「ViewModelの事前チェック＋サービスのthrow」の二重化）。

### 28-7. 請求締め・締め解除のグループスコープ拡張

**請求締め（`BillingClosingService`）**: `BuildCandidatesAsync`の`customers`クエリは`c.BillingCustomerCode == c.CustomerCode`で絞り、請求集約先（または単独得意先）だけを締め対象の候補にする。`BuildCandidateAsync`では、対象が請求集約先であることが確定した時点で`SettlementService`と同じパターンでグループの得意先コード集合を解決し、`salesQuery`と`receiptQuery`の両方をそのグループへ広げる（単独得意先なら等値比較、2件以上なら`Contains`に分岐。`receiptQuery`を広げる理由は28-4節）。`latestConfirmed`／`previousBalance`（`billings`照会）は対象得意先自身のコードで引く。`CalculateTaxSummary`（`ConsumptionTaxCalculator`呼び出し）はグループ専用の処理を持たない（伝票番号が全社一意で1伝票=1得意先のため）。

**締め解除（`BillingReleaseService`）は請求集約に固有の処理を持たない**。対象抽出は`billing_date`のみで絞るため、上記により自動的に請求集約先のみが対象になる。売上の紐付け解除クエリは`billing_number`の所属だけで判定し`customer_code`で絞らないため、請求集約元の売上行も未請求へ戻る。消込再計算は`SettlementService.RecalculateForBillingGroupAsync`を対象`billing`のCustomerCode（＝請求集約先）ごとに呼ぶだけで、グループ解決がそのまま請求集約元の消込キャッシュも巻き戻す。

### 28-8. 請求書帳票の請求集約元ごとの内訳表示

請求集約時の明細表示（見出し行・明細行・小計行、ヘッダーの「請求集約元: N社」、改ページ時の見出し行孤立防止）の仕様と実装は`docs/report-spec.md` 2-2-1節を参照。

### 28-9. 得意先元帳のグループスコープ拡張・取引履歴のみモード

**Domain（`CustomerLedgerBuilder`）**: `Build`の先頭で`!input.Customer.IsBillingRoot`（請求集約元）なら`BuildTransactionHistoryOnly`へ分岐する。既存の`AddSalesEntries`のみを呼び、消費税行・入金行・前月繰越行・残高累積を一切行わず、`SalesTotal`のみ実値で他（`OpeningBalance`／`TaxTotal`／`ReceiptTotal`／`ClosingBalance`）を0にした`CustomerLedgerResult`（`IsTransactionHistoryOnly = true`）を返す。**請求集約先のビルダー側の計算ロジックは単独得意先と共通で、グループ専用の分岐を持たない**。このクラスは`Customer.CustomerCode`をどこでも参照せず`TaxUnit`／`RoundingType`しか見ないため、呼び出し元（`CustomerLedgerQueryService`）がグループ全体（自身＋全請求集約元）の`Sales`／`Receipts`を渡すだけで、`ProvisionalTaxAsOf`が28-3節の要件（グループ売上＋請求集約先の端数区分で仮計算し締め処理の結果と一致し続ける）を満たす。請求書帳票（28-8）とは異なり`SortKey`へ得意先コードは加えない。

`CustomerLedgerEntry`は`CustomerCode`／`CustomerName`（売上・入金行のスナップショット列から設定）を持ち、グループ内のどの得意先の伝票かを行単位で識別できる。`CustomerLedgerResult.IsBalanced`は`IsTransactionHistoryOnly`のとき常にtrueへ短絡する（取引履歴のみモードは検算式の対象外）。

**Application（`CustomerLedgerQueryService`）**: `customer.IsBillingRoot`かつ締め得意先（都度得意先は請求集約に一切参加できないためグループ解決自体を省略。`SettlementService`が都度得意先を`RecalculateDetailAsync`へ分岐して同クエリを避けるのと同じ理由）のとき、`Sales`と`Receipts`の両方をグループへ広げる。グループ解決・`Contains`/等値比較の分岐は`SettlementService.RecalculateClosingAsync`・`BillingClosingService`と同じイディオム。

**`Receipts`もグループ展開する**（28-4節の単独時代の入金を、請求集約先の元帳に計上するため）。

`Billings`の照会は対象得意先自身のコードのままとする。根拠は`HasBillingChangeLockAsync`が請求集約元自身のコードに確定済み`billings`が存在する状態を防いでいること（請求済み売上があればリンク自体が拒否され、単独得意先は常に請求集約先なので確定済み`billings`があればリンクが拒否される）。

`GetBalanceAsOfAsync`は請求集約元に対して`null`を返す（`result.IsTransactionHistoryOnly`を見て判定。戻り値は`decimal?`で、唯一の呼び出し元`CustomerLedgerViewModel`が`?? 0m`で受けている）。

**Presentation（元帳画面）**: `CustomerLedgerViewModel`は`IsTransactionHistoryOnly`・その反転の`IsBalanceVisible`・案内文`AggregationNotice`を持つ。請求集約元では`GetBalanceAsOfAsync`の呼び出しをスキップし、「「{得意先名}」は請求集約元です。請求・消費税・残高は請求集約先「{コード}」に集約されています。この画面には売上（税抜）のみを表示します。」を表示する（入金入力画面の既存の拒否メッセージと同じくコードのみを出す作法に合わせる）。`CustomerLedgerLineViewModel`は`CustomerLabel`（得意先欄）・`BalanceDisplay`（取引履歴のみモードでは`null`を返し残高欄を空欄にする。`Entry.Balance`が非nullableのため専用コンバーターを作らない既存慣行に従いViewModel側でnullableにしている）を持つ。XAMLは「得意先」列を常時表示し、残高列のバインドは`BalanceDisplay`、現在残高・前月繰越・消費税計・入金額計・残高の各表示は`IsBalanceVisible`でまとめて非表示にする。

## 29. 月次締め処理

### 29-1. 月次締め処理（集計・確定）

全得意先の暦月末売掛残高を`monthly_closings`に確定保存する画面・処理。判断理由は`docs/decisions.md`の「締め・請求・月次」「締め済み判定・日付制限」「締め解除・月次締め解除」節。画面の骨組みは請求締め処理（9章）と同じ。違いは次の2点。

- 締め日のコンボボックスは持たない（全得意先が対象）。
- 請求日の代わりに「集計年月」（暦月）を選ぶ。メイン画面は年を4桁で入力し（初期値は今年）、その年に月次締め済みの年月をコンボボックスから選ぶ（初期値は今月に一番近い月。`MonthlyClosingQueryService.GetClosedMonthsAsync`）。締め確定ボタンは右上にあり、月次締め確定ダイアログで締める年月を、メイン画面と同じく年（4桁入力）と月（1〜12のコンボボックス）で指定して実行する（既定値は前月。当月より後の年月は締められない）。年月は日付ではないため、「日付欄はDatePickerに統一」の対象外。確定中はダイアログに進捗バー（処理済み得意先数／対象得意先数）を表示し、キャンセル（Esc含む）を無効にする。

一覧は選んだ年月の確定済み`monthly_closings`（解除済みを除く）。年月を変えると自動で再取得する。締め確定（F10）は実行前に確認ダイアログを挟む。

売掛金残高一覧表の印刷ボタン（F11）を合計行の右に置く。請求締め処理と違って行選択は無く、選んだ年月の一覧を全件印刷する（一覧が0件のときは無効）。レイアウトは`report-spec.md` 2-4。

#### 金額の決め方

計算は`MonthlyClosingCalculator`（Domain純粋関数）、入力は元帳（`CustomerLedgerQueryService.GetInputAsync`）と共通。

| 項目 | 値 |
|---|---|
| 当月残高 | 元帳の月末残高（`CustomerLedgerResult.ClosingBalance`）そのまま（集計値は元帳の残高と一致する） |
| 前月残高 | 前月の確定行の当月残高。確定行が無ければ元帳の月初残高 |
| 売上額・入金額 | 元帳の`SalesTotal`・`ReceiptTotal` |
| 消費税額 | `当月残高 − 前月残高 − 売上額 + 入金額`で逆算する |

`tax_unit=1`（請求単位）では、前月に仮計算した税が請求締め後に確定値へ置き換わり、前月行の当月残高と「元帳を今計算し直した月初残高」が食い違うことがある（`database-schema.md` 2.16節の「確定した行の税額は都度再計算しても異なる値になり得る」）。「前月残高＝前月行の当月残高」の連続性を優先し、そのずれを消費税額で吸収する。確定した時点では元帳の月末残高と完全に一致する。

- **請求集約先**: 元帳の値（グループ合算）をそのまま入れる。
- **請求集約元**: 自社の売上額と税率別の対価額だけを入れ、前月残高・入金額・消費税額・当月残高・税率別の税額は0にする。この行は残高の計算式が成り立たず、行を合計すると売上が請求集約先の行と二重に数えられる。集計に使うときは請求集約元の行を除くこと。
- **`tax_unit=3`（内税・都度得意先）**: 売上額は税抜額（`Amount − TaxAmount`）、消費税額は内税額の合計。売上＋消費税が税込額になる。
- **`tax_unit=4`（伝票単位（都度））**: `tax_unit=2`と同じ（売上額は税抜額、消費税額は`slip_tax_amount`の伝票ごとの合計）。
- **税率別内訳5列**: 対価額は当月売上を税種別区分ごとに合計する。税額は`tax_unit=2`・`4`が当月の伝票を伝票ごとに再計算した合計（保存済みの`slip_tax_amount`と一致しなければ`MonthlyClosingException`）、`tax_unit=1`が「当月の請求日を持つ確定済み請求の税額＋仮計算税の当月増分」。上記の逆算で吸収したずれは内訳に配分しないため、**内訳の税額合計が消費税額と一致しないことがある**。

#### 対象外・スキップ・上書き

- 「前月残高・売上・入金・当月残高がすべて0」の得意先は締めない。
- 当月が確定済み、より後の年月が確定済み、前月が解除済み、のいずれかの得意先は飛ばす（理由を画面に表示）。
- 当月の行が解除済みの場合、主キー（`closing_date`, `customer_code`）が同じため新しい行を作れない。既存行を今回の集計値で上書きして確定に戻し、解除日時・解除者をクリアする（ログに件数を残す）。

#### 実装

- Domain: `MonthlyClosingCalculator`。`CustomerLedgerBuilder`の`ProvisionalTaxBucketsAsOf`は税率別の仮計算税を返し、`ProvisionalTaxAsOf`はその合計を返す。
- Application（`Closing/`）: `MonthlyClosingService.ConfirmAsync(year, month)`、`MonthlyClosingQueryService.GetByMonthAsync`。`CustomerLedgerQueryService.GetInputAsync`は`GetAsync`から切り出して公開している。`ConfirmAsync`は独自にトランザクションを開き、追跡中の`MonthlyClosing`を最初と最後に破棄する（画面のスコープは複数回の確定をまたぐため、古い状態値を持ち越さない）。
- 売掛金残高一覧表: `MonthlyClosingQueryService.GetReceivablesBalanceReportAsync`（請求集約元の判定を含む）、`ReceivablesBalanceDocumentBuilder`（`Reports/`）、`ReportKind.ReceivablesBalance`。
- Presentation: `MonthlyClosingWindow`／`MonthlyClosingViewModel`。メニュー: `MNU_MONTHLY_CLOSE`（`monthly_closing`。分類「月次」〔`MNU_MONTHLY`〕、権限レベル1）。

### 29-2. 確定後のロック

`monthly_closings`に確定行があると、既存行の編集ロック（`SalesEditLockService`・`ReceiptEntryService.EvaluateEditLockAsync`・`DetailReceiptEntryService.EvaluateEditLockAsync`）が効く。これに加えて次の2点でロックを補う。

**判定ルール（`MonthlyClosedService.IsClosedAsync`に集約）**: 得意先Cの日付Dは、`monthly_closings`に「`closing_date`＝Dの月末日、`closing_status`＝確定、`customer_code`がCまたはCの請求集約先（`customers.billing_customer_code`）」の行があれば月次締め済み。解除済みは含めない。3か所の編集ロックの月次判定はこのクラスを使う。

1. **新規登録・日付変更の禁止（保存時にApplication層で検証）**
   - 対象: `SalesService.CreateAsync`（`SalesOperationException`）、`ReceiptEntryService.SaveNewAsync`（`ReceiptEntryException`）、`DetailReceiptEntryService.SaveNewAsync`（`DetailReceiptEntryException`）。25章の請求締めの日付検証の隣で`MonthlyClosedService.CheckEntryAsync`を呼ぶ。
   - 訂正による日付変更は、訂正後の状態で編集ロックを再評価する処理（`SalesService.UpdateAsync`・`ReceiptEntryService.UpdateAsync`・`DetailReceiptEntryService.UpdateAsync`）が同じ判定を使うので、追加の検証は不要。
   - 画面側の`DisplayDateStart`による制限は付けない。締め済みの月を選んで保存するとエラーメッセージで知らせる。
2. **請求集約先の行でもロックする**: 請求集約先の月次行はグループ全体（請求集約元の売上・入金）を含むため、請求集約元に自分の月次行が無くても、請求集約先が確定済みなら請求集約元の売上・入金も登録・訂正・取消できない。判定対象は`database-schema.md` 2.16節の「`customer_code`＋年月」に「請求集約先の行」を足したもの。

### 29-3. 月次締め解除

指定した年月の確定済み`monthly_closings`を全得意先まとめて解除済にする画面・処理。月次締め処理（29-1）とは別ウィンドウ。構成は締め解除処理（請求。10章）と同じ。

- **権限はメニュー単位の判定のみ。** 「月次締め解除処理」（`MNU_MONTHLY_RELEASE`、`monthly_release`）は権限レベル9（管理者）で登録している。一般社員（レベル1）にはメニューが表示されず画面を開けない。画面内・サービス内には権限判定を持たない（請求の締め解除処理と同じ方式）。
- **入力は集計年月のみ（年を4桁入力→その年に月次締め済みの年月をコンボボックスで選択）。** 画面表示時・年月変更時に自動で対象一覧（確定済みの行）を取得し、解除実行（F8）のみ明示操作にする。実行前に確認ダイアログを挟む。
- **All-or-nothing。** 対象のうち1件でも解除できないものがあれば、何も更新せず全体を中止する。一覧の備考欄に理由を出し、1件でもあれば解除実行を無効にする。
- **解除できない条件**: その得意先に、より後の年月の確定済み行がある。解除すると、後の月の前月残高（前月確定行の当月残高。29-1）とのつながりが切れるため。新しい月から順に解除する運用になる（請求の「締め順序の逆転」と同型）。
- **非破壊。** `closing_status`を解除済にし、`released_at`／`released_by`・`updated_by`／`updated_at`を設定する。物理削除しない。他のテーブルは更新しない。編集ロックは導出方式なので、解除すると29-2の判定から外れ、その月の伝票を再び登録・訂正・取消できる。
- **再確定**は月次締め処理（29-1）が解除済みの行を上書きして確定に戻す（この画面に再確定の機能は置かない）。

実装: `MonthlyClosingReleaseService`（`PreviewAsync`／`ReleaseAsync`。`MonthlyClosingException`を再利用）、`MonthlyClosingReleaseWindow`／`MonthlyClosingReleaseViewModel`。権限レベルによるメニューの出し分けは`MenuTreeBuilderTests`で担保している。

### 補足

- 得意先1件だけを解除する機能は持たない（年月単位の一括のみ）。必要になった場合は別途設計する。
- 都度得意先（明細入金・売上）も月次締めの対象なので、判定は税単位で分岐しない。
- 受注入力は月次締めの対象外（受注は請求・消込・残高の対象外）。

---

## 30. コピー機売上CSV取込

### 30-1. スコープ

コピー機の売上データCSV（1行＝1台分の請求。基本料等の加算行が同一機番の別行で出ることがある）を取り込み、同一機番・同一締日の行を合算して1機番・1締日につき売上1伝票（明細1行）を作成する。取込後に納品書を印字できる。受注は介さない。CSVの定義とサンプルはメーカー出力そのままで、列は**列名（ヘッダー）で引く**。取込に使う列は次の7つのみ（ユーザ請求CVは3列）。判断理由は`docs/decisions.md`の「マスタ・宛名・請求集約」節（コピー機売上CSV取込）。

| CSV列 | 用途 |
|---|---|
| 機番 | コピー機マスタで得意先を特定する。売上の社内摘要 |
| 機種名（漢字） | 売上の社外摘要 |
| ユーザ請求CV（モノ／フル／フルＰ） | 売上の社外摘要 |
| ユーザー請求金額（機器合計）-税別 | 売上の単価 |
| 締日（yyyyMMdd） | 売上の伝票日付 |

### 30-2. 業務ルール

- **同一機番・同一締日は合算して1伝票**（明細1行）。数量は1固定、単価は「ユーザー請求金額（機器合計）-税別」（合算時は合計）、金額＝単価。納品書は1機番1枚。
- **合算ルール**: 同一機番・同一締日の成功行を1件にまとめる。金額（税別）は合計、機種名・社外摘要・社内摘要・行番号は最初の行のもの（機種名が異なっても最初の行を採用しエラーにしない）。出力順は最初の出現順。行エラーの行は合算に含めずエラーのまま表示する。プレビューには合算した行数を表示する。
- **得意先**: 機番→`copier_machines`→得意先コード。得意先名・税区分・端数区分は得意先マスタから取る。機番がマスタに無い行は取込不可（エラー）。
- **社外摘要**（`slip_remarks`、200字）: `{機種名} モノ{CV} フル{CV} フルP{CV}`（CV＝ユーザ請求CVの3列。空欄は0）。上限超過はエラー。**社内摘要**（`internal_remarks`）: `機番`。
- **伝票日付**: CSVの「締日」。請求締め済み・月次締め済みの期間に当たる行は取込不可（`SalesService.CreateAsync` の検証。画面でも事前に判定して表示する）。
- **商品**: 売上明細は商品コード必須のため、取込専用の汎用商品1件（コード `COPYCHG`・名称「コピー機利用料」・税種別区分「通常税率」・課税・単位なし。登録手順は `docs/operations.md` 7章）を商品マスタに登録しておく運用とする（コードは定数。無い・無効なら画面を開いた時点でエラー表示し取込不可）。仕入先と原価は、他の入力画面と同じく商品の主仕入先とその原価（なければ標準原価）を転記する（`ProductSupplierCostService.ResolveDefaultAsync`、`SalesSlipTypeRules.NormalizeCostPrice`）。COPYCHG に主仕入先を設定しなければ、仕入先なし・標準原価（通常は0）になる。機種ごとの税種別・商品の使い分けはしない。
- **税区分**: 外税の得意先（請求単位・伝票単位・伝票単位（都度））は、単価をCSVの税別金額（合算後）そのままにする。内税明細単位の得意先は単価が税込のため、税別金額に（1＋伝票日付時点の税率）を掛け、得意先の端数区分で1回だけ丸めて単価にする。税額は `SalesService.CreateAsync` の `SalesTaxAmountAssigner` が確定するので取込側は計算しない。金額は `ConsumptionTaxCalculator.CalculateLineAmount`。
- **0円・負数**: 税別金額が0以下の行は取込対象外（警告表示。返品・値引は扱わない）。
- **二重取込防止**: 同一機番・同一締日は1回のみ（`copier_import_histories`、2.6-2節）。取込済みの行はプレビューで「取込済」と表示し取込対象から外す。
- **担当者**: 取込操作者の社員コード（`ICurrentEmployeeContext`）を伝票担当者に設定する。

### 30-3. 画面と操作

メニュー: 「受注・売上」配下の「コピー機売上CSV取込」（`MNU_COPIER_IMPORT`、`copier_csv_import`、権限1）。

1. 「ファイル選択」（`OpenFileDialog`）でCSVを選ぶ。Shift-JISで読む（`CodePagesEncodingProvider` を起動時に登録）。ヘッダー必須の列名が欠けていればエラー。
2. 読込結果をプレビューのDataGridに表示する（行番号・機番・得意先コード/名・締日・機種名・金額・合算行数・状態）。状態は「取込可」「取込済」「エラー（理由）」「対象外（0円）」（色分け）。取込可の行のみ取込対象。ファイル全体のエラー・パーサーの行エラーも同じ一覧に理由つきで表示し、件数サマリ（取込可の件数・合計金額、取込済・エラー・対象外の件数）を出す。画面表示時に汎用商品を確認し、無い・無効なら警告を表示して「取込実行」を無効にする。
3. 「取込実行」で取込可の行（合算後の1機番・1締日）を1件ずつ作成する。**1件＝1トランザクション（`CreateAsync` の単位）で全件のAll-or-nothingにはしない。** 行ごとに成功（伝票番号）・失敗（理由）を結果欄へ表示し、失敗行があっても他の行は登録済みになる（再取込時は取込済みとして除外される）。実行前に確認ダイアログを出し、実行中は再実行できない。
4. 完了後「納品書を印字しますか？」を確認し、Yesなら取込で作成した伝票をプレビューなしで連続印刷する（`DeliveryNoteService.GetAsync`→`DeliveryNoteDocumentBuilder`→`ReportPrintService.Print`→成功時 `MarkIssuedAsync`）。印字は失敗した伝票を除き、作成した全伝票が対象。プリンタは納品書のプリンタ設定に従い（未設定・送信失敗時は `ReportPrintService.Print` が印刷ダイアログを出す）、1枚失敗しても続行して最後に成功・失敗件数を表示する。

### 30-4. コピー機マスタ画面

メニュー: 「マスタ管理」配下の「コピー機マスタ」（`MNU_COPIER_MACHINE`、`copier_machine_master`、権限1）。他のマスタと同じ「コード（機番）直接入力＋Enter読込、得意先コード欄でSpace検索、無効化（論理削除）」。得意先は無効でないものに限る。得意先が無効化されたとき紐づく機番が残っていてもよい（取込時に得意先の有効性を検証してエラー行にする）。

### 30-5. 実装構成

- Domain: `Import/CopierCsvParser`（純粋関数。デコード済み全文→ヘッダーの列名辞書、金額・日付の解析、摘要の組み立て。必須列欠落はファイル全体のエラー、それ以外は行単位のエラー〔機番空・金額/締日不正・列数不足・摘要200字超過〕。空行は無視、各値はTrim。成功行は（機番・締日）で合算し、合算行数を `MergedLineCount` に持つ）。Application: `Sales/CopierCsvFileReader`（Shift-JIS読込）。
- Application: `CopierMachineService`（CRUD）、`CopierSalesImportService`（`PreviewAsync(rows)`＝機番解決・検証・取込済判定、`ImportAsync(previewRows)`＝1行ずつ `SalesService.CreateAsync` と履歴INSERT。履歴INSERTは `SalesService.CreateAsync` の `beforeSave` コールバックで売上と同一のSaveChanges・トランザクションに載せ、二重取込を防ぐ。汎用商品の有無は `CheckProductAsync` で画面開始時に確認できる。履歴の主キー違反は「取込済」の失敗行として扱う）。
- Presentation: `CopierMachineMasterWindow/ViewModel`、`CopierSalesImportWindow/ViewModel`。取込画面は他画面と同じくウィンドウ単位のDIスコープ（`WindowService.Show`）で動く。`ImportAsync` が失敗行のあとに `ChangeTracker.Clear()` するため、DbContext を他画面と共有してはならない。
- DB: `copier_machines`・`copier_import_histories`（`docs/database-schema.md` 2.6-2節）。
- テスト: Domain単体（パーサー）、Application結合（外側トランザクション＋Rollback方式。機番解決・税額・摘要・二重取込拒否・締め済み拒否）。

## 31. クエリ実行

システム管理配下の「クエリ実行」（`screen_key=query_runner`、権限9）。マスタ出力など、定型SQLの結果を表示・CSV保存する汎用画面。任意のSQLを実行できるため管理者専用とする。

- クエリは端末ローカルの `bmcs_queries.xml`（実行ファイルと同じフォルダ。無ければサンプル入りで自動作成）に書く。形式: `<Query id><Name/><SQL/><Param id><Name/><Value/></Param></Query>`。
- SQL中の `#param{id}` は条件値の文字列置換（文字列は値に引用符を含める）。実行に成功すると条件値をファイルへ書き戻し、次回の初期値にする。
- 接続先はアプリと同じDB。結果は件数制限なしでグリッド表示し、CSVはShift-JIS・ヘッダー付き。
- 「クエリファイル編集」でメモ帳を開き、閉じると再読み込みする。
- 実装: `QueryRunnerService`、`QueryRunnerViewModel`、`QueryRunnerWindow`。

## 32. 得意先／商品／単価・掛率マスタ

得意先と商品の組み合わせに、単価（`customer_product_prices`、`docs/database-schema.md` 2.6-3節）と定価掛率（`customer_product_rates`、2.6-4節）を設定するマスタ。受注入力・売上入力で商品を選んだときの単価の初期値は、単価 → 定価×掛率 → 商品マスタの順に採用する（検索順・換算・端数は2.2節・4章「単価の初期値転記」）。

### 32-1. 画面

メインメニュー「マスタ管理」配下の「得意先／商品／単価・掛率マスタ」（`screen_key=customer_product_price_master`、権限1）。1つの画面で単価と掛率を同じ一覧に入力する。

- **得意先**: 得意先元帳と同じく、コード欄に直接入力して Enter、または Space（横の「...」ボタンでも可）で得意先検索モーダルから選ぶ。確定すると、その得意先について**有効な商品の全件**を一覧に並べる。得意先名を横に表示する。見つからない・無効なコードは、一覧を変えずにメッセージを表示する。コード欄の入力途中の文字列は登録の対象にならず、登録は一覧に読み込み済みの得意先に対して行う。
- **商品の絞り込み**: 商品コードまたは商品名の部分一致（大文字小文字を区別しない）。絞り込みは表示だけで、絞り込みで隠れた行の入力内容も残る。
- **一覧**（スプレッドシート状。入力できるのは単価・掛率だけ）: 商品コード／商品名／単価／税区分／定価（税抜）／掛率（%）。
  - **単価**: 0 以上、`decimal(15,4)` の範囲内。登録値は換算せずそのまま伝票へ転記される。
  - **税区分**: 単価の入力基準。得意先の税区分が内税明細単位なら「税込」、請求単位・伝票単位・伝票単位（都度）なら「税抜」（全行が同じ値）。
  - **定価（税抜）**: 商品マスタの値の参照表示。**定価が0の商品は、掛率を登録しても単価は0になる**（商品マスタ単価へは落とさないため）ことを、この列で確認できる。
  - **掛率（%）**: 0〜100 の整数。
- **登録**: 「登録」ボタンで、変更した行だけをまとめて保存する（全件成功か全件失敗）。成功したら「登録しました」を表示し、画面を起動直後の状態（得意先なし・一覧空）に戻す。単価・掛率が数値・整数でない、または範囲外の場合は、商品コードを示して警告し、入力内容を残したまま保存しない。
- **空欄で登録＝無効化**: 登録済みの単価（掛率）を空欄にして登録すると、その行を無効化する。0 は有効な値として登録される。
- **未登録の変更の確認**: 登録していない変更があるまま、得意先を選び直そうとしたとき、または画面を閉じようとしたときは、確認のメッセージを出し、「いいえ」なら操作を中止して入力を残す。

### 32-2. 無効化と再登録

無効化は論理削除（`is_deleted`）。**無効化済みの組み合わせに値を入力して登録すると、同じ行が有効に戻り、値は新しい値になる**（既存の値は引き継がない）。無効化済みの行の値は一覧に出ない（空欄）。

### 32-3. 実装

- `CustomerProductPriceService`（Application/Master）:
  - `GetSettingsAsync`: 有効な商品の全件に、得意先の単価・掛率と RowVersion を付けて返す。無効化済みの行は値を null（空欄）、RowVersion は持たせる。
  - `SaveSettingsAsync`: 単価の変更と掛率の変更のリストを1回の `SaveChanges` で保存する。値が null なら無効化、値があれば追加・更新・復活。得意先・商品の存在と有効性、単価・掛率の範囲を検証する。
  - RowVersion の競合は `CustomerProductPriceConcurrencyException`、業務ルール違反は `CustomerProductPriceValidationException`。読込時の RowVersion と現在の行が違えば（読込後に他のユーザーが新規登録した場合を含む）競合として全件拒否する。
- `CustomerProductPriceMasterViewModel`／`CustomerProductSettingRow`／`CustomerProductPriceMasterWindow`（`Views/Master`）。一覧の行は単価・掛率を文字列で持ち、読込時の文字列との比較で変更を判定する。絞り込みは `ICollectionView` のフィルタで行う。画面を閉じる前の確認は `Closing` イベントで行う。
- メニュー: `MNU_CUST_PROD_PRICE`（`customer_product_price_master`）。

---

## 33. 担当者別売上・粗利

暦月単位で、担当者別の売上額・原価・粗利・粗利率を表示する照会画面（売上・粗利分析画面の「担当者別」タブ。画面の構成は34章）。集計結果は保存せず、表示のたびに`sales`から集計する。月次締めの確定有無に関係なく任意の月を表示できる。

- **入力**: 年（4桁）と月。変えると自動で再取得する。初期値は今月。
- **担当者**: 伝票の担当者（`sales.employee_code`）。未設定の伝票は得意先の営業担当（`customers.sales_employee_code`）に計上し、それも無ければ「（担当者なし）」行にまとめる（末尾に表示）。
- **売上額**: 税抜。`amount − tax_amount`（`tax_unit=1,2`は`tax_amount`がNULLなので`amount`そのもの）。返品・値引を含む純額で、月次締めの売上額（29-1）と同じ定義。全担当者の合計は、その月の月次締めの売上額の合計（請求集約元の行を除く）と一致する。
- **原価**: `quantity × cost_price`の合計。値引の原価は保存時に0へ正規化済み（`SalesSlipTypeRules`）。
- **粗利**: 売上額 − 原価。粗利率は粗利 ÷ 売上額（%、小数1桁。売上額0なら空欄）。
- 請求集約は考慮しない（伝票の`customer_code`単位の実績をそのまま担当者へ計上する）。取消済み（`is_deleted`）の売上は含めない。

実装: `EmployeeSalesQueryService`（`Application/Analysis`）。画面は34章の`SalesSummaryWindow`が持つ。

---

## 34. 得意先別・商品別・仕入先別売上・粗利

担当者別（33章）・得意先別・商品別・仕入先別の4つの軸を、1つの画面（売上・粗利分析）のタブで切り替える（タブは見出しだけで、年・月、一覧、合計、CSV保存は全タブ共通。タブを切り替えると一覧を取り直す）。得意先別・商品別・仕入先別は担当者別と同じ構成で、軸だけが違う。暦月単位で売上額・原価・粗利・粗利率を表示し、集計結果は保存せず表示のたびに`sales`から集計する。入力（年・月、変えると自動再取得）、売上額・原価・粗利・粗利率の定義、取消済みを含めない点は33章と同じ。

- **得意先別**: 伝票の`customer_code`（請求集約元）単位。請求集約先には合算しない（元帳・月次締めと同じ。`docs/database-schema.md` 1-1節）。得意先コード順。
- **商品別**: 伝票明細の`product_code`単位。商品コード順。名称は商品マスタの現在の名称（無ければコード）。
- **仕入先別**: 売上明細の`supplier_code`（明細に保存した仕入先のスナップショット）単位。仕入先コード順で、仕入先なしの明細は「（仕入先なし）」（コードは空）として末尾に1行で出す。名称は仕入先マスタの現在の名称で、無効化した仕入先も引く（無ければコード）。仕入先を持たない既存の明細は「（仕入先なし）」に集計される。値引の行は仕入先を保持し、原価が0でマイナスの売上額としてその仕入先に計上される。
- 全得意先（全商品・全仕入先）の合計は、33章の全担当者の合計と一致する。

- **一覧の操作（分析の3画面共通）**: 列見出しのクリックでその列の昇順／降順に並べ替える（見出しに▲▼を表示）。初期表示は粗利の降順。粗利がマイナスの行は、粗利・粗利率を赤字で表示する（合計の粗利も同様。CSV保存には影響しない）。「CSV保存」は表示されている並び順のまま、ヘッダー付き・Shift_JISで保存する（金額は桁区切りなしの数値、粗利率は小数1桁。売上額0の粗利率は空欄）。

実装: `SalesSummaryQueryService`（`Application/Analysis`）、`SalesSummaryWindow`／`SalesSummaryViewModel`（`Analysis`。軸は選択中のタブ`SelectedTabIndex`＝`SalesSummaryKind`で、担当者別は`EmployeeSalesQueryService`の結果を`SalesSummaryItem`へ変換して同じ一覧に載せる。列見出しは軸に合わせてコードビハインドで差し替える）。仕入先別のクエリは`SalesSummaryQueryService.GetBySupplierAsync`。メニュー: 分類「分析」の`MNU_SALES_ANALYSIS`（`sales_analysis`、権限レベル1）。

---

## 35. 消費税率マスタ

システム管理配下の「消費税率マスタ管理」（`screen_key=tax_rate_master`、権限9）。`tax_rates`（`docs/database-schema.md` 2.3節）の追加・修正・削除を行う。税率は全伝票の税額に効くため管理者専用とする。

- **画面**: 左に一覧（施行日の新しい順。標準税率・軽減税率）、右に編集欄（施行日・標準税率・軽減税率）と［新規］［保存］［削除］。一覧で行を選ぶと修正・削除、［新規］で追加。施行日を入力できるのは追加のときだけ。
- **行の適用期間**: その行の施行日〜次に新しい有効行の施行日の前日（最新行は無期限）。
- **追加**: 有効な同じ施行日の行があれば拒否する。削除済みの同じ施行日の行があれば、その行を復活させて税率を上書きする（主キーが施行日のため、新しい行を挿入できない）。
- **修正**: 変えられるのは税率だけ。施行日は主キーのため変更できず、直したいときは削除して追加し直す。
- **削除**: 論理削除（`is_deleted`）。有効な行が最後の1件のときは拒否する（0件になると受注入力・売上入力で税率を解決できなくなる）。
- **伝票がある期間の保護**: 追加・修正・削除のいずれも、対象の行が受け持つ期間（追加は、追加後にその行が受け持つ期間）に未削除の受注（`order_slip.order_date`）または売上（`sales.slip_date`）の明細が1件でもあれば拒否する（判断理由は`docs/decisions.md`の「税・端数」節）。
- **入力値**: 税率は0以上100未満、小数2桁まで（`decimal(5,2)`）。標準税率と軽減税率の大小は問わない。
- **排他**: `row_version`で楽観的排他制御する。競合時は警告して一覧を取り直す。
- **反映**: 税率は受注入力・売上入力が画面を開いたときに読み込むため、開いている画面には反映されず、開き直すと反映される。請求・月次締め・帳票は`tax_rates`を読まない（伝票の`tax_rate`を使う）ので影響しない。
- メニュー: `MNU_TAX_RATE`（`tax_rate_master`）。

実装: `TaxRateService`（`Application/Master`。業務ルールはここに集約し、例外は`TaxRateValidationException`・`TaxRateConcurrencyException`）、`TaxRateMasterViewModel`、`TaxRateMasterWindow`。一覧の取得は`TaxRateQueryService`を使う。

---

## 36. 仕入先マスタ

マスタ管理配下の「仕入先マスタ」（`screen_key=supplier_master`、権限1）。`suppliers`（`docs/database-schema.md` 2.6-5節）の登録・修正・無効化を行う。商品の主仕入先（商品マスタ）、仕入先別原価（37章）、受注・売上明細の仕入先（4章）から参照される。

- **画面**: 銀行マスタ画面と同じ形。一覧は持たず、仕入先コード欄に直接入力して `Enter` で読み込む（未登録のコードは新規登録として扱う）。`Space` で仕入先検索モーダルから選ぶ。項目は仕入先コード・仕入先名・仕入先名カナ・郵便番号・住所1・住所2・電話番号・FAX番号・先方担当者・備考。
- **仕入先検索モーダル**: コード・名称・カナ・先方担当者の部分一致（全角・半角スペース区切りでAND）。有効な仕入先の全件を読み込んでメモリで絞り込む。仕入先マスタ・商品マスタの主仕入先・仕入先／商品／原価マスタで共用する（伝票明細の仕入先は商品検索で決まるため、明細からは開かない）。
- **登録・修正**: 仕入先コードと仕入先名は必須。各項目は列長（`database-schema.md` 2.6-5節）以内。登録済みのコード（無効化済みを含む）は新規登録できない。
- **無効化**: 論理削除（`is_deleted`）。有効な商品が主仕入先に指定している間は拒否し、商品マスタで指定を外してから無効化する。仕入先別原価の行・過去の伝票明細が参照していても無効化できる。
- **排他**: `row_version`で楽観的排他制御する。競合時は警告し、読み込み直す。
- **登録後**: 画面を起動直後の状態へ戻す（`docs/product-spec.md` UI/UX節）。

実装: `SupplierService`（`Application/Master`。`GetSuppliersAsync`〔有効のみ〕・`GetByCodeAsync`〔無効化済みを含む。訂正で読み込んだ明細の名称表示用〕・`GetActiveByCodeAsync`〔有効のみ。明細・商品マスタでの指定の検証用〕・登録・更新・無効化。`SupplierValidationException`・`SupplierConcurrencyException`）、`SupplierMasterWindow`／`SupplierMasterViewModel`、`SupplierMasterSearchDialog`／`SupplierMasterSearchDialogViewModel`。メニュー: `MNU_SUPPLIER_MASTER`（`supplier_master`）。

**商品マスタの主仕入先**: 商品マスタ画面の「主仕入先」欄（`Space`で検索、`Enter`で名称を照会、空欄＝なし）。`ProductService`は、主仕入先を変えたときだけ有効な仕入先かを検証する（変えずに保存し直すだけなら、指定先が後から無効化されていても拒否しない。得意先マスタの振込先口座と同じ方針）。

---

## 37. 仕入先／商品／原価マスタ

仕入先と商品の組み合わせに原価を設定するマスタ（`product_supplier_costs`、`docs/database-schema.md` 2.6-6節）。同じ商品でも仕入先によって原価が違うときに、商品マスタの行を増やさずに扱う。受注入力・売上入力の商品検索（マスタから）は、このマスタを商品マスタに LEFT JOIN した一覧を出し、選んだ行の仕入先と原価が明細に入る。原価が無い商品は仕入先なしの1行（標準原価）になる（転記元の詳細は2.2節）。

### 37-1. 画面

メインメニュー「マスタ管理」配下の「仕入先／商品／原価マスタ」（`screen_key=product_supplier_cost_master`、権限1）。得意先／商品／単価・掛率マスタ（32章）と同じ構成で、1つの画面で仕入先1件分の原価を商品の一覧に入力する。

- **仕入先**: コード欄に直接入力して `Enter`、または `Space`（横の「...」ボタンでも可）で仕入先検索モーダルから選ぶ。確定すると、その仕入先について**有効な商品の全件**を一覧に並べる。仕入先名を横に表示する。見つからない・無効なコードは、一覧を変えずにメッセージを表示する。登録は一覧に読み込み済みの仕入先に対して行う。
- **商品の絞り込み**: 商品コードまたは商品名の部分一致（大文字小文字を区別しない）。絞り込みは表示だけで、隠れた行の入力内容も残る。
- **一覧**（スプレッドシート状。入力できるのは原価だけ）: 商品コード／商品名／標準原価（参照）／原価。
  - **原価**: 0 以上、`decimal(15,4)` の範囲内。登録値は換算せずそのまま伝票へ転記される。
  - **標準原価**: 商品マスタの値の参照表示。原価が空欄の商品は、伝票明細にこの値が入る。
- **登録**: 「登録」ボタンで、変更した行だけをまとめて保存する（全件成功か全件失敗）。成功したら「登録しました」を表示し、画面を起動直後の状態（仕入先なし・一覧空）に戻す。原価が数値でない、または範囲外の場合は、商品コードを示して警告し、入力内容を残したまま保存しない。
- **空欄で登録＝無効化**: 登録済みの原価を空欄にして登録すると、その行を無効化する（伝票には標準原価が入る）。0 は有効な値として登録される。
- **未登録の変更の確認**: 登録していない変更があるまま、仕入先を選び直そうとしたとき、または画面を閉じようとしたときは、確認のメッセージを出し、「いいえ」なら操作を中止して入力を残す。

### 37-2. 無効化と再登録

無効化は論理削除（`is_deleted`）。**無効化済みの組み合わせに値を入力して登録すると、同じ行が有効に戻り、値は新しい値になる**（既存の値は引き継がない）。無効化済みの行の値は一覧に出ない（空欄）。

### 37-3. 実装

- `ProductSupplierCostService`（Application/Master）:
  - `GetSettingsAsync`: 有効な商品の全件に、仕入先の原価と RowVersion を付けて返す。無効化済みの行は原価を null（空欄）、RowVersion は持たせる。
  - `SaveSettingsAsync`: 原価の変更のリストを1回の `SaveChanges` で保存する。値が null なら無効化、値があれば追加・更新・復活。仕入先・商品の存在と有効性、原価の範囲を検証する。
  - `GetSelectableCostsAsync`: 商品検索の「マスタから」軸が商品マスタに LEFT JOIN する、有効な原価行（有効な仕入先のものだけ）を商品コード・仕入先コード順に返す。検索モーダルが全件を読み込み、メモリで商品と結合して並べる。
  - `ResolveDefaultAsync(productCode)`: 商品コードの直接入力・コピー機売上取込の（主仕入先, 原価）。`ResolveCostAsync(productCode, supplierCode?)`: 指定した仕入先の原価（仕入先が null、または有効な原価行が無ければ標準原価）。事前読込は持たず、1回の呼び出しで1〜2クエリで引く。
  - RowVersion の競合は `ProductSupplierCostConcurrencyException`、業務ルール違反は `ProductSupplierCostValidationException`。読込時の RowVersion と現在の行が違えば（読込後に他のユーザーが新規登録した場合を含む）競合として全件拒否する。
- `ProductSupplierCostMasterViewModel`／`ProductSupplierCostRow`／`ProductSupplierCostMasterWindow`（`Views/Master`）。一覧の行は原価を文字列で持ち、読込時の文字列との比較で変更を判定する。絞り込みは `ICollectionView` のフィルタで行う。画面を閉じる前の確認は `Closing` イベントで行う。
- 明細行の仕入先は表示のみ。仕入先と原価の設定は `SlipLineViewModel.ApplySupplier` に一本化し、商品検索モーダルを通る経路は選択結果（`ProductSelection`の仕入先・原価）から、検索を通らない経路（商品コードの直接入力・保存済み明細の読込）は `SlipLineSupplierHelper`（`ViewModels/Common`）が解決した値から設定する。
- メニュー: `MNU_SUPPLIER_COST`（`product_supplier_cost_master`）。

---

## 38. 商品マスタExcel取込

システム管理配下の「商品マスタExcel取込」（`screen_key=product_excel_import`、権限8）。Excel（.xlsx）の商品一覧から商品マスタ（`products`）を新規登録・上書き更新する。マスタを一括で書き換えるため権限8とする。

- **ファイル**: 1行目の見出し名で列を引く（必要な見出しは 商品コード／ブランド名／商品名／品番／JANコード／表示定価／最新価格相当。他の列・列の並びは問わない）。必要な見出しがすべて揃った最初のシートを読む。揃ったシートが無ければファイル全体のエラー。Excelで開いたままでも読める。
- **項目の対応**: 各値は前後の空白（全角を含む）を除き、文字列「NULL」は空とみなす。数値セルの商品コード・JANコードは整数の文字列にする。

| 商品マスタ | Excel |
|---|---|
| 商品コード | 商品コード |
| 商品名 | ブランド名・商品名・品番を半角空白で連結（空の値は詰める） |
| JANコード | JANコード（空ならNULL） |
| 標準原価 | 最新価格相当 |
| 定価 | 表示定価 |
| 税種別 | 新規は標準税率（1） |
| カナ・規格・単位 | 新規は空 |
| 外税単価・内税単価 | 新規は0 |

- **新規／更新**: 未登録の商品コードは新規登録する。登録済み（無効化済みを含む）の商品コードは、商品名・JANコード・標準原価・定価だけを上書きし、カナ・規格・単位・単価・税種別・主仕入先・無効化状態は変えない。無効化済みの商品は更新後も無効のまま。
- **行エラー**: 商品コードが空・20文字超・ファイル内で重複／商品名が空・200文字超／JANコードが13文字超／表示定価・最新価格相当が空・数値でない・負。エラー行は取り込まない。空行は無視する。
- **画面**: 「ファイル選択」またはドラッグ＆ドロップで読み込み、全行をプレビューする（行・商品コード・商品名・JANコード・標準原価・定価・状態〔新規／更新／エラー〕・理由）。件数サマリ（新規・更新・エラー）を出す。「取込実行」で確認ダイアログを出し、エラー以外の行を取り込む。取込後は同じ読込結果では再実行できない（読み込み直す）。
- **トランザクション**: 全件を1回の SaveChanges（1トランザクション）で保存し、1件でも失敗すれば何も反映しない。新規か更新かは取込実行時に登録状況を見直して決める（プレビュー後に他の端末で登録された商品は更新になる）。監査列にはログイン中の社員コードを入れる。

実装: `ProductExcelImportService`（`Application/Master`。`Parse(stream)`〔DBを見ない解析〕・`ReadAsync(path)`〔解析＋新規／更新の判定〕・`ImportAsync(rows)`）、`ProductExcelImportWindow`／`ProductExcelImportViewModel`（`Views/Master`・`ViewModels/Master`）。Excelの読込は ClosedXML。メニュー: `MNU_PRODUCT_IMPORT`（`product_excel_import`）。

---

## 39. 得意先マスタExcel取込

システム管理配下の「得意先マスタExcel取込」（`screen_key=customer_excel_import`、権限8）。得意先から回収したExcel（.xlsx）の一覧を、得意先マスタ（`customers`）へ**新規登録**する。初期登録用で、**登録済みの得意先コードは上書きせずエラーにする**。

- **テンプレート**: `docs/得意先マスタ登録テンプレート.xlsx`（「得意先入力」シート＋「区分の意味」シート）。入力欄は得意先マスタ画面の項目と同じ18列。締日・税区分・端数区分・代表者印字は数値コード、請求書フォーマットは A／B のまま入力してもらい、意味は「区分の意味」シートに載せる。入力規則（ドロップダウン・桁数・組み合わせ）と、行ごとの「チェック結果」列（S列。エラー行は赤）を持つが、貼り付けは入力規則をすり抜けるため、取込側でも同じ検証をやり直す。
- **ファイル**: 1行目の見出し名で列を引く（必須の見出しは 得意先コード／得意先名／締日／税区分／端数区分／代表者印字。それ以外の列は見出しがあれば読む。請求書フォーマットの見出しが無いファイルは全行 A として読む）。必須の見出しが揃った最初のシートを読む。**テンプレートは2〜4行目が説明・入力例のため、データは5行目から読む**。全項目が空の行は無視する。値の前後の空白（全角を含む）は除く。Excelで開いたままでも読める。
- **行エラー（ファイル内で判定）**: 得意先コードが空・半角10文字超・ファイル内で重複／得意先名が空／各項目の桁数超過（名称60・カナ60・郵便番号8・住所100・電話20・FAX20・担当者名40・各コード10）／締日が 0・1〜31・99 以外／税区分が 1〜4 以外／端数区分が 1〜3 以外／代表者印字が 0・1 以外／請求書フォーマットが A・B・空欄（＝A）以外（小文字は可）／締日と税区分の組み合わせ不正（締日0＝税区分3か4、締日1〜31・99＝税区分1か2）／振込先口座1と2が同一。
- **行エラー（DBとの突き合わせ）**: 登録済み（無効化済みを含む）の得意先コード／営業担当社員コードが社員マスタに無い（無効化済み含む）／振込先口座が口座マスタに無い（無効化済み含む）／請求得意先コードの検証（`BillingAggregationValidator`。都度得意先は集約元になれない、集約先が実在し自身が集約先であること、締日・税区分・端数区分の一致）。集約先はDB上の得意先でも、同じファイルの新規行でもよい。集約先の行がエラーで取り込まれない場合、その集約元の行も取り込めない。請求得意先コードが空欄なら自分自身（単独で請求）。
- **画面**: 「ファイル選択」またはドラッグ＆ドロップで読み込み、全行をプレビューする（行・得意先コード・得意先名・締日・税区分・端数区分・請求得意先・状態〔新規／エラー〕・理由）。件数サマリを出し、「取込実行」で確認ダイアログを出して、エラー以外の行を登録する。取込後は同じ読込結果では再実行できない（読み込み直す）。
- **トランザクション**: 全件を1トランザクションで登録し、1件でも失敗すれば何も反映しない。実行直前にDBとの突き合わせをやり直し、プレビュー後に新たなエラーが出ていれば何も登録せずにエラーを表示する（読み込み直す）。まず全件を「請求得意先＝自分自身」で登録し、次に集約元の請求得意先コードを更新する（`docs/database-schema.md` 2.1節）。監査列にはログイン中の社員コードを入れる。

実装: `CustomerExcelImportService`（`Application/Master`。`Parse(stream)`〔DBを見ない解析〕・`ReadAsync(path)`〔解析＋DB突き合わせ〕・`ImportAsync(rows)`）、`CustomerExcelImportWindow`／`CustomerExcelImportViewModel`（`Views/Master`・`ViewModels/Master`）。Excelの読込は ClosedXML。締日と税区分の組み合わせ判定は `CustomerService.IsValidTaxUnitClosingDayCombo` を共用する。メニュー: `MNU_CUSTOMER_IMPORT`（`customer_excel_import`）。

---

## 40. コピー機マスタExcel取込

システム管理配下の「コピー機マスタExcel取込」（`screen_key=copier_excel_import`、権限9）。Excel（.xlsx）の一覧から、コピー機マスタ（`copier_machines`、30章）を新規登録・上書き更新する。

- **テンプレート**: `docs/コピー機マスタ登録テンプレート.xlsx`（「コピー機入力」シート＋「説明」シート）。入力欄は 機番・得意先コード・備考 の3列。入力規則と、行ごとの「チェック結果」列（D列。エラー行は赤）を持つが、貼り付けは入力規則をすり抜けるため、取込側でも同じ検証をやり直す。
- **ファイル**: 1行目の見出し名で列を引く（必須の見出しは 機番／得意先コード。備考は見出しがあれば読む）。必須の見出しが揃った最初のシートを読む。**テンプレートは2〜4行目が説明・入力例のため、データは5行目から読む**。全項目が空の行は無視する。値の前後の空白（全角を含む）は除く。Excelで開いたままでも読める。
- **行エラー（ファイル内）**: 機番が空・半角20文字超（全角を含む）・ファイル内で重複／得意先コードが空・10文字超／備考が100文字超。
- **行エラー（DBとの突き合わせ）**: 得意先コードが得意先マスタに無い、または無効化済み（コピー機マスタ画面と同じ条件）。
- **新規／更新**: 未登録の機番は新規登録する。登録済み（無効化済みを含む）の機番は、得意先コードと備考をExcelの値で上書きし、無効化済みは有効に戻す（備考が空ならnullになる）。
- **画面**: 「ファイル選択」またはドラッグ＆ドロップで読み込み、全行をプレビューする（行・機番・得意先コード・得意先名・備考・状態〔新規／更新／エラー〕・理由）。件数サマリを出し、「取込実行」で確認ダイアログを出して、エラー以外の行を取り込む。取込後は同じ読込結果では再実行できない（読み込み直す）。
- **トランザクション**: 全件を1回の SaveChanges（1トランザクション）で保存し、1件でも失敗すれば何も反映しない。実行直前にDBとの突き合わせをやり直し、プレビュー後に新たなエラーが出ていれば何も登録せずにエラーを表示する（読み込み直す）。新規か更新かは見直した結果で決める。監査列にはログイン中の社員コードを入れる。

実装: `CopierExcelImportService`（`Application/Master`。`Parse(stream)`〔DBを見ない解析〕・`ReadAsync(path)`〔解析＋DB突き合わせ〕・`ImportAsync(rows)`）、`CopierExcelImportWindow`／`CopierExcelImportViewModel`（`Views/Master`・`ViewModels/Master`）。見出しの特定とセルの読み取りは、得意先取込と共通の `ExcelImportReader`（`Application/Master`）。メニュー: `MNU_COPIER_XLSX`（`copier_excel_import`）。

---

## 41. 得意先／商品／単価・掛率マスタExcel取込

システム管理配下の「得意先／商品／単価・掛率マスタExcel取込」（`screen_key=customer_product_price_excel_import`、権限9）。Excel（.xlsx）の一覧から、得意先／商品／単価マスタ（`customer_product_prices`）と得意先／商品／定価掛率マスタ（`customer_product_rates`）を追加・上書き更新する（32章の画面と同じ2マスタ）。1行が「得意先×商品」の組み合わせで、単価と掛率を同じ行に持つ。

- **テンプレート**: `docs/単価掛率マスタ登録テンプレート.xlsx`（「単価掛率入力」シート＋「説明」シート）。入力欄は 得意先コード・商品コード・単価・掛率 の4列。入力規則と、行ごとの「チェック結果」列（E列。エラー行は赤）を持つが、貼り付けは入力規則をすり抜けるため、取込側でも同じ検証をやり直す。
- **ファイル**: 1行目の見出し名で列を引く（必須の見出しは 得意先コード／商品コード／単価／掛率）。必須の見出しが揃った最初のシートを読む。**テンプレートは2〜4行目が説明・入力例のため、データは5行目から読む**。全項目が空の行は無視する。値の前後の空白（全角を含む）は除く。Excelで開いたままでも読める。
- **単価・掛率の空欄**: 空欄は「変更しない」。値のある項目だけを追加・上書きする。0 は有効な値（空欄とは別）。**Excelからは無効化しない**（無効化は32章の画面で空欄にして登録する）。
- **行エラー（ファイル内）**: 得意先コードが空・10文字超／商品コードが空・20文字超／同じ（得意先コード，商品コード）がファイル内で重複／単価と掛率が両方空／単価が数値でない・負・`decimal(15,4)` の範囲外・小数5桁以上（丸めて取り込まない）／掛率が 0〜100 の整数でない。
- **行エラー（DBとの突き合わせ）**: 得意先が無い・無効化済み／商品が無い・無効化済み（32章の登録と同じ条件）。
- **新規／更新**: 値のある単価または掛率が、**有効な登録を上書きする**行は「更新」、それ以外（未登録への追加、無効化済みの復活）は「新規」。無効化済みの組み合わせに値を入れると有効に戻り、値は新しい値になる（32-2節と同じ）。
- **画面**: 「ファイル選択」またはドラッグ＆ドロップで読み込み、全行をプレビューする（行・得意先コード・得意先名・商品コード・商品名・単価・掛率・状態〔新規／更新／エラー〕・理由）。件数サマリを出し、「取込実行」で確認ダイアログを出して、エラー以外の行を取り込む。取込後は同じ読込結果では再実行できない（読み込み直す）。
- **トランザクション**: 全件を1回の SaveChanges（1トランザクション）で保存し、1件でも失敗すれば何も反映しない。実行直前にDBとの突き合わせをやり直し、プレビュー後に新たなエラーが出ていれば何も登録せずにエラーを表示する（読み込み直す）。32章の画面と違い行ごとの RowVersion の照合はしない。監査列にはログイン中の社員コードを入れる。

実装: `CustomerProductPriceExcelImportService`（`Application/Master`。`Parse(stream)`・`ReadAsync(path)`・`ImportAsync(rows)`）、`CustomerProductPriceExcelImportWindow`／`CustomerProductPriceExcelImportViewModel`（`Views/Master`・`ViewModels/Master`）。単価・掛率の範囲定数は `CustomerProductPriceService` と共用する。メニュー: `MNU_PRICE_IMPORT`（`customer_product_price_excel_import`）。

---

## 42. 仕入先マスタExcel取込

システム管理配下の「仕入先マスタExcel取込」（`screen_key=supplier_excel_import`、権限9）。Excel（.xlsx）の一覧から、仕入先マスタ（`suppliers`、36章）を新規登録・上書き更新する。

- **テンプレート**: `docs/仕入先マスタ登録テンプレート.xlsx`（「仕入先入力」シート＋「説明」シート）。入力欄は仕入先マスタ画面の項目と同じ10列（仕入先コード・仕入先名・カナ・郵便番号・住所1・住所2・電話番号・FAX番号・先方担当者・備考）。入力規則と、行ごとの「チェック結果」列（K列。エラー行は赤）を持つが、貼り付けは入力規則をすり抜けるため、取込側でも同じ検証をやり直す。
- **ファイル**: 1行目の見出し名で列を引く（必須の見出しは 仕入先コード／仕入先名。それ以外の列は見出しがあれば読む）。必須の見出しが揃った最初のシートを読む。**テンプレートは2〜4行目が説明・入力例のため、データは5行目から読む**。全項目が空の行は無視する。値の前後の空白（全角を含む）は除く。Excelで開いたままでも読める。
- **行エラー**: 仕入先コードが空・半角10文字超（全角を含む）・ファイル内で重複／仕入先名が空／各項目の桁数超過（名称60・カナ60・郵便番号8・住所100・電話20・FAX20・先方担当者40・備考100）。DBとの突き合わせによるエラーは無い（仕入先は他のマスタを参照しない）。
- **新規／更新**: 未登録の仕入先コードは新規登録する。登録済み（無効化済みを含む）の仕入先コードは、全項目をExcelの値で上書きし（空欄の項目は空になる）、無効化済みは有効に戻す。無効化済みの仕入先を有効に戻すだけで、商品の主仕入先・仕入先別原価（37章）には触れない。
- **画面**: 「ファイル選択」またはドラッグ＆ドロップで読み込み、全行をプレビューする（行・仕入先コード・仕入先名・電話番号・先方担当者・状態〔新規／更新／エラー〕・理由）。件数サマリを出し、「取込実行」で確認ダイアログを出して、エラー以外の行を取り込む。取込後は同じ読込結果では再実行できない（読み込み直す）。
- **トランザクション**: 全件を1回の SaveChanges（1トランザクション）で保存し、1件でも失敗すれば何も反映しない。新規か更新かは取込実行時に登録状況を見直して決める（プレビュー後に他の端末で登録された仕入先は更新になる）。監査列にはログイン中の社員コードを入れる。

実装: `SupplierExcelImportService`（`Application/Master`。`Parse(stream)`〔DBを見ない解析〕・`ReadAsync(path)`〔解析＋新規／更新の判定〕・`ImportAsync(rows)`）、`SupplierExcelImportWindow`／`SupplierExcelImportViewModel`（`Views/Master`・`ViewModels/Master`）。見出しの特定とセルの読み取りは `ExcelImportReader`（`Application/Master`）。メニュー: `MNU_SUPPLIER_XLSX`（`supplier_excel_import`）。

---

## 43. 社員マスタExcel取込

システム管理配下の「社員マスタExcel取込」（`screen_key=employee_excel_import`、権限9）。Excel（.xlsx）の一覧から、社員マスタ（`employees`）を新規登録・上書き更新する。

- **テンプレート**: `docs/社員マスタ登録テンプレート.xlsx`（「社員入力」シート＋「説明」シート）。入力欄は社員マスタ画面の項目と同じ4列（社員コード・社員名・カナ・権限レベル）。入力規則（桁数・重複・権限レベルのドロップダウン）と、行ごとの「チェック結果」列（E列。エラー行は赤）を持つが、貼り付けは入力規則をすり抜けるため、取込側でも同じ検証をやり直す。
- **ファイル**: 1行目の見出し名で列を引く（必須の見出しは 社員コード／社員名／権限レベル。カナは見出しがあれば読む）。必須の見出しが揃った最初のシートを読む。**テンプレートは2〜4行目が説明・入力例のため、データは5行目から読む**。全項目が空の行は無視する。値の前後の空白（全角を含む）は除く。Excelで開いたままでも読める。
- **行エラー**: 社員コードが空・半角10文字超（全角を含む）・ファイル内で重複／社員名が空／桁数超過（社員名40・カナ40）／権限レベルが 0〜9 の整数でない（9＝管理者、1＝一般。`docs/product-spec.md` 用語）。DBとの突き合わせによるエラーは無い（社員は他のマスタを参照しない）。
- **新規／更新**: 未登録の社員コードは新規登録する。登録済み（無効化済みを含む）の社員コードは、社員名・カナ・権限レベルをExcelの値で上書きし（カナが空欄なら空になる）、無効化済みは有効に戻す。**Excelからは無効化しない**（無効化は社員マスタ画面で行う）。社員マスタ画面と同じく、取込を実行している社員自身の権限レベルも書き換えられる。
- **画面**: 「ファイル選択」またはドラッグ＆ドロップで読み込み、全行をプレビューする（行・社員コード・社員名・カナ・権限レベル・状態〔新規／更新／エラー〕・理由）。件数サマリを出し、「取込実行」で確認ダイアログを出して、エラー以外の行を取り込む。取込後は同じ読込結果では再実行できない（読み込み直す）。
- **トランザクション**: 全件を1回の SaveChanges（1トランザクション）で保存し、1件でも失敗すれば何も反映しない。新規か更新かは取込実行時に登録状況を見直して決める（プレビュー後に他の端末で登録された社員は更新になる）。監査列にはログイン中の社員コードを入れる。

実装: `EmployeeExcelImportService`（`Application/Master`。`Parse(stream)`〔DBを見ない解析〕・`ReadAsync(path)`〔解析＋新規／更新の判定〕・`ImportAsync(rows)`）、`EmployeeExcelImportWindow`／`EmployeeExcelImportViewModel`（`Views/Master`・`ViewModels/Master`）。見出しの特定とセルの読み取りは `ExcelImportReader`（`Application/Master`）。メニュー: `MNU_EMPLOYEE_XLSX`（`employee_excel_import`）。

---

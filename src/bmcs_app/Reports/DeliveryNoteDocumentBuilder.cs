using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using bmcs_app.Application.Sales;
using bmcs_app.Domain.Enums;

namespace bmcs_app.Reports;

/// <summary>
/// 納品書のレイアウト。
/// 参考実装（別リポジトリ <c>bmcs_app.Sales/Services/SalesPrintHelper.cs</c>の
/// <c>BuildTripleDocument</c>系）を移植したもの。1枚のA4を<see cref="SectionTitles"/>の3セクションに
/// 分け、同一内容を「納品書（控）」「請求書」「納品書」の順に印字する（内容は3セクションとも同一で、
/// タイトルのみ異なる。複写紙の代わりに手で切り分けて配布する運用）。
/// 適格請求書としては扱わない（design_document.md の【要確認】が未解決のため注記を出さない）。
/// 担当者は <c>sales</c> に列が無いため印字しない。
/// </summary>
public sealed class DeliveryNoteDocumentBuilder(DeliveryNoteData data) : ReportDocumentBuilder
{
    private static readonly IReadOnlyList<ReportColumn> ColumnDefinitions =
    [
        new("行", 28, ReportColumnAlign.Center),
        new("商品コード", 82, ReportColumnAlign.Left),
        new("商品名", 0, ReportColumnAlign.Left),
        new("数量", 52, ReportColumnAlign.Right),
        new("単価", 72, ReportColumnAlign.Right),
        new("金額", 76, ReportColumnAlign.Right),
        new("税率", 42, ReportColumnAlign.Right),
        new("摘要", 76, ReportColumnAlign.Left),
    ];

    private readonly IReadOnlyList<ReportColumn> _columns = data.TaxUnit.IsTaxInclusive()
        ? ColumnDefinitions.Select((c, i) => i switch
            {
                4 => c with { Header = "単価(税込)" },
                5 => c with { Header = "金額(税込)" },
                _ => c,
            }).ToList()
        : ColumnDefinitions;

    // ── 3段複写のセクション定義。ミシン目で3等分された用紙に、上から順にこのタイトルで印字する ──
    private static readonly string[] SectionTitles = ["納品書（控）", "請求書", "納品書"];

    /// <summary>
    /// 左端パンチ穴（紙端から穴中心10mm・直径6mm＝穴の右端13mm）を避けるための右シフト量。
    /// 幅は変えずに全体を平行移動するため、左余白は約18mm、右余白は約7mmになる。
    /// 実機で穴にかかる・右端が切れる場合はこの値で調整する。
    /// </summary>
    private const double PunchHoleShiftX = 20.0;

    private const double SectionGap = 12.0;
    private const double SectionHeight = (ContentHeight - 2 * SectionGap) / 3;

    // ── 1セクションに3つ分詰めるため、通常の単一フロー帳票より縮小した寸法を使う ──────────
    private const double CondensedTableHeaderHeight = 18.0;
    private const double CondensedLineHeight = 16.0;
    private const double CondensedFontSize = 9.5;

    /// <summary>1セクションあたりの明細行数（固定。3セクションの高さを揃えるため空行にも罫線を引く）。</summary>
    private const int LinesPerSection = 6;

    /// <summary>
    /// フッター（税率別内訳・合計）の固定高さ。最終ページのセクション下端に固定高さで置く。
    /// 税率の混在数（最大3区分）で高さが変わらず、合計欄が欠けない。
    /// </summary>
    private const double FooterHeight = 80.0;

    public FixedDocument Build()
    {
        var document = new FixedDocument();
        var remaining = new List<DeliveryNoteLine>(data.Lines);

        var first = remaining.Take(LinesPerSection).ToList();
        remaining = remaining.Skip(LinesPerSection).ToList();
        var totalPages = 1 + (remaining.Count > 0 ? (int)Math.Ceiling(remaining.Count / (double)LinesPerSection) : 0);

        AddPage(document, first, isFirst: true, isLast: remaining.Count == 0, pageNumber: 1, totalPages);

        var pageNumber = 2;
        while (remaining.Count > 0)
        {
            var chunk = remaining.Take(LinesPerSection).ToList();
            remaining = remaining.Skip(LinesPerSection).ToList();
            AddPage(document, chunk, isFirst: false, isLast: remaining.Count == 0, pageNumber: pageNumber++, totalPages);
        }

        return document;
    }

    private void AddPage(
        FixedDocument document, List<DeliveryNoteLine> lines, bool isFirst, bool isLast, int pageNumber, int totalPages)
    {
        var fixedPage = new FixedPage { Width = A4Width, Height = A4Height, Background = Brushes.White };

        var root = new StackPanel { Width = ContentWidth, Background = Brushes.White };
        for (var i = 0; i < SectionTitles.Length; i++)
        {
            if (i > 0)
            {
                // セクション間の余白（ミシン目の実線は印字しない）。
                root.Children.Add(new Rectangle { Height = SectionGap * 2, Fill = Brushes.Transparent });
            }

            root.Children.Add(BuildSection(SectionTitles[i], lines, isFirst, isLast, pageNumber, totalPages));
        }

        FixedPage.SetLeft(root, MarginX + PunchHoleShiftX);
        FixedPage.SetTop(root, MarginY);
        fixedPage.Children.Add(root);

        // FixedPage は Show/ShowDialog のビジュアルツリーに乗らないため、
        // レイアウトを自分で確定させる必要がある（参考実装と同じ手順）。
        fixedPage.Measure(new Size(A4Width, A4Height));
        fixedPage.Arrange(new Rect(0, 0, A4Width, A4Height));
        fixedPage.UpdateLayout();

        var pageContent = new PageContent();
        ((IAddChild)pageContent).AddChild(fixedPage);
        document.Pages.Add(pageContent);
    }

    private FrameworkElement BuildSection(
        string title, List<DeliveryNoteLine> lines, bool isFirst, bool isLast, int pageNumber, int totalPages)
    {
        var section = new DockPanel { Width = ContentWidth, Height = SectionHeight };

        // フッターはセクション下端に固定高さで置く（明細・ヘッダーの高さに左右されない）。
        if (isLast)
        {
            var footer = BuildSectionFooter();
            DockPanel.SetDock(footer, Dock.Bottom);
            section.Children.Add(footer);
        }

        var top = new StackPanel();
        if (isFirst)
        {
            top.Children.Add(BuildSectionHeader(title, totalPages > 1 ? PageLabel(pageNumber, totalPages) : ""));
            top.Children.Add(BuildSectionSlipMeta());
            top.Children.Add(HLine(0.75));
        }
        else
        {
            top.Children.Add(BuildSectionCompactHeader(title, pageNumber, totalPages));
            top.Children.Add(HLine(0.75));
        }

        top.Children.Add(BuildSectionLinesTable(lines));
        section.Children.Add(top);

        return section;
    }

    /// <summary>
    /// セクション先頭。タイトル行（日付・タイトル）の右側に自社情報（枠なし）を置き、
    /// 左側のタイトルの下に宛先を置く。自社情報はタイトルと同じ高さから始まる。
    /// </summary>
    private FrameworkElement BuildSectionHeader(string title, string pageLabel)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // 1段目: タイトル（中央）。ページ表記は左端。
        var titleText = data.IssueCount > 0 ? $"{title}（再発行）" : title;
        var titleTb = Tb(titleText, 16, FontWeights.Bold, TextAlignment.Center);
        titleTb.Margin = new Thickness(0, 0, 0, 3);
        Grid.SetColumnSpan(titleTb, 2);
        grid.Children.Add(titleTb);

        if (!string.IsNullOrEmpty(pageLabel))
        {
            var pageTb = Tb(pageLabel, 9);
            pageTb.VerticalAlignment = VerticalAlignment.Bottom;
            grid.Children.Add(pageTb);
        }

        // 2段目: 宛先（左）・伝票日付（タイトルの真下で中央）・自社情報（右）の上端をそろえる。
        const double bodyTop = 3;

        var customer = BuildSectionCustomerBlock();
        customer.Margin = new Thickness(0, bodyTop, 0, 3);
        Grid.SetRow(customer, 1);
        grid.Children.Add(customer);

        var dateTb = Tb(data.SlipDate.ToString("yyyy年MM月dd日"), 13, align: TextAlignment.Center);
        dateTb.HorizontalAlignment = HorizontalAlignment.Center;
        dateTb.VerticalAlignment = VerticalAlignment.Top;
        dateTb.Margin = new Thickness(0, bodyTop, 0, 0);
        Grid.SetRow(dateTb, 1);
        Grid.SetColumnSpan(dateTb, 2);
        grid.Children.Add(dateTb);

        // 納品書は適格請求書として扱わない方針のため代表者印字は常に行わない（docs/report-spec.md 2-1節）。
        // ブロックは右端に寄せ、中の各行は左端をそろえる。
        var company = new StackPanel
        {
            Margin = new Thickness(0, bodyTop, 0, 3),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
        };
        company.Children.Add(BuildCompanyInfoBox(data.Company, printRepresentative: false, nameFontSize: 13, bordered: false,
            compact: true, boldRegistrationNumber: false, textAlign: TextAlignment.Left));
        if (data.BillingBankAccounts.Count > 0)
        {
            company.Children.Add(BuildBankAccountLines());
        }

        Grid.SetRow(company, 1);
        Grid.SetColumn(company, 1);
        grid.Children.Add(company);

        return grid;
    }

    /// <summary>自社情報の下に左端をそろえて置く振込先口座。「お振込先：」を口座1の左に付け、口座2はその下に揃える。</summary>
    private FrameworkElement BuildBankAccountLines()
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 4, 0, 0),
        };
        panel.Children.Add(Tb("お振込先：", 8));

        var accounts = new StackPanel();
        foreach (var account in data.BillingBankAccounts)
        {
            accounts.Children.Add(Tb(FormatBankAccount(account), 8));
        }

        panel.Children.Add(accounts);
        return panel;
    }

    private static TextBlock Wrapped(TextBlock tb)
    {
        tb.TextWrapping = TextWrapping.Wrap;
        return tb;
    }

    private FrameworkElement BuildSectionCustomerBlock()
    {
        // 縦幅が限られるため、通常版（BuildCustomerBlock）とは異なり郵便番号の行と住所の行の2行にまとめる。
        // 中央の伝票日付と重ならないよう幅を制限し、長い住所・宛名は折り返す。
        var panel = new StackPanel { MaxWidth = 290, HorizontalAlignment = HorizontalAlignment.Left };
        if (!string.IsNullOrWhiteSpace(data.CustomerPostalCode))
        {
            panel.Children.Add(Tb($"〒{data.CustomerPostalCode}", 10));
        }

        var address = string.Join("　", new[] { data.CustomerAddress1, data.CustomerAddress2 }
            .Where(a => !string.IsNullOrWhiteSpace(a)));
        if (address.Length > 0)
        {
            panel.Children.Add(Wrapped(Tb(address, 10)));
        }

        panel.Children.Add(Wrapped(Tb($"{data.CustomerName}　御中", 15, FontWeights.Bold)));
        panel.Children.Add(CustomerCodeLine(data.CustomerCode));
        return panel;
    }

    private FrameworkElement BuildSectionSlipMeta()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 3) };
        row.Children.Add(Tb("伝票No.:　", 9, FontWeights.Bold));
        row.Children.Add(Tb(data.SalesSlipNumber, 9));

        if (!string.IsNullOrWhiteSpace(data.SlipRemarks))
        {
            row.Children.Add(new Rectangle { Width = 20, Fill = Brushes.Transparent });
            row.Children.Add(Tb("摘要:　", 9));
            row.Children.Add(Tb(data.SlipRemarks, 9));
        }

        return row;
    }

    private FrameworkElement BuildSectionCompactHeader(string title, int pageNumber, int totalPages)
    {
        // 「納品書（控）」のように括弧で終わるタイトルは「納品書（控・続き）」にして括弧の重複を避ける。
        var continuedTitle = title.EndsWith('）') ? $"{title[..^1]}・続き）" : $"{title}（続き）";

        return BuildContinuationHeaderRow(
            continuedTitle, $"伝票No. {data.SalesSlipNumber}　{data.CustomerName}　御中", pageNumber, totalPages, 3);
    }

    private FrameworkElement BuildSectionLinesTable(List<DeliveryNoteLine> lines)
    {
        var container = new StackPanel();

        container.Children.Add(BuildTableHeaderRow(_columns, CondensedTableHeaderHeight, CondensedFontSize));
        container.Children.Add(HLine(0.5));

        for (var i = 0; i < lines.Count; i++)
        {
            container.Children.Add(BuildTableRow(
                _columns, isHeader: false, AlternatingRowBackground(i), BuildLineCells(lines[i]),
                CondensedLineHeight, CondensedFontSize));
        }

        // 空行パディング。ミシン目位置を合わせるため、行数が足りなくても常にLinesPerSection行に揃える。
        for (var i = lines.Count; i < LinesPerSection; i++)
        {
            container.Children.Add(BuildTableRow(
                _columns, isHeader: false, Brushes.White, new string?[_columns.Count],
                CondensedLineHeight, CondensedFontSize));
        }

        return container;
    }

    private static string?[] BuildLineCells(DeliveryNoteLine line)
    {
        var slipTypePrefix = line.SlipType switch
        {
            SlipType.Return => "[返品] ",
            SlipType.Discount => "[値引] ",
            _ => "",
        };
        var reducedRatePrefix = line.TaxCategory == TaxCategory.Reduced ? "※ " : "";
        var productName = slipTypePrefix + reducedRatePrefix + line.ProductName;

        return
        [
            line.LineNumber.ToString(),
            line.ProductCode,
            productName,
            line.Quantity.ToString("N0"),
            line.UnitPrice.ToString("#,##0.####"),
            line.Amount.ToString("N0"),
            $"{line.TaxRate:N0}%",
            line.LineRemarks,
        ];
    }

    /// <summary>
    /// 固定高さ（<see cref="FooterHeight"/>）のフッター。左に注記・税率別内訳、右に合計を並べて縦を詰める。
    /// </summary>
    private FrameworkElement BuildSectionFooter()
    {
        var panel = new StackPanel();
        panel.Children.Add(HLine(0.75));

        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var notes = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
        var totals = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right };

        if (data.TaxUnit == TaxUnit.Invoice)
        {
            totals.Children.Add(BuildTotalRow("税抜合計", data.TaxExcludedTotal, large: true));

            var note = Tb("※ 消費税は月次請求書にてご確認ください", 8);
            note.Foreground = Brushes.Gray;
            notes.Children.Add(note);
        }
        else
        {
            if (data.Lines.Any(l => l.TaxCategory == TaxCategory.Reduced))
            {
                var reducedRate = data.Lines.First(l => l.TaxCategory == TaxCategory.Reduced).TaxRate;
                var reducedNote = Tb($"※ は軽減税率（{reducedRate:0.##}%）対象商品です", 9);
                reducedNote.Foreground = Brushes.Gray;
                notes.Children.Add(reducedNote);
            }

            foreach (var bucket in data.TaxBreakdowns)
            {
                notes.Children.Add(BuildBreakdownRow(bucket, fontSize: 9, compact: true));
            }

            totals.Children.Add(BuildTotalRow("税抜合計", data.TaxExcludedTotal, large: false));
            totals.Children.Add(BuildTotalRow("消費税合計", data.TaxTotal, large: false));
            totals.Children.Add(HLine(1));
            totals.Children.Add(BuildTotalRow("税込合計", data.GrandTotal, large: true));
        }

        body.Children.Add(notes);
        Grid.SetColumn(totals, 1);
        body.Children.Add(totals);
        panel.Children.Add(body);

        return new Border { Height = FooterHeight, ClipToBounds = true, Child = panel };
    }
}

using System.Globalization;
using bmcs_app.Application.Common;
using bmcs_app.Domain.Entities;
using bmcs_app.Infrastructure;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace bmcs_app.Application.Master;

/// <summary>プレビュー行の判定状態。</summary>
public enum EmployeeImportStatus
{
    /// <summary>未登録の社員コード。新規登録する。</summary>
    New,
    /// <summary>登録済み（無効化済みを含む）の社員コード。全項目をExcelの値で上書きし、有効にする。</summary>
    Update,
    /// <summary>取込不可（<see cref="EmployeeImportRow.Reason"/> に理由）。</summary>
    Error,
}

/// <summary>Excelの1行。カナは空欄なら null。権限レベルは解析できなければ null（その行はエラー）。</summary>
public sealed record EmployeeImportRow(
    int RowNumber,
    string EmployeeCode,
    string EmployeeName,
    string? EmployeeNameKana,
    byte? PermissionLevel,
    EmployeeImportStatus Status,
    string? Reason);

/// <summary>読込結果。<see cref="FileError"/> が非nullならファイル全体が取込不可。</summary>
public sealed record EmployeeImportReadResult(string? FileError, IReadOnlyList<EmployeeImportRow> Rows);

/// <summary>
/// 社員マスタのExcel取込（docs/design_document.md 43章）。1行目の見出し名で列を特定し、
/// 全件を1トランザクションで登録する。登録済みの社員コードは全項目を上書きする。
/// </summary>
public class EmployeeExcelImportService(
    BmcsDbContext dbContext,
    ICurrentEmployeeContext currentEmployeeContext,
    ILogger<EmployeeExcelImportService> logger)
{
    /// <summary>テンプレートは2〜4行目が説明・入力例のため、データは5行目から読む。</summary>
    private const int FirstDataRow = 5;

    /// <summary>権限レベルの上限（9＝管理者。docs/product-spec.md 用語）。</summary>
    public const int MaxPermissionLevel = 9;

    private static readonly string[] RequiredHeaders = ["社員コード", "社員名", "権限レベル"];

    /// <summary>Excelを読み、行ごとに検証して新規／更新／エラーを判定する。</summary>
    public async Task<EmployeeImportReadResult> ReadAsync(string path, CancellationToken cancellationToken = default)
    {
        // Excelで開いたままでも読めるよう、共有読み取りで開く。
        var parsed = await Task.Run(() =>
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return Parse(stream);
        }, cancellationToken);
        return parsed.FileError is not null
            ? parsed
            : new EmployeeImportReadResult(null, await ValidateAgainstDbAsync(parsed.Rows, cancellationToken));
    }

    /// <summary>ブックを解析する（DBを見ない）。見出しが揃った最初のシートを対象にする。</summary>
    public static EmployeeImportReadResult Parse(Stream stream)
    {
        using var workbook = new XLWorkbook(stream);
        return ExcelImportReader.FindSheet(workbook, RequiredHeaders) is var (sheet, columns)
            ? new EmployeeImportReadResult(null, ParseRows(sheet, columns))
            : new EmployeeImportReadResult(ExcelImportReader.MissingHeadersMessage(RequiredHeaders), []);
    }

    private static List<EmployeeImportRow> ParseRows(IXLWorksheet sheet, Dictionary<string, int> columns)
    {
        var rows = new List<EmployeeImportRow>();
        var seen = new HashSet<string>();
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 0;
        for (var r = FirstDataRow; r <= lastRow; r++)
        {
            string Text(string header) => ExcelImportReader.Text(sheet, columns, r, header);

            var code = Text("社員コード");
            var name = Text("社員名");
            var kana = Text("カナ") is { Length: > 0 } k ? k : null;
            var levelText = Text("権限レベル");
            if (code.Length == 0 && name.Length == 0 && kana is null && levelText.Length == 0)
            {
                continue; // 書式・数式だけ残った空行
            }

            byte? level = byte.TryParse(levelText, NumberStyles.None, CultureInfo.InvariantCulture, out var v) && v <= MaxPermissionLevel
                ? v
                : null;

            string? error =
                code.Length == 0 ? "社員コードが空です。"
                : code.Length > 10 || !code.All(ch => ch is > ' ' and < '\u007f') ? "社員コードは半角（英数記号）10文字以内にしてください。"
                : !seen.Add(code) ? "社員コードがファイル内で重複しています。"
                : name.Length == 0 ? "社員名が空です。"
                : name.Length > 40 ? "社員名が40文字を超えています。"
                : kana?.Length > 40 ? "カナが40文字を超えています。"
                : level is null ? $"権限レベルは 0〜{MaxPermissionLevel} の整数にしてください。"
                : null;

            rows.Add(new EmployeeImportRow(r, code, name, kana, level,
                error is null ? EmployeeImportStatus.New : EmployeeImportStatus.Error, error));
        }

        return rows;
    }

    /// <summary>
    /// DBとの突き合わせ（社員コードの登録済み）。解析でエラーでない行だけを見て、新規／更新を決める。
    /// プレビューと取込実行の両方から呼ぶ。社員は他のマスタを参照しないため、エラーは増えない。
    /// </summary>
    private async Task<List<EmployeeImportRow>> ValidateAgainstDbAsync(IReadOnlyList<EmployeeImportRow> rows, CancellationToken cancellationToken)
    {
        var codes = rows.Where(r => r.Status != EmployeeImportStatus.Error).Select(r => r.EmployeeCode).ToList();
        var registered = (await dbContext.Employees.AsNoTracking()
            .Where(e => codes.Contains(e.EmployeeCode)).Select(e => e.EmployeeCode).ToListAsync(cancellationToken)).ToHashSet();
        return rows.Select(r => r.Status == EmployeeImportStatus.Error
            ? r
            : r with { Status = registered.Contains(r.EmployeeCode) ? EmployeeImportStatus.Update : EmployeeImportStatus.New }).ToList();
    }

    /// <summary>
    /// エラー以外の行を新規登録・更新する。新規か更新かは実行直前に登録状況を見直して決める
    /// （プレビュー後に他の端末で登録された社員は更新になる）。1回の SaveChanges で保存する。
    /// </summary>
    public async Task<(int Inserted, int Updated)> ImportAsync(IReadOnlyList<EmployeeImportRow> rows, CancellationToken cancellationToken = default)
    {
        var targets = rows.Where(r => r.Status != EmployeeImportStatus.Error).ToList();
        var codes = targets.Select(r => r.EmployeeCode).ToList();
        var existing = await dbContext.Employees.Where(e => codes.Contains(e.EmployeeCode))
            .ToDictionaryAsync(e => e.EmployeeCode, cancellationToken);

        var employeeCode = currentEmployeeContext.EmployeeCode;
        var now = DateTime.Now;
        foreach (var row in targets)
        {
            if (existing.TryGetValue(row.EmployeeCode, out var employee))
            {
                employee.EmployeeName = row.EmployeeName;
                employee.EmployeeNameKana = row.EmployeeNameKana;
                employee.PermissionLevel = row.PermissionLevel!.Value;
                employee.IsDeleted = false;
                employee.UpdatedBy = employeeCode;
                employee.UpdatedAt = now;
                continue;
            }

            dbContext.Employees.Add(new Employee
            {
                EmployeeCode = row.EmployeeCode,
                EmployeeName = row.EmployeeName,
                EmployeeNameKana = row.EmployeeNameKana,
                PermissionLevel = row.PermissionLevel!.Value,
                CreatedBy = employeeCode,
                CreatedAt = now,
                UpdatedBy = employeeCode,
                UpdatedAt = now,
            });
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new EmployeeConcurrencyException("他のユーザーが更新しました。読み込み直してください。", ex);
        }
        finally
        {
            // 失敗した追加・変更を追跡に残すと、再実行時に二重に登録しようとする。
            dbContext.ChangeTracker.Clear();
        }

        logger.LogInformation("社員マスタをExcelから取り込みました。新規={Inserted} 更新={Updated}",
            targets.Count - existing.Count, existing.Count);
        return (targets.Count - existing.Count, existing.Count);
    }
}

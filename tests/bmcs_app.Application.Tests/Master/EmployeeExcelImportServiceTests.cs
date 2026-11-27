using bmcs_app.Application.Master;
using bmcs_app.Domain.Entities;
using bmcs_app.Infrastructure;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace bmcs_app.Application.Tests.Master;

/// <summary>
/// 社員マスタExcel取込のテスト。解析は DB を使わない。
/// 取込は専用コード（__XE*）で登録して finally で物理削除する（SupplierExcelImportServiceTests と同じ方式）。
/// </summary>
public class EmployeeExcelImportServiceTests(DevDatabaseFixture fixture) : IClassFixture<DevDatabaseFixture>
{
    private static readonly string[] Header = ["社員コード", "社員名", "カナ", "権限レベル", "チェック結果"];

    /// <summary>テンプレートの1〜4行目（見出し・必須/任意・型・入力例）。データは5行目から。</summary>
    private static object?[][] WithTemplateTop(params object?[][] data) =>
    [
        [.. Header],
        ["必須", "必須", "任意", "必須"],
        ["型", "型"],
        ["E001", "入力例", "ニュウリョクレイ", "1"],
        .. data,
    ];

    [Fact]
    public void 説明行と入力例を読み飛ばし_5行目から読み_不正な行はエラーにする()
    {
        var result = Parse(WithTemplateTop(
            ["A1", "正常", "セイジョウ", "9"],
            [null, null, null],
            ["", "コード空", null, "1"],
            ["全角コード", "全角", null, "1"],
            ["B1", "重複1", null, "1"],
            ["B1", "重複2", null, "1"],
            ["B2", "", null, "1"],
            ["B3", new string('あ', 41), null, "1"],
            ["B4", "カナ超過", new string('ア', 41), "1"],
            ["B5", "権限空"],
            ["B6", "権限10", null, "10"],
            ["B7", "権限小数", null, "1.5"],
            ["B8", "最小", null, "0"]));

        Assert.Null(result.FileError);
        Assert.Equal(5, result.Rows[0].RowNumber);
        Assert.Equal(
            [EmployeeImportStatus.New, EmployeeImportStatus.Error, EmployeeImportStatus.Error, EmployeeImportStatus.New,
             .. Enumerable.Repeat(EmployeeImportStatus.Error, 7), EmployeeImportStatus.New],
            result.Rows.Select(r => r.Status));
        Assert.Equal(("セイジョウ", (byte?)9), (result.Rows[0].EmployeeNameKana, result.Rows[0].PermissionLevel));
        Assert.Contains("重複", result.Rows[4].Reason);
        Assert.Contains("権限レベル", result.Rows[8].Reason);
        Assert.Equal((null, (byte?)0), (result.Rows[11].EmployeeNameKana, result.Rows[11].PermissionLevel));

        Assert.NotNull(Parse([["社員コード", "社員名"]]).FileError);
    }

    [Fact]
    public async Task 新規登録と上書き更新を行い_無効化済みは有効に戻す()
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BmcsDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<EmployeeExcelImportService>();
        string[] codes = ["__XE_NEW", "__XE_OLD", "__XE_DEL", "__XE_BAD"];

        var now = DateTime.Now;
        dbContext.Employees.AddRange(
            new Employee { EmployeeCode = "__XE_OLD", EmployeeName = "旧名", EmployeeNameKana = "キュウメイ", PermissionLevel = 1, CreatedBy = "TEST", CreatedAt = now, UpdatedBy = "TEST", UpdatedAt = now },
            new Employee { EmployeeCode = "__XE_DEL", EmployeeName = "無効", PermissionLevel = 1, IsDeleted = true, CreatedBy = "TEST", CreatedAt = now, UpdatedBy = "TEST", UpdatedAt = now });
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var path = WriteTempXlsx(WithTemplateTop(
            ["__XE_NEW", "新規", "シンキ", "1"],
            ["__XE_OLD", "新名", null, "9"],
            ["__XE_DEL", "復活", null, "1"],
            ["__XE_BAD", "権限不正", null, "X"]));
        try
        {
            var read = await service.ReadAsync(path);
            Assert.Equal(
                [EmployeeImportStatus.New, EmployeeImportStatus.Update, EmployeeImportStatus.Update, EmployeeImportStatus.Error],
                read.Rows.Select(r => r.Status));

            Assert.Equal((1, 2), await service.ImportAsync(read.Rows));
            dbContext.ChangeTracker.Clear();

            var saved = await dbContext.Employees.AsNoTracking().Where(e => codes.Contains(e.EmployeeCode)).ToDictionaryAsync(e => e.EmployeeCode);
            Assert.Equal(3, saved.Count);
            Assert.Equal(("新規", "シンキ", (byte)1, false), (saved["__XE_NEW"].EmployeeName, saved["__XE_NEW"].EmployeeNameKana, saved["__XE_NEW"].PermissionLevel, saved["__XE_NEW"].IsDeleted));
            // 上書きでは、Excelで空欄のカナは空になる。
            Assert.Equal(("新名", null, (byte)9), (saved["__XE_OLD"].EmployeeName, saved["__XE_OLD"].EmployeeNameKana, saved["__XE_OLD"].PermissionLevel));
            Assert.Equal(("復活", false), (saved["__XE_DEL"].EmployeeName, saved["__XE_DEL"].IsDeleted));
        }
        finally
        {
            File.Delete(path);
            foreach (var code in codes)
            {
                await dbContext.Database.ExecuteSqlAsync($"DELETE FROM dbo.employees WHERE employee_code = {code}");
            }
        }
    }

    private static EmployeeImportReadResult Parse(object?[][] rows)
    {
        var path = WriteTempXlsx(rows);
        try
        {
            using var stream = File.OpenRead(path);
            return EmployeeExcelImportService.Parse(stream);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string WriteTempXlsx(object?[][] rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("社員入力");
        for (var r = 0; r < rows.Length; r++)
        {
            for (var c = 0; c < rows[r].Length; c++)
            {
                sheet.Cell(r + 1, c + 1).Value = XLCellValue.FromObject(rows[r][c]);
            }
        }

        var path = Path.Combine(Path.GetTempPath(), $"employee_import_{Guid.NewGuid():N}.xlsx");
        workbook.SaveAs(path);
        return path;
    }
}

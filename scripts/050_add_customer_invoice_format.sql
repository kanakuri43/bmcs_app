-- =============================================================================
-- 050_add_customer_invoice_format.sql
-- 得意先マスタ（customers）に請求書フォーマット区分を追加する。
--   1＝フォーマットA（前回請求額・ご入金額を含む残高を印字する。従来の請求書）
--   2＝フォーマットB（残高を印字せず、今回の売上・消費税だけを印字する）
-- 印字の違いだけで、請求データ（billings）は区分によらず残高を持つ。既存行は 1（従来どおり）。
--
-- 対象: bmcs_db（172.16.3.171）
-- 参照: docs/database-schema.md 2.1節・docs/report-spec.md 2-2節
-- 適用: sqlcmd -S <サーバ> -U <ユーザー> -d bmcs_db -C -I -i scripts\050_add_customer_invoice_format.sql
-- =============================================================================

USE bmcs_db;
GO

SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'dbo.customers', N'invoice_format') IS NULL
BEGIN
    ALTER TABLE dbo.customers ADD invoice_format tinyint NOT NULL
        CONSTRAINT DF_customers_invoice_format DEFAULT (1);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_customers_invoice_format')
BEGIN
    ALTER TABLE dbo.customers WITH CHECK
        ADD CONSTRAINT CK_customers_invoice_format CHECK (invoice_format IN (1, 2));
END
GO

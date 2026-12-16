-- =============================================================================
-- 052_add_tax_unit_slip_per_transaction.sql
-- 都度得意先の税区分に「伝票単位（都度）」（tax_unit=4、外税・伝票ごとに税額を確定）を追加する。
--
-- 対象の CHECK 制約を作り直す（customers／sales／monthly_closings）。
-- billings／receipts／receipt_allocations は tax_unit=4 を許可しないまま（締め側のテーブルへの混入を防ぐ）。
-- CK_customers_billing_customer_tax_unit（都度得意先は請求集約元になれない）は tax_unit IN (1,2) 判定のため変更不要。
-- 仕様は docs/database-schema.md 1章・2.1節・2.9節、判断理由は docs/decisions.md「税・端数」節。
--
-- 1トランザクションで実行し、再実行しても同じ状態になる（DROP してから ADD する）。
-- 適用: sqlcmd -S <サーバ> -U <ユーザー> -d <DB名> -C -I -b -i scripts\052_add_tax_unit_slip_per_transaction.sql
-- =============================================================================

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

-- customers
ALTER TABLE dbo.customers DROP CONSTRAINT IF EXISTS CK_customers_tax_unit;
ALTER TABLE dbo.customers ADD CONSTRAINT CK_customers_tax_unit
    CHECK (tax_unit IN (1, 2, 3, 4));

ALTER TABLE dbo.customers DROP CONSTRAINT IF EXISTS CK_customers_tax_unit_closing_day;
ALTER TABLE dbo.customers ADD CONSTRAINT CK_customers_tax_unit_closing_day
    CHECK ((tax_unit IN (3, 4) AND closing_day = 0)
        OR (tax_unit IN (1, 2) AND (closing_day BETWEEN 1 AND 31 OR closing_day = 99)));

-- sales
ALTER TABLE dbo.sales DROP CONSTRAINT IF EXISTS CK_sales_tax_unit;
ALTER TABLE dbo.sales ADD CONSTRAINT CK_sales_tax_unit
    CHECK (tax_unit IN (1, 2, 3, 4));

ALTER TABLE dbo.sales DROP CONSTRAINT IF EXISTS CK_sales_tax_amount_by_tax_unit;
ALTER TABLE dbo.sales ADD CONSTRAINT CK_sales_tax_amount_by_tax_unit
    CHECK ((tax_unit = 1 AND slip_tax_amount IS NULL AND tax_amount IS NULL)
        OR (tax_unit IN (2, 4) AND slip_tax_amount IS NOT NULL AND tax_amount IS NULL)
        OR (tax_unit = 3 AND slip_tax_amount IS NULL AND tax_amount IS NOT NULL));

-- monthly_closings
ALTER TABLE dbo.monthly_closings DROP CONSTRAINT IF EXISTS CK_monthly_closings_tax_unit;
ALTER TABLE dbo.monthly_closings ADD CONSTRAINT CK_monthly_closings_tax_unit
    CHECK (tax_unit IN (1, 2, 3, 4));

COMMIT TRANSACTION;
GO

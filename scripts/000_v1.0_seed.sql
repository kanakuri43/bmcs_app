-- =============================================================================
-- 000_v1.0_seed.sql
-- v1.0 時点の初期データ（採番系列・税率・入金方法・メニュー構成）を投入する。
--
-- 新規環境の構築専用。000_v1.0_schema.sql の直後に1回だけ適用する。
-- 本番・開発DBには適用しない（初期データは投入済みで、主キーの重複で失敗する。
-- メニューの表示名・表示順・権限はメニューマスタ管理画面で変更されている場合がある）。
-- 社員・自社情報・銀行口座は投入しない（画面で登録する）。
--
-- 適用: sqlcmd -S <サーバ> -U <ユーザー> -d <DB名> -C -I -b -i scripts\000_v1.0_seed.sql
-- =============================================================================

SET XACT_ABORT ON;
BEGIN TRANSACTION;

DECLARE @now datetime2(3) = SYSDATETIME();

-- 伝票番号の採番系列（すべて0から開始）
INSERT INTO dbo.slip_number_sequences (sequence_key, current_value, created_by, created_at, updated_by, updated_at) VALUES
    ('billing', 0, 'SYSTEM', @now, 'SYSTEM', @now),
    ('detail_invoice', 0, 'SYSTEM', @now, 'SYSTEM', @now),
    ('detail_receipt', 0, 'SYSTEM', @now, 'SYSTEM', @now),
    ('order_slip', 0, 'SYSTEM', @now, 'SYSTEM', @now),
    ('receipt_slip', 0, 'SYSTEM', @now, 'SYSTEM', @now),
    ('sales_slip', 0, 'SYSTEM', @now, 'SYSTEM', @now);

-- 消費税率
INSERT INTO dbo.tax_rates (effective_date, standard_tax_rate, reduced_tax_rate, is_deleted, created_by, created_at, updated_by, updated_at) VALUES
    ('2019-10-01', 10.00, 8.00, 0, 'SYSTEM', @now, 'SYSTEM', @now);

-- 入金方法
INSERT INTO dbo.deposit_methods (deposit_method_code, deposit_method_name, requires_bank_account, requires_bill_due_date, display_order, is_deleted, created_by, created_at, updated_by, updated_at) VALUES
    ('CASH', N'現金', 0, 0, 1, 0, 'SYSTEM', @now, 'SYSTEM', @now),
    ('TRANSFER', N'振込', 1, 0, 2, 0, 'SYSTEM', @now, 'SYSTEM', @now),
    ('NOTE', N'手形', 0, 1, 3, 0, 'SYSTEM', @now, 'SYSTEM', @now),
    ('OFFSET', N'相殺', 0, 0, 4, 0, 'SYSTEM', @now, 'SYSTEM', @now);

-- メニュー構成（先に分類の見出し、続けて分類ごとの項目）
INSERT INTO dbo.menus (menu_code, parent_menu_code, menu_name, display_order, required_permission_level, screen_key, is_deleted, created_by, created_at, updated_by, updated_at, is_default_expanded) VALUES
    ('MNU_ORDER_SALES', NULL, N'受注・売上', 1, NULL, NULL, 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_BILLING', NULL, N'請求', 2, NULL, NULL, 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_RECEIPT', NULL, N'入金', 3, NULL, NULL, 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_LEDGER', NULL, N'元帳', 4, NULL, NULL, 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_MONTHLY', NULL, N'月次', 5, NULL, NULL, 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_ANALYSIS', NULL, N'分析', 6, NULL, NULL, 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_MASTER', NULL, N'マスタ管理', 7, NULL, NULL, 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_SYSTEM', NULL, N'システム管理', 8, NULL, NULL, 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_SALES_ANALYSIS', 'MNU_ANALYSIS', N'売上・粗利分析', 1, 1, 'sales_analysis', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_BILLING_CLOSE', 'MNU_BILLING', N'請求締め処理', 1, 1, 'billing_closing', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_BILLING_RELEASE', 'MNU_BILLING', N'締め解除処理', 2, 9, 'billing_release', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_DETAIL_INVOICE', 'MNU_BILLING', N'明細請求書発行', 3, 1, 'detail_invoice_issue', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_CUSTOMER_LEDGER', 'MNU_LEDGER', N'得意先元帳', 1, 1, 'customer_ledger', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_CUSTOMER_MASTER', 'MNU_MASTER', N'得意先マスタ', 1, 1, 'customer_master', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_PRODUCT_MASTER', 'MNU_MASTER', N'商品マスタ', 2, 1, 'product_master', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_EMPLOYEE_MASTER', 'MNU_MASTER', N'社員マスタ', 3, 9, 'employee_master', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_BANK_MASTER', 'MNU_MASTER', N'銀行マスタ', 5, 1, 'bank_account_master', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_DEPOSIT_METHOD', 'MNU_MASTER', N'入金方法マスタ', 6, 1, 'deposit_method_master', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_COPIER_MACHINE', 'MNU_MASTER', N'コピー機マスタ', 9, 1, 'copier_machine_master', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_CUST_PROD_PRICE', 'MNU_MASTER', N'得意先／商品／単価・掛率マスタ', 11, 1, 'customer_product_price_master', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_SUPPLIER_MASTER', 'MNU_MASTER', N'仕入先マスタ', 12, 1, 'supplier_master', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_SUPPLIER_COST', 'MNU_MASTER', N'仕入先／商品／原価マスタ', 13, 1, 'product_supplier_cost_master', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_MONTHLY_CLOSE', 'MNU_MONTHLY', N'月次締め処理', 1, 1, 'monthly_closing', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_MONTHLY_RELEASE', 'MNU_MONTHLY', N'月次締め解除処理', 2, 9, 'monthly_release', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_ORDER_ENTRY', 'MNU_ORDER_SALES', N'受注入力', 1, 1, 'order_entry', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_SALES_ENTRY', 'MNU_ORDER_SALES', N'売上入力', 2, 1, 'sales_entry', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_COPIER_IMPORT', 'MNU_ORDER_SALES', N'コピー機売上CSV取込', 3, 1, 'copier_csv_import', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_DN_BULK_ISSUE', 'MNU_ORDER_SALES', N'納品書一括発行', 4, 1, 'delivery_note_bulk_issue', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_RECEIPT_ENTRY', 'MNU_RECEIPT', N'入金入力', 1, 1, 'receipt_entry', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_DETAIL_RECEIPT', 'MNU_RECEIPT', N'明細入金', 2, 1, 'detail_receipt_entry', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_PRINTER_SETTING', 'MNU_SYSTEM', N'プリンタ設定', 1, 1, 'printer_settings', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_MENU_MASTER', 'MNU_SYSTEM', N'メニューマスタ管理', 2, 9, 'menu_master', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_QUERY_RUNNER', 'MNU_SYSTEM', N'クエリ実行', 3, 9, 'query_runner', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_COMPANY_INFO', 'MNU_SYSTEM', N'自社情報', 4, 9, 'company_info_settings', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_TAX_RATE', 'MNU_SYSTEM', N'消費税率マスタ管理', 5, 9, 'tax_rate_master', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_PRODUCT_IMPORT', 'MNU_SYSTEM', N'商品マスタExcel取込', 6, 8, 'product_excel_import', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_CUSTOMER_IMPORT', 'MNU_SYSTEM', N'得意先マスタExcel取込', 7, 8, 'customer_excel_import', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_COPIER_XLSX', 'MNU_SYSTEM', N'コピー機マスタExcel取込', 8, 9, 'copier_excel_import', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_PRICE_IMPORT', 'MNU_SYSTEM', N'得意先／商品／単価・掛率マスタExcel取込', 9, 9, 'customer_product_price_excel_import', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_SUPPLIER_XLSX', 'MNU_SYSTEM', N'仕入先マスタExcel取込', 10, 9, 'supplier_excel_import', 0, 'SEED', @now, 'SEED', @now, 1),
    ('MNU_EMPLOYEE_XLSX', 'MNU_SYSTEM', N'社員マスタExcel取込', 11, 9, 'employee_excel_import', 0, 'SEED', @now, 'SEED', @now, 1);

COMMIT TRANSACTION;

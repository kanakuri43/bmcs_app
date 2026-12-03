-- =============================================================================
-- 000_v1.0_schema.sql
-- v1.0 時点のスキーマ（全テーブル・制約・インデックス）を空のDBに作成する。
--
-- 新規環境の構築専用。空のDBに1回だけ適用し、続けて 000_v1.0_seed.sql を適用する。
-- 本番・開発DBは v1.0 時点でこの状態にあるため適用しない（以降の変更は 052 以降の連番SQL）。
-- テーブル・カラムの意味は docs/database-schema.md を正とする。
--
-- 適用: sqlcmd -S <サーバ> -U <ユーザー> -d <DB名> -C -I -b -i scripts\000_v1.0_schema.sql
--   -I（QUOTED_IDENTIFIER ON）はフィルタ付き一意インデックスの作成に必須。
-- =============================================================================

SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM sys.tables WHERE is_ms_shipped = 0)
    THROW 50000, N'テーブルが既に存在します。000_v1.0_schema.sql は空のDBにだけ適用してください。', 1;
GO

BEGIN TRANSACTION;

-- bank_accounts（銀行口座マスタ）
CREATE TABLE dbo.bank_accounts (
    bank_account_code varchar(10) NOT NULL,
    bank_name nvarchar(40) NOT NULL,
    branch_name nvarchar(40) NOT NULL,
    account_type tinyint NOT NULL CONSTRAINT CK_bank_accounts_type CHECK ([account_type]=(2) OR [account_type]=(1)),
    account_number varchar(10) NOT NULL,
    account_holder_name nvarchar(60) NOT NULL,
    display_order smallint NOT NULL,
    is_deleted bit NOT NULL CONSTRAINT DF_bank_accounts_is_deleted DEFAULT ((0)),
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    row_version rowversion NOT NULL,
    CONSTRAINT PK_bank_accounts PRIMARY KEY CLUSTERED ([bank_account_code])
);

-- company_infos（自社情報マスタ）
CREATE TABLE dbo.company_infos (
    company_info_id tinyint NOT NULL CONSTRAINT CK_company_infos_single_row CHECK ([company_info_id]=(1)),
    company_name nvarchar(60) NOT NULL,
    invoice_registration_number varchar(14) NOT NULL,
    postal_code varchar(8) NULL,
    address1 nvarchar(100) NULL,
    address2 nvarchar(100) NULL,
    phone_number varchar(20) NULL,
    fax_number varchar(20) NULL,
    representative_name nvarchar(40) NULL,
    is_deleted bit NOT NULL CONSTRAINT DF_company_infos_is_deleted DEFAULT ((0)),
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    row_version rowversion NOT NULL,
    established_date date NULL,
    CONSTRAINT PK_company_infos PRIMARY KEY CLUSTERED ([company_info_id])
);

-- deposit_methods（入金方法マスタ）
CREATE TABLE dbo.deposit_methods (
    deposit_method_code varchar(10) NOT NULL,
    deposit_method_name nvarchar(20) NOT NULL,
    requires_bank_account bit NOT NULL,
    requires_bill_due_date bit NOT NULL,
    display_order smallint NOT NULL,
    is_deleted bit NOT NULL CONSTRAINT DF_deposit_methods_is_deleted DEFAULT ((0)),
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    row_version rowversion NOT NULL,
    CONSTRAINT PK_deposit_methods PRIMARY KEY CLUSTERED ([deposit_method_code]),
    CONSTRAINT CK_deposit_methods_requires CHECK (NOT ([requires_bank_account]=(1) AND [requires_bill_due_date]=(1)))
);

-- employees（社員マスタ）
CREATE TABLE dbo.employees (
    employee_code varchar(10) NOT NULL,
    employee_name nvarchar(40) NOT NULL,
    employee_name_kana nvarchar(40) NULL,
    permission_level tinyint NOT NULL,
    is_deleted bit NOT NULL CONSTRAINT DF_employees_is_deleted DEFAULT ((0)),
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    row_version rowversion NOT NULL,
    CONSTRAINT PK_employees PRIMARY KEY CLUSTERED ([employee_code])
);

-- menus（メニュー構成マスタ）
CREATE TABLE dbo.menus (
    menu_code varchar(20) NOT NULL,
    parent_menu_code varchar(20) NULL,
    menu_name nvarchar(40) NOT NULL,
    display_order smallint NOT NULL,
    required_permission_level tinyint NULL,
    screen_key varchar(40) NULL,
    is_deleted bit NOT NULL CONSTRAINT DF_menus_is_deleted DEFAULT ((0)),
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    row_version rowversion NOT NULL,
    is_default_expanded bit NOT NULL CONSTRAINT DF_menus_is_default_expanded DEFAULT ((1)),
    CONSTRAINT PK_menus PRIMARY KEY CLUSTERED ([menu_code]),
    CONSTRAINT CK_menus_leaf CHECK ([screen_key] IS NULL AND [required_permission_level] IS NULL OR [screen_key] IS NOT NULL AND [required_permission_level] IS NOT NULL)
);

-- slip_number_sequences（採番）
CREATE TABLE dbo.slip_number_sequences (
    sequence_key varchar(30) NOT NULL,
    current_value bigint NOT NULL,
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    CONSTRAINT PK_slip_number_sequences PRIMARY KEY CLUSTERED ([sequence_key])
);

-- suppliers（仕入先マスタ）
CREATE TABLE dbo.suppliers (
    supplier_code varchar(10) NOT NULL,
    supplier_name nvarchar(60) NOT NULL,
    supplier_name_kana nvarchar(60) NULL,
    postal_code varchar(8) NULL,
    address1 nvarchar(100) NULL,
    address2 nvarchar(100) NULL,
    phone_number varchar(20) NULL,
    fax_number varchar(20) NULL,
    contact_person_name nvarchar(40) NULL,
    remarks nvarchar(100) NULL,
    is_deleted bit NOT NULL CONSTRAINT DF_suppliers_is_deleted DEFAULT ((0)),
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    row_version rowversion NOT NULL,
    CONSTRAINT PK_suppliers PRIMARY KEY CLUSTERED ([supplier_code])
);

-- tax_rates（税率マスタ）
CREATE TABLE dbo.tax_rates (
    effective_date date NOT NULL,
    standard_tax_rate decimal(5, 2) NOT NULL,
    reduced_tax_rate decimal(5, 2) NOT NULL,
    is_deleted bit NOT NULL CONSTRAINT DF_tax_rates_is_deleted DEFAULT ((0)),
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    row_version rowversion NOT NULL,
    CONSTRAINT PK_tax_rates PRIMARY KEY CLUSTERED ([effective_date])
);

-- customers（得意先マスタ）
CREATE TABLE dbo.customers (
    customer_code varchar(10) NOT NULL,
    customer_name nvarchar(60) NOT NULL,
    customer_name_kana nvarchar(60) NULL,
    postal_code varchar(8) NULL,
    address1 nvarchar(100) NULL,
    address2 nvarchar(100) NULL,
    phone_number varchar(20) NULL,
    fax_number varchar(20) NULL,
    contact_person_name nvarchar(40) NULL,
    sales_employee_code varchar(10) NULL,
    closing_day tinyint NOT NULL CONSTRAINT CK_customers_closing_day CHECK ([closing_day]>=(0) AND [closing_day]<=(31) OR [closing_day]=(99)),
    tax_unit tinyint NOT NULL CONSTRAINT CK_customers_tax_unit CHECK ([tax_unit]=(3) OR [tax_unit]=(2) OR [tax_unit]=(1)),
    rounding_type tinyint NOT NULL CONSTRAINT CK_customers_rounding_type CHECK ([rounding_type]=(3) OR [rounding_type]=(2) OR [rounding_type]=(1)),
    print_representative_flag bit NOT NULL,
    is_deleted bit NOT NULL CONSTRAINT DF_customers_is_deleted DEFAULT ((0)),
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    row_version rowversion NOT NULL,
    billing_customer_code varchar(10) NOT NULL,
    is_billing_root AS (case when [billing_customer_code]=[customer_code] then CONVERT([bit],(1)) else CONVERT([bit],(0)) end) PERSISTED,
    billing_parent_root_flag AS (CONVERT([bit],(1))) PERSISTED,
    bank_account_code1 varchar(10) NULL,
    bank_account_code2 varchar(10) NULL,
    invoice_format tinyint NOT NULL CONSTRAINT DF_customers_invoice_format DEFAULT ((1)) CONSTRAINT CK_customers_invoice_format CHECK ([invoice_format]=(2) OR [invoice_format]=(1)),
    CONSTRAINT PK_customers PRIMARY KEY CLUSTERED ([customer_code]),
    CONSTRAINT UQ_customers_billing_root_key UNIQUE NONCLUSTERED ([customer_code],[is_billing_root],[closing_day],[tax_unit],[rounding_type]),
    CONSTRAINT UQ_customers_code_tax_unit UNIQUE NONCLUSTERED ([customer_code],[tax_unit]),
    CONSTRAINT CK_customers_bank_account_distinct CHECK ([bank_account_code1] IS NULL OR [bank_account_code2] IS NULL OR [bank_account_code1]<>[bank_account_code2]),
    CONSTRAINT CK_customers_billing_customer_tax_unit CHECK ([billing_customer_code]=[customer_code] OR ([tax_unit]=(2) OR [tax_unit]=(1))),
    CONSTRAINT CK_customers_tax_unit_closing_day CHECK ([tax_unit]=(3) AND [closing_day]=(0) OR ([tax_unit]=(2) OR [tax_unit]=(1)) AND ([closing_day]>=(1) AND [closing_day]<=(31) OR [closing_day]=(99)))
);
CREATE NONCLUSTERED INDEX IX_customers_billing_customer_code ON dbo.customers ([billing_customer_code]) INCLUDE ([customer_code]);

-- products（商品マスタ）
CREATE TABLE dbo.products (
    product_code varchar(20) NOT NULL,
    product_name nvarchar(200) NOT NULL,
    product_name_kana nvarchar(200) NULL,
    specification nvarchar(60) NULL,
    unit_name nvarchar(10) NULL,
    standard_cost_price decimal(15, 4) NOT NULL,
    tax_category tinyint NOT NULL CONSTRAINT CK_products_tax_category CHECK ([tax_category]=(3) OR [tax_category]=(2) OR [tax_category]=(1)),
    is_deleted bit NOT NULL CONSTRAINT DF_products_is_deleted DEFAULT ((0)),
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    row_version rowversion NOT NULL,
    standard_unit_price_excl_tax decimal(15, 4) NOT NULL,
    standard_unit_price_incl_tax decimal(15, 4) NOT NULL,
    jan_code varchar(13) NULL,
    catalog_price decimal(15, 4) NOT NULL CONSTRAINT DF_products_catalog_price DEFAULT ((0)),
    main_supplier_code varchar(10) NULL,
    CONSTRAINT PK_products PRIMARY KEY CLUSTERED ([product_code])
);

-- billings（請求データ）
CREATE TABLE dbo.billings (
    billing_number varchar(20) NOT NULL,
    customer_code varchar(10) NOT NULL,
    tax_unit tinyint NOT NULL CONSTRAINT CK_billings_tax_unit CHECK ([tax_unit]=(2) OR [tax_unit]=(1)),
    customer_name nvarchar(60) NOT NULL,
    billing_date date NOT NULL,
    closing_year_month char(6) NOT NULL,
    previous_balance decimal(15, 2) NOT NULL,
    receipt_amount decimal(15, 2) NOT NULL,
    sales_amount decimal(15, 2) NOT NULL,
    tax_amount decimal(15, 2) NOT NULL,
    current_billing_amount decimal(15, 2) NOT NULL,
    standard_rate_taxable_amount decimal(15, 2) NOT NULL,
    standard_rate_tax_amount decimal(15, 2) NOT NULL,
    reduced_rate_taxable_amount decimal(15, 2) NOT NULL,
    reduced_rate_tax_amount decimal(15, 2) NOT NULL,
    tax_exempt_amount decimal(15, 2) NOT NULL,
    billing_status tinyint NOT NULL CONSTRAINT CK_billings_status CHECK ([billing_status]=(2) OR [billing_status]=(1)),
    confirmed_at datetime2(3) NOT NULL,
    confirmed_by varchar(10) NOT NULL,
    released_at datetime2(3) NULL,
    released_by varchar(10) NULL,
    is_deleted bit NOT NULL CONSTRAINT DF_billings_is_deleted DEFAULT ((0)),
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    row_version rowversion NOT NULL,
    CONSTRAINT PK_billings PRIMARY KEY CLUSTERED ([billing_number]),
    CONSTRAINT UQ_billings_number_tax_unit UNIQUE NONCLUSTERED ([billing_number],[tax_unit])
);
CREATE NONCLUSTERED INDEX IX_billings_closing_year_month ON dbo.billings ([closing_year_month]);
CREATE NONCLUSTERED INDEX IX_billings_customer_code_closing_year_month ON dbo.billings ([customer_code],[closing_year_month]);
CREATE UNIQUE NONCLUSTERED INDEX UQ_billings_customer_closing_ym_confirmed ON dbo.billings ([customer_code],[closing_year_month]) WHERE ([billing_status]=(1) AND [is_deleted]=(0));

-- copier_machines（コピー機マスタ）
CREATE TABLE dbo.copier_machines (
    machine_no varchar(20) NOT NULL,
    customer_code varchar(10) NOT NULL,
    remarks nvarchar(100) NULL,
    is_deleted bit NOT NULL CONSTRAINT DF_copier_machines_is_deleted DEFAULT ((0)),
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    row_version rowversion NOT NULL,
    CONSTRAINT PK_copier_machines PRIMARY KEY CLUSTERED ([machine_no])
);

-- customer_product_prices（得意先／商品／単価マスタ）
CREATE TABLE dbo.customer_product_prices (
    customer_code varchar(10) NOT NULL,
    product_code varchar(20) NOT NULL,
    unit_price decimal(15, 4) NOT NULL,
    is_deleted bit NOT NULL CONSTRAINT DF_customer_product_prices_is_deleted DEFAULT ((0)),
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    row_version rowversion NOT NULL,
    CONSTRAINT PK_customer_product_prices PRIMARY KEY CLUSTERED ([customer_code],[product_code])
);

-- customer_product_rates（得意先／商品／定価掛率マスタ）
CREATE TABLE dbo.customer_product_rates (
    customer_code varchar(10) NOT NULL,
    product_code varchar(20) NOT NULL,
    catalog_price_rate int NOT NULL CONSTRAINT CK_customer_product_rates_rate CHECK ([catalog_price_rate]>=(0) AND [catalog_price_rate]<=(100)),
    is_deleted bit NOT NULL CONSTRAINT DF_customer_product_rates_is_deleted DEFAULT ((0)),
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    row_version rowversion NOT NULL,
    CONSTRAINT PK_customer_product_rates PRIMARY KEY CLUSTERED ([customer_code],[product_code])
);

-- detail_invoices（明細請求書）
CREATE TABLE dbo.detail_invoices (
    detail_invoice_number varchar(20) NOT NULL,
    customer_code varchar(10) NOT NULL,
    customer_name nvarchar(60) NOT NULL,
    addressee_name nvarchar(60) NOT NULL,
    issue_date date NOT NULL,
    sales_amount decimal(15, 2) NOT NULL,
    tax_amount decimal(15, 2) NOT NULL,
    total_amount decimal(15, 2) NOT NULL,
    standard_rate_taxable_amount decimal(15, 2) NOT NULL,
    standard_rate_tax_amount decimal(15, 2) NOT NULL,
    reduced_rate_taxable_amount decimal(15, 2) NOT NULL,
    reduced_rate_tax_amount decimal(15, 2) NOT NULL,
    tax_exempt_amount decimal(15, 2) NOT NULL,
    invoice_status tinyint NOT NULL CONSTRAINT CK_detail_invoices_status CHECK ([invoice_status]=(2) OR [invoice_status]=(1)),
    issued_at datetime2(3) NOT NULL,
    issued_by varchar(10) NOT NULL,
    cancelled_at datetime2(3) NULL,
    cancelled_by varchar(10) NULL,
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    row_version rowversion NOT NULL,
    is_deleted bit NOT NULL CONSTRAINT DF_detail_invoices_is_deleted DEFAULT ((0)),
    CONSTRAINT PK_detail_invoices PRIMARY KEY CLUSTERED ([detail_invoice_number])
);

-- monthly_closings（月次締め）
CREATE TABLE dbo.monthly_closings (
    closing_date date NOT NULL,
    customer_code varchar(10) NOT NULL,
    tax_unit tinyint NOT NULL CONSTRAINT CK_monthly_closings_tax_unit CHECK ([tax_unit]=(3) OR [tax_unit]=(2) OR [tax_unit]=(1)),
    customer_name nvarchar(60) NOT NULL,
    previous_balance decimal(15, 2) NOT NULL,
    sales_amount decimal(15, 2) NOT NULL,
    receipt_amount decimal(15, 2) NOT NULL,
    tax_amount decimal(15, 2) NOT NULL,
    closing_balance decimal(15, 2) NOT NULL,
    standard_rate_taxable_amount decimal(15, 2) NOT NULL,
    standard_rate_tax_amount decimal(15, 2) NOT NULL,
    reduced_rate_taxable_amount decimal(15, 2) NOT NULL,
    reduced_rate_tax_amount decimal(15, 2) NOT NULL,
    tax_exempt_amount decimal(15, 2) NOT NULL,
    closing_status tinyint NOT NULL CONSTRAINT CK_monthly_closings_status CHECK ([closing_status]=(2) OR [closing_status]=(1)),
    confirmed_at datetime2(3) NOT NULL,
    confirmed_by varchar(10) NOT NULL,
    released_at datetime2(3) NULL,
    released_by varchar(10) NULL,
    is_deleted bit NOT NULL CONSTRAINT DF_monthly_closings_is_deleted DEFAULT ((0)),
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    row_version rowversion NOT NULL,
    CONSTRAINT PK_monthly_closings PRIMARY KEY CLUSTERED ([closing_date],[customer_code])
);

-- orders（受注）
CREATE TABLE dbo.orders (
    order_slip_number varchar(20) NOT NULL,
    line_number smallint NOT NULL,
    order_date date NOT NULL,
    customer_code varchar(10) NOT NULL,
    customer_name nvarchar(60) NOT NULL,
    sub_customer_id varchar(20) NULL,
    product_code varchar(20) NOT NULL,
    product_name nvarchar(200) NOT NULL,
    specification nvarchar(60) NULL,
    unit_name nvarchar(10) NULL,
    order_quantity decimal(13, 3) NOT NULL,
    unit_price decimal(15, 4) NOT NULL,
    amount decimal(15, 2) NOT NULL,
    cost_price decimal(15, 4) NOT NULL,
    tax_category tinyint NOT NULL CONSTRAINT CK_orders_tax_category CHECK ([tax_category]=(3) OR [tax_category]=(2) OR [tax_category]=(1)),
    tax_rate decimal(5, 2) NOT NULL,
    allocated_quantity decimal(13, 3) NOT NULL,
    order_status tinyint NOT NULL CONSTRAINT CK_orders_order_status CHECK ([order_status]=(4) OR [order_status]=(3) OR [order_status]=(2) OR [order_status]=(1)),
    sales_confirmed_quantity decimal(13, 3) NOT NULL,
    is_deleted bit NOT NULL CONSTRAINT DF_orders_is_deleted DEFAULT ((0)),
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    row_version rowversion NOT NULL,
    slip_remarks nvarchar(200) NULL,
    line_remarks nvarchar(100) NULL,
    internal_remarks nvarchar(200) NULL,
    employee_code varchar(10) NULL,
    supplier_code varchar(10) NULL,
    CONSTRAINT PK_orders PRIMARY KEY CLUSTERED ([order_slip_number],[line_number])
);

-- product_supplier_costs（仕入先／商品／原価マスタ）
CREATE TABLE dbo.product_supplier_costs (
    product_code varchar(20) NOT NULL,
    supplier_code varchar(10) NOT NULL,
    cost_price decimal(15, 4) NOT NULL CONSTRAINT CK_product_supplier_costs_cost CHECK ([cost_price]>=(0)),
    is_deleted bit NOT NULL CONSTRAINT DF_product_supplier_costs_is_deleted DEFAULT ((0)),
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    row_version rowversion NOT NULL,
    CONSTRAINT PK_product_supplier_costs PRIMARY KEY CLUSTERED ([product_code],[supplier_code])
);

-- receipts（締め入金）
CREATE TABLE dbo.receipts (
    receipt_slip_number varchar(20) NOT NULL,
    line_number smallint NOT NULL,
    receipt_date date NOT NULL,
    customer_code varchar(10) NOT NULL,
    tax_unit tinyint NOT NULL CONSTRAINT CK_receipts_tax_unit CHECK ([tax_unit]=(2) OR [tax_unit]=(1)),
    customer_name nvarchar(60) NOT NULL,
    bank_account_code varchar(10) NULL,
    allocation_status tinyint NOT NULL CONSTRAINT CK_receipts_allocation_status CHECK ([allocation_status]=(3) OR [allocation_status]=(2) OR [allocation_status]=(1)),
    is_deleted bit NOT NULL CONSTRAINT DF_receipts_is_deleted DEFAULT ((0)),
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    row_version rowversion NOT NULL,
    slip_remarks nvarchar(200) NULL,
    line_remarks nvarchar(100) NULL,
    amount decimal(15, 2) NOT NULL,
    bill_due_date date NULL,
    deposit_method_code varchar(10) NOT NULL,
    CONSTRAINT PK_receipts PRIMARY KEY CLUSTERED ([receipt_slip_number],[line_number]),
    CONSTRAINT CK_receipts_bank_account_bill_due_date_exclusive CHECK ([bank_account_code] IS NULL OR [bill_due_date] IS NULL)
);
CREATE NONCLUSTERED INDEX IX_receipts_customer_code_receipt_date ON dbo.receipts ([customer_code],[receipt_date]);

-- copier_import_histories（コピー機売上取込履歴）
CREATE TABLE dbo.copier_import_histories (
    machine_no varchar(20) NOT NULL,
    closing_date date NOT NULL,
    sales_slip_number varchar(20) NOT NULL,
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    CONSTRAINT PK_copier_import_histories PRIMARY KEY CLUSTERED ([machine_no],[closing_date])
);

-- receipt_allocations（締め入金の充当）
CREATE TABLE dbo.receipt_allocations (
    receipt_slip_number varchar(20) NOT NULL,
    line_number smallint NOT NULL,
    customer_code varchar(10) NOT NULL,
    tax_unit tinyint NOT NULL CONSTRAINT CK_receipt_allocations_tax_unit CHECK ([tax_unit]=(2) OR [tax_unit]=(1)),
    billing_number varchar(20) NULL,
    allocated_amount decimal(15, 2) NOT NULL,
    fee_adjustment_amount decimal(15, 2) NOT NULL,
    is_deleted bit NOT NULL CONSTRAINT DF_receipt_allocations_is_deleted DEFAULT ((0)),
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    row_version rowversion NOT NULL,
    CONSTRAINT PK_receipt_allocations PRIMARY KEY CLUSTERED ([receipt_slip_number],[line_number])
);
CREATE NONCLUSTERED INDEX IX_receipt_allocations_billing_number ON dbo.receipt_allocations ([billing_number]);
CREATE NONCLUSTERED INDEX IX_receipt_allocations_customer_code ON dbo.receipt_allocations ([customer_code]);

-- sales（売上）
CREATE TABLE dbo.sales (
    sales_slip_number varchar(20) NOT NULL,
    line_number smallint NOT NULL,
    slip_date date NOT NULL,
    customer_code varchar(10) NOT NULL,
    tax_unit tinyint NOT NULL CONSTRAINT CK_sales_tax_unit CHECK ([tax_unit]=(3) OR [tax_unit]=(2) OR [tax_unit]=(1)),
    customer_name nvarchar(60) NOT NULL,
    slip_type tinyint NOT NULL CONSTRAINT CK_sales_slip_type CHECK ([slip_type]=(3) OR [slip_type]=(2) OR [slip_type]=(1)),
    product_code varchar(20) NOT NULL,
    product_name nvarchar(200) NOT NULL,
    specification nvarchar(60) NULL,
    unit_name nvarchar(10) NULL,
    quantity decimal(13, 3) NOT NULL,
    unit_price decimal(15, 4) NOT NULL,
    amount decimal(15, 2) NOT NULL,
    cost_price decimal(15, 4) NOT NULL,
    tax_category tinyint NOT NULL CONSTRAINT CK_sales_tax_category CHECK ([tax_category]=(3) OR [tax_category]=(2) OR [tax_category]=(1)),
    tax_rate decimal(5, 2) NOT NULL,
    slip_tax_amount decimal(15, 2) NULL,
    tax_amount decimal(15, 2) NULL,
    delivery_note_issued_at datetime2(3) NULL,
    delivery_note_issue_count smallint NOT NULL,
    billing_status tinyint NOT NULL CONSTRAINT CK_sales_billing_status CHECK ([billing_status]=(2) OR [billing_status]=(1)),
    settlement_status tinyint NOT NULL CONSTRAINT CK_sales_settlement_status CHECK ([settlement_status]=(3) OR [settlement_status]=(2) OR [settlement_status]=(1)),
    settled_amount decimal(15, 2) NOT NULL,
    order_slip_number varchar(20) NULL,
    order_line_number smallint NULL,
    billing_number varchar(20) NULL,
    is_deleted bit NOT NULL CONSTRAINT DF_sales_is_deleted DEFAULT ((0)),
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    row_version rowversion NOT NULL,
    slip_remarks nvarchar(200) NULL,
    line_remarks nvarchar(100) NULL,
    internal_remarks nvarchar(200) NULL,
    employee_code varchar(10) NULL,
    supplier_code varchar(10) NULL,
    CONSTRAINT PK_sales PRIMARY KEY CLUSTERED ([sales_slip_number],[line_number]),
    CONSTRAINT CK_sales_billing_number_by_tax_unit CHECK ([billing_number] IS NULL OR ([tax_unit]=(2) OR [tax_unit]=(1))),
    CONSTRAINT CK_sales_tax_amount_by_tax_unit CHECK ([tax_unit]=(1) AND [slip_tax_amount] IS NULL AND [tax_amount] IS NULL OR [tax_unit]=(2) AND [slip_tax_amount] IS NOT NULL AND [tax_amount] IS NULL OR [tax_unit]=(3) AND [slip_tax_amount] IS NULL AND [tax_amount] IS NOT NULL)
);
CREATE NONCLUSTERED INDEX IX_sales_billing_number ON dbo.sales ([billing_number]);
CREATE NONCLUSTERED INDEX IX_sales_customer_code_slip_date ON dbo.sales ([customer_code],[slip_date]);
CREATE NONCLUSTERED INDEX IX_sales_delivery_note_issued_at ON dbo.sales ([delivery_note_issued_at],[slip_date]);
CREATE NONCLUSTERED INDEX IX_sales_supplier_code ON dbo.sales ([supplier_code]);

-- detail_invoice_sales_lines（明細請求書と売上明細行の連携）
CREATE TABLE dbo.detail_invoice_sales_lines (
    detail_invoice_number varchar(20) NOT NULL,
    sales_slip_number varchar(20) NOT NULL,
    sales_line_number smallint NOT NULL,
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    CONSTRAINT PK_detail_invoice_sales_lines PRIMARY KEY CLUSTERED ([detail_invoice_number],[sales_slip_number],[sales_line_number]),
    CONSTRAINT UQ_detail_invoice_sales_lines_sales_line UNIQUE NONCLUSTERED ([sales_slip_number],[sales_line_number])
);

-- detail_receipts（明細入金）
CREATE TABLE dbo.detail_receipts (
    detail_receipt_number varchar(20) NOT NULL,
    line_number smallint NOT NULL,
    receipt_date date NOT NULL,
    customer_code varchar(10) NOT NULL,
    customer_name nvarchar(60) NOT NULL,
    bank_account_code varchar(10) NULL,
    receipt_amount decimal(15, 2) NOT NULL,
    target_type tinyint NOT NULL CONSTRAINT CK_detail_receipts_target_type CHECK ([target_type]=(2) OR [target_type]=(1)),
    target_sales_slip_number varchar(20) NULL,
    target_sales_line_number smallint NULL,
    target_detail_invoice_number varchar(20) NULL,
    allocated_amount decimal(15, 2) NOT NULL,
    fee_adjustment_amount decimal(15, 2) NOT NULL,
    allocation_status tinyint NOT NULL CONSTRAINT CK_detail_receipts_allocation_status CHECK ([allocation_status]=(3) OR [allocation_status]=(2) OR [allocation_status]=(1)),
    is_deleted bit NOT NULL CONSTRAINT DF_detail_receipts_is_deleted DEFAULT ((0)),
    created_by varchar(10) NOT NULL,
    created_at datetime2(3) NOT NULL,
    updated_by varchar(10) NOT NULL,
    updated_at datetime2(3) NOT NULL,
    row_version rowversion NOT NULL,
    slip_remarks nvarchar(200) NULL,
    line_remarks nvarchar(100) NULL,
    deposit_method_code varchar(10) NOT NULL,
    CONSTRAINT PK_detail_receipts PRIMARY KEY CLUSTERED ([detail_receipt_number],[line_number]),
    CONSTRAINT CK_detail_receipts_target CHECK ([target_type]=(1) AND [target_sales_slip_number] IS NOT NULL AND [target_sales_line_number] IS NOT NULL AND [target_detail_invoice_number] IS NULL OR [target_type]=(2) AND [target_detail_invoice_number] IS NOT NULL AND [target_sales_slip_number] IS NULL AND [target_sales_line_number] IS NULL)
);
CREATE NONCLUSTERED INDEX IX_detail_receipts_customer_code_receipt_date ON dbo.detail_receipts ([customer_code],[receipt_date]);
CREATE NONCLUSTERED INDEX IX_detail_receipts_target_detail_invoice ON dbo.detail_receipts ([target_detail_invoice_number]);
CREATE NONCLUSTERED INDEX IX_detail_receipts_target_sales ON dbo.detail_receipts ([target_sales_slip_number],[target_sales_line_number]);

-- 外部キー（全テーブル作成後に追加する）
ALTER TABLE dbo.billings ADD CONSTRAINT FK_billings_customers FOREIGN KEY ([customer_code],[tax_unit]) REFERENCES dbo.customers ([customer_code],[tax_unit]);
ALTER TABLE dbo.copier_import_histories ADD CONSTRAINT FK_copier_import_histories_copier_machines FOREIGN KEY ([machine_no]) REFERENCES dbo.copier_machines ([machine_no]);
ALTER TABLE dbo.copier_machines ADD CONSTRAINT FK_copier_machines_customers FOREIGN KEY ([customer_code]) REFERENCES dbo.customers ([customer_code]);
ALTER TABLE dbo.customer_product_prices ADD CONSTRAINT FK_customer_product_prices_customers FOREIGN KEY ([customer_code]) REFERENCES dbo.customers ([customer_code]);
ALTER TABLE dbo.customer_product_prices ADD CONSTRAINT FK_customer_product_prices_products FOREIGN KEY ([product_code]) REFERENCES dbo.products ([product_code]);
ALTER TABLE dbo.customer_product_rates ADD CONSTRAINT FK_customer_product_rates_customers FOREIGN KEY ([customer_code]) REFERENCES dbo.customers ([customer_code]);
ALTER TABLE dbo.customer_product_rates ADD CONSTRAINT FK_customer_product_rates_products FOREIGN KEY ([product_code]) REFERENCES dbo.products ([product_code]);
ALTER TABLE dbo.customers ADD CONSTRAINT FK_customers_bank_account1 FOREIGN KEY ([bank_account_code1]) REFERENCES dbo.bank_accounts ([bank_account_code]);
ALTER TABLE dbo.customers ADD CONSTRAINT FK_customers_bank_account2 FOREIGN KEY ([bank_account_code2]) REFERENCES dbo.bank_accounts ([bank_account_code]);
ALTER TABLE dbo.customers ADD CONSTRAINT FK_customers_billing_customer FOREIGN KEY ([billing_customer_code],[billing_parent_root_flag],[closing_day],[tax_unit],[rounding_type]) REFERENCES dbo.customers ([customer_code],[is_billing_root],[closing_day],[tax_unit],[rounding_type]);
ALTER TABLE dbo.customers ADD CONSTRAINT FK_customers_employees FOREIGN KEY ([sales_employee_code]) REFERENCES dbo.employees ([employee_code]);
ALTER TABLE dbo.detail_invoice_sales_lines ADD CONSTRAINT FK_detail_invoice_sales_lines_detail_invoices FOREIGN KEY ([detail_invoice_number]) REFERENCES dbo.detail_invoices ([detail_invoice_number]);
ALTER TABLE dbo.detail_invoice_sales_lines ADD CONSTRAINT FK_detail_invoice_sales_lines_sales FOREIGN KEY ([sales_slip_number],[sales_line_number]) REFERENCES dbo.sales ([sales_slip_number],[line_number]);
ALTER TABLE dbo.detail_invoices ADD CONSTRAINT FK_detail_invoices_customers FOREIGN KEY ([customer_code]) REFERENCES dbo.customers ([customer_code]);
ALTER TABLE dbo.detail_receipts ADD CONSTRAINT FK_detail_receipts_bank_accounts FOREIGN KEY ([bank_account_code]) REFERENCES dbo.bank_accounts ([bank_account_code]);
ALTER TABLE dbo.detail_receipts ADD CONSTRAINT FK_detail_receipts_customers FOREIGN KEY ([customer_code]) REFERENCES dbo.customers ([customer_code]);
ALTER TABLE dbo.detail_receipts ADD CONSTRAINT FK_detail_receipts_deposit_methods FOREIGN KEY ([deposit_method_code]) REFERENCES dbo.deposit_methods ([deposit_method_code]);
ALTER TABLE dbo.detail_receipts ADD CONSTRAINT FK_detail_receipts_detail_invoices FOREIGN KEY ([target_detail_invoice_number]) REFERENCES dbo.detail_invoices ([detail_invoice_number]);
ALTER TABLE dbo.detail_receipts ADD CONSTRAINT FK_detail_receipts_sales FOREIGN KEY ([target_sales_slip_number],[target_sales_line_number]) REFERENCES dbo.sales ([sales_slip_number],[line_number]);
ALTER TABLE dbo.menus ADD CONSTRAINT FK_menus_parent_menu FOREIGN KEY ([parent_menu_code]) REFERENCES dbo.menus ([menu_code]);
ALTER TABLE dbo.monthly_closings ADD CONSTRAINT FK_monthly_closings_customers FOREIGN KEY ([customer_code],[tax_unit]) REFERENCES dbo.customers ([customer_code],[tax_unit]);
ALTER TABLE dbo.orders ADD CONSTRAINT FK_orders_customers FOREIGN KEY ([customer_code]) REFERENCES dbo.customers ([customer_code]);
ALTER TABLE dbo.orders ADD CONSTRAINT FK_orders_employees FOREIGN KEY ([employee_code]) REFERENCES dbo.employees ([employee_code]);
ALTER TABLE dbo.orders ADD CONSTRAINT FK_orders_products FOREIGN KEY ([product_code]) REFERENCES dbo.products ([product_code]);
ALTER TABLE dbo.orders ADD CONSTRAINT FK_orders_suppliers FOREIGN KEY ([supplier_code]) REFERENCES dbo.suppliers ([supplier_code]);
ALTER TABLE dbo.product_supplier_costs ADD CONSTRAINT FK_product_supplier_costs_products FOREIGN KEY ([product_code]) REFERENCES dbo.products ([product_code]);
ALTER TABLE dbo.product_supplier_costs ADD CONSTRAINT FK_product_supplier_costs_suppliers FOREIGN KEY ([supplier_code]) REFERENCES dbo.suppliers ([supplier_code]);
ALTER TABLE dbo.products ADD CONSTRAINT FK_products_suppliers FOREIGN KEY ([main_supplier_code]) REFERENCES dbo.suppliers ([supplier_code]);
ALTER TABLE dbo.receipt_allocations ADD CONSTRAINT FK_receipt_allocations_billings FOREIGN KEY ([billing_number],[tax_unit]) REFERENCES dbo.billings ([billing_number],[tax_unit]);
ALTER TABLE dbo.receipt_allocations ADD CONSTRAINT FK_receipt_allocations_customers FOREIGN KEY ([customer_code],[tax_unit]) REFERENCES dbo.customers ([customer_code],[tax_unit]);
ALTER TABLE dbo.receipts ADD CONSTRAINT FK_receipts_bank_accounts FOREIGN KEY ([bank_account_code]) REFERENCES dbo.bank_accounts ([bank_account_code]);
ALTER TABLE dbo.receipts ADD CONSTRAINT FK_receipts_customers FOREIGN KEY ([customer_code],[tax_unit]) REFERENCES dbo.customers ([customer_code],[tax_unit]);
ALTER TABLE dbo.receipts ADD CONSTRAINT FK_receipts_deposit_methods FOREIGN KEY ([deposit_method_code]) REFERENCES dbo.deposit_methods ([deposit_method_code]);
ALTER TABLE dbo.sales ADD CONSTRAINT FK_sales_billings FOREIGN KEY ([billing_number],[tax_unit]) REFERENCES dbo.billings ([billing_number],[tax_unit]);
ALTER TABLE dbo.sales ADD CONSTRAINT FK_sales_customers FOREIGN KEY ([customer_code],[tax_unit]) REFERENCES dbo.customers ([customer_code],[tax_unit]);
ALTER TABLE dbo.sales ADD CONSTRAINT FK_sales_employees FOREIGN KEY ([employee_code]) REFERENCES dbo.employees ([employee_code]);
ALTER TABLE dbo.sales ADD CONSTRAINT FK_sales_orders FOREIGN KEY ([order_slip_number],[order_line_number]) REFERENCES dbo.orders ([order_slip_number],[line_number]);
ALTER TABLE dbo.sales ADD CONSTRAINT FK_sales_products FOREIGN KEY ([product_code]) REFERENCES dbo.products ([product_code]);
ALTER TABLE dbo.sales ADD CONSTRAINT FK_sales_suppliers FOREIGN KEY ([supplier_code]) REFERENCES dbo.suppliers ([supplier_code]);

COMMIT TRANSACTION;
GO

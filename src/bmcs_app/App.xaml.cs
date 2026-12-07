using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Threading;
using bmcs_app.Application;
using bmcs_app.Reports;
using bmcs_app.Services;
using bmcs_app.ViewModels.Analysis;
using bmcs_app.ViewModels.Billing;
using bmcs_app.ViewModels.Closing;
using bmcs_app.ViewModels.Common;
using bmcs_app.ViewModels.Ledger;
using bmcs_app.ViewModels.Master;
using bmcs_app.ViewModels.Menu;
using bmcs_app.ViewModels.Order;
using bmcs_app.ViewModels.Receipt;
using bmcs_app.ViewModels.Sales;
using bmcs_app.Views.Analysis;
using bmcs_app.Views.Billing;
using bmcs_app.Views.Closing;
using bmcs_app.Views.Common;
using bmcs_app.Views.Ledger;
using bmcs_app.Views.Master;
using bmcs_app.Views.Menu;
using bmcs_app.Views.Order;
using bmcs_app.Views.Receipt;
using bmcs_app.Views.Sales;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;

namespace bmcs_app;

/// <summary>
/// アプリケーションのエントリポイント。DI・設定・ロギング・例外ハンドリングを構成する。
/// 起動時パラメータ（ショートカット引数の1つ目＝社員コード）は <see cref="OnStartup"/> で受け取り、
/// <c>StartupArgsCurrentEmployeeContext</c>へ渡す。権限レベルの判定はメニュー画面
/// が社員マスタを参照して行う。
/// </summary>
public partial class App : System.Windows.Application
{
    private IHost? _host;

    /// <summary>
    /// メインメニュー表示までの間（ホスト構築・DI解決で数秒かかることがある）に出す起動中表示。
    /// メインの UI スレッドはその間ふさがり ProgressRing が止まるため、専用の UI スレッドで表示する。
    /// </summary>
    private SplashWindow? _splash;
    private readonly ManualResetEventSlim _splashShown = new();

    public App()
    {
        var thread = new Thread(() =>
        {
            _splash = new SplashWindow();
            _splash.Closed += (_, _) => Dispatcher.CurrentDispatcher.InvokeShutdown();
            _splash.Show();
            _splashShown.Set();
            Dispatcher.Run();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
    }

    private void CloseSplash()
    {
        // 表示前に閉じに来た場合でも取り残さないよう、表示完了を待ってから閉じる。
        _splashShown.Wait();
        _splash!.Dispatcher.BeginInvoke(_splash.Close);
    }

    /// <summary>ログの出力先。端末ローカルに置き、DB では管理しない。</summary>
    private static string LogDirectory =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "bmcs_app",
            "logs");

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // コピー機売上CSV（Shift-JIS）を読むために必要。
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

        // DatePickerは FrameworkElement.Language 由来の
        // カルチャで表示書式（ShortDatePattern）を決める。既定は en-US のため、設定しないと
        // 「9/15/2026」表記になり docs/product-spec.md UI/UX「日付は yyyy/MM/dd 表記で統一」が
        // 崩れる。実行端末の OS 言語に依存させず ja-JP に固定する。どのウィンドウも
        // 生成される前（最初の1回だけ）に設定する必要がある。
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage("ja-JP")));

        // TextBox.Text の既定バインディングはフォーカス離脱時にしか ViewModel へ反映されない。
        // 摘要欄等にカーソルを置いたまま、ファンクションキー（F10 保存等）を押すか、
        // フォーカスを取らないファンクションキーボタン（FunctionKeyButtonStyle は Focusable=False）を
        // クリックすると、入力値が反映される前にコマンドが走り、編集が保存されない。
        // コマンド実行より前に、フォーカス中の TextBox の値を確定させる（全ウィンドウ共通）。
        // KeyBinding は KeyDown で処理されるので PreviewKeyDown で、ボタンのコマンドは
        // Click イベントの後に実行されるので Click で確定する。
        static void CommitFocusedTextBox()
        {
            if (Keyboard.FocusedElement is TextBox textBox)
            {
                textBox.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            }
        }

        EventManager.RegisterClassHandler(typeof(Window), Keyboard.PreviewKeyDownEvent, new KeyEventHandler((_, args) =>
        {
            var key = args.Key == Key.System ? args.SystemKey : args.Key; // F10 は Key.System として届く
            if (key is >= Key.F1 and <= Key.F12)
            {
                CommitFocusedTextBox();
            }
        }));
        EventManager.RegisterClassHandler(typeof(ButtonBase), ButtonBase.ClickEvent,
            new RoutedEventHandler((_, _) => CommitFocusedTextBox()));

        try
        {
            _host = BuildHost(e.Args);
            await _host.StartAsync();

            RegisterGlobalExceptionHandlers();

            var logger = _host.Services.GetRequiredService<ILogger<App>>();
            logger.LogInformation("アプリケーションを起動しました。");

            var menu = _host.Services
                .GetRequiredService<WindowService>()
                .Show<MainMenuWindow, MainMenuViewModel>();

            // メニュー構成の読込（Loaded → LoadCommand）が終わり操作可能になるまでスプラッシュを残す。
            // 最初のウィンドウの Loaded は Show の中で同期的に発火するため、Show から戻った時点で
            // LoadCommand は開始済みであり、その ExecutionTask を待てばよい。
            if (((MainMenuViewModel)menu.DataContext).LoadCommand.ExecutionTask is { } load)
            {
                await load;
            }

            CloseSplash();
        }
        catch (Exception ex)
        {
            // 最前面のスプラッシュでエラーダイアログが隠れないよう先に閉じる。
            CloseSplash();

            // 起動処理中の失敗はロガーが未構成の可能性があるため、直接表示して終了する。
            MessageBox.Show(
                $"起動に失敗しました。{Environment.NewLine}{Environment.NewLine}{ex.Message}",
                "bmcs_app",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            _host.Services.GetRequiredService<ILogger<App>>()
                .LogInformation("アプリケーションを終了します。");

            await _host.StopAsync();
            _host.Dispose();
        }

        await Log.CloseAndFlushAsync();
        base.OnExit(e);
    }

    private static IHost BuildHost(string[] startupArgs)
    {
        var builder = Host.CreateApplicationBuilder();

        // 実行ディレクトリを基準に設定を読む（WPF の既定は異なるため明示する）。
        builder.Configuration
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
            .AddJsonFile("appsettings.Development.json", optional: true, reloadOnChange: false);

        // 出力レベルは appsettings.json の Serilog:MinimumLevel で制御する
        // （現場でログレベルを上げ下げできるようにするため、コード埋め込みにしない）。
        // 出力先だけは %LOCALAPPDATA% を解決する必要があるためコード側で指定する。
        Log.Logger = new LoggerConfiguration()
            .ReadFrom.Configuration(builder.Configuration)
            .WriteTo.File(
                Path.Combine(LogDirectory, "log-.txt"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 31,
                outputTemplate: "{Timestamp:yyyy/MM/dd HH:mm:ss.fff} [{Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}")
            .CreateLogger();

        builder.Logging.ClearProviders();
        builder.Logging.AddSerilog(Log.Logger, dispose: false);

        // Application 層の登録。内部で Infrastructure も登録されるため、
        // Presentation は Infrastructure を参照しない（docs/architecture.md 2章）。
        builder.Services.AddApplication(builder.Configuration, startupArgs);

        builder.Services.AddSingleton<WindowService>();

        // 帳票の印刷・PDF出力。PrinterSettingsService（Application）と同様、
        // DbContext に依存しないため Singleton。
        builder.Services.AddSingleton<ReportPrintService>();

        // ウィンドウと ViewModel は Scoped。WindowService がウィンドウごとに
        // スコープを作るため、同じウィンドウ内では同じ DbContext を共有し、
        // ウィンドウ間では共有されない。
        builder.Services.AddScoped<MainMenuWindow>();
        builder.Services.AddScoped<MainMenuViewModel>();

        builder.Services.AddScoped<CustomerMasterWindow>();
        builder.Services.AddScoped<CustomerMasterViewModel>();

        builder.Services.AddScoped<ProductMasterWindow>();
        builder.Services.AddScoped<ProductMasterViewModel>();
        builder.Services.AddScoped<ProductExcelImportWindow>();
        builder.Services.AddScoped<ProductExcelImportViewModel>();
        builder.Services.AddScoped<CustomerExcelImportWindow>();
        builder.Services.AddScoped<CustomerExcelImportViewModel>();
        builder.Services.AddScoped<CopierExcelImportWindow>();
        builder.Services.AddScoped<CopierExcelImportViewModel>();
        builder.Services.AddScoped<SupplierExcelImportWindow>();
        builder.Services.AddScoped<SupplierExcelImportViewModel>();
        builder.Services.AddScoped<EmployeeExcelImportWindow>();
        builder.Services.AddScoped<EmployeeExcelImportViewModel>();
        builder.Services.AddScoped<CustomerProductPriceExcelImportWindow>();
        builder.Services.AddScoped<CustomerProductPriceExcelImportViewModel>();

        builder.Services.AddScoped<EmployeeMasterWindow>();
        builder.Services.AddScoped<EmployeeMasterViewModel>();

        builder.Services.AddScoped<CompanyInfoSettingsWindow>();
        builder.Services.AddScoped<CompanyInfoSettingsViewModel>();

        builder.Services.AddScoped<MenuMasterWindow>();
        builder.Services.AddScoped<MenuMasterViewModel>();
        builder.Services.AddScoped<TaxRateMasterWindow>();
        builder.Services.AddScoped<TaxRateMasterViewModel>();

        builder.Services.AddScoped<BankAccountMasterWindow>();
        builder.Services.AddScoped<BankAccountMasterViewModel>();
        builder.Services.AddScoped<SupplierMasterWindow>();
        builder.Services.AddScoped<SupplierMasterViewModel>();

        builder.Services.AddScoped<CopierMachineMasterWindow>();
        builder.Services.AddScoped<CopierMachineMasterViewModel>();

        builder.Services.AddScoped<CustomerProductPriceMasterWindow>();
        builder.Services.AddScoped<CustomerProductPriceMasterViewModel>();
        builder.Services.AddScoped<ProductSupplierCostMasterWindow>();
        builder.Services.AddScoped<ProductSupplierCostMasterViewModel>();


        builder.Services.AddScoped<DepositMethodMasterWindow>();
        builder.Services.AddScoped<DepositMethodMasterViewModel>();

        builder.Services.AddScoped<QueryRunnerWindow>();
        builder.Services.AddScoped<QueryRunnerViewModel>();

        builder.Services.AddScoped<PrinterSettingsWindow>();
        builder.Services.AddScoped<PrinterSettingsViewModel>();

        builder.Services.AddScoped<CustomerSearchDialog>();
        builder.Services.AddScoped<CustomerSearchDialogViewModel>();

        builder.Services.AddScoped<ProductSearchDialog>();
        builder.Services.AddScoped<ProductSearchDialogViewModel>();

        builder.Services.AddScoped<ProductMasterSearchDialog>();
        builder.Services.AddScoped<ProductMasterSearchDialogViewModel>();

        builder.Services.AddScoped<EmployeeMasterSearchDialog>();
        builder.Services.AddScoped<EmployeeMasterSearchDialogViewModel>();

        builder.Services.AddScoped<BankAccountMasterSearchDialog>();
        builder.Services.AddScoped<BankAccountMasterSearchDialogViewModel>();
        builder.Services.AddScoped<SupplierMasterSearchDialog>();
        builder.Services.AddScoped<SupplierMasterSearchDialogViewModel>();

        builder.Services.AddScoped<CopierMachineMasterSearchDialog>();
        builder.Services.AddScoped<CopierMachineMasterSearchDialogViewModel>();

        builder.Services.AddScoped<DepositMethodMasterSearchDialog>();
        builder.Services.AddScoped<DepositMethodMasterSearchDialogViewModel>();

        builder.Services.AddScoped<SlipSearchDialog>();
        builder.Services.AddScoped<SlipSearchDialogViewModel>();

        builder.Services.AddScoped<ReportPreviewDialog>();
        builder.Services.AddScoped<ReportPreviewDialogViewModel>();

        builder.Services.AddScoped<OrderEntryWindow>();
        builder.Services.AddScoped<OrderEntryViewModel>();

        builder.Services.AddScoped<SalesEntryWindow>();
        builder.Services.AddScoped<SalesEntryViewModel>();

        builder.Services.AddScoped<CopierSalesImportWindow>();
        builder.Services.AddScoped<CopierSalesImportViewModel>();
        builder.Services.AddScoped<DeliveryNoteBulkIssueWindow>();
        builder.Services.AddScoped<DeliveryNoteBulkIssueViewModel>();

        builder.Services.AddScoped<BillingClosingWindow>();
        builder.Services.AddScoped<BillingClosingViewModel>();
        builder.Services.AddScoped<BillingClosingConfirmDialog>();
        builder.Services.AddScoped<BillingClosingConfirmDialogViewModel>();
        builder.Services.AddScoped<ClosingCustomerSelectDialog>();
        builder.Services.AddScoped<ClosingCustomerSelectDialogViewModel>();

        builder.Services.AddScoped<MonthlyClosingWindow>();
        builder.Services.AddScoped<MonthlyClosingViewModel>();
        builder.Services.AddScoped<MonthlyClosingConfirmDialog>();
        builder.Services.AddScoped<MonthlyClosingConfirmDialogViewModel>();
        builder.Services.AddScoped<MonthlyClosingReleaseWindow>();
        builder.Services.AddScoped<MonthlyClosingReleaseViewModel>();
        builder.Services.AddScoped<SalesSummaryWindow>();
        builder.Services.AddScoped<SalesSummaryViewModel>();

        builder.Services.AddScoped<BillingReleaseWindow>();
        builder.Services.AddScoped<BillingReleaseViewModel>();

        builder.Services.AddScoped<DetailInvoiceIssueWindow>();
        builder.Services.AddScoped<DetailInvoiceIssueViewModel>();

        builder.Services.AddScoped<ReceiptEntryWindow>();
        builder.Services.AddScoped<ReceiptEntryViewModel>();

        builder.Services.AddScoped<DetailReceiptEntryWindow>();
        builder.Services.AddScoped<DetailReceiptEntryViewModel>();

        builder.Services.AddScoped<CustomerLedgerWindow>();
        builder.Services.AddScoped<CustomerLedgerViewModel>();

        return builder.Build();
    }

    private void RegisterGlobalExceptionHandlers()
    {
        // UI スレッドの未処理例外。ログを残して継続する。
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        // UI スレッド以外の未処理例外。継続できないためログのみ残す。
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            Log.ForContext<App>().Fatal(args.ExceptionObject as Exception, "処理されない例外が発生しました。");
            Log.CloseAndFlush();
        };

        // 監視されなかった Task の例外。
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.ForContext<App>().Error(args.Exception, "監視されていない Task の例外が発生しました。");
            args.SetObserved();
        };
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.ForContext<App>().Error(e.Exception, "画面操作中に例外が発生しました。");

        // ダイアログは今後 MahApps のものに差し替える予定。
        MessageBox.Show(
            $"処理中にエラーが発生しました。{Environment.NewLine}{Environment.NewLine}" +
            $"{e.Exception.Message}{Environment.NewLine}{Environment.NewLine}" +
            $"詳細はログを確認してください。{Environment.NewLine}{LogDirectory}",
            "bmcs_app",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);

        // アプリは継続させる（入力途中のデータを失わせない）。
        e.Handled = true;
    }
}

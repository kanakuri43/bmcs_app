using bmcs_app.Application.Master;
using bmcs_app.Domain.Entities;
using bmcs_app.Domain.Enums;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace bmcs_app.ViewModels.Common;

/// <summary>
/// 得意先検索モーダル。得意先名・カナ・住所・担当者名を検索対象にする
/// （docs/database-schema.md 2.1 が検索対象と明記する列＋タスク要件の担当者名・住所）。
/// 検索はマスタ全件をロードしたうえでのメモリ絞り込み（得意先マスタ画面と同じ全件ロード方針に揃える）。
/// <see cref="AllowedTaxUnits"/> を呼び出し元（<c>windowService.ShowDialog</c>の<c>configure</c>）で
/// 設定すると、その税区分の得意先のみに絞り込む（明細請求書発行は内税明細単位、明細入金は都度得意先専用のため）。
/// </summary>
public partial class CustomerSearchDialogViewModel(CustomerService customerService)
    : DialogViewModelBase<Customer>
{
    private List<Customer> _allCustomers = [];

    /// <summary>絞り込みのたびに丸ごと差し替える（1件ずつ追加すると件数分の変更通知が飛ぶため）。</summary>
    [ObservableProperty]
    public partial IReadOnlyList<CustomerSearchItem> Results { get; set; } = [];

    /// <summary>該当が上限を超えたときの案内。超えていなければ空。</summary>
    [ObservableProperty]
    public partial string LimitNotice { get; set; } = string.Empty;

    /// <summary>設定すると、これらの税区分の得意先のみを検索対象にする（未設定なら全件）。</summary>
    public IReadOnlyCollection<TaxUnit>? AllowedTaxUnits { get; set; }

    /// <summary>true を設定すると、請求集約先（自分自身に請求得意先コードを設定している得意先）のみに
    /// 絞り込む。得意先マスタ画面の「請求得意先コード」欄からの呼び出しで使う。</summary>
    public bool BillingRootOnly { get; set; }

    [ObservableProperty]
    public partial string SearchKeyword { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int SelectedIndex { get; set; } = -1;

    [RelayCommand]
    private Task LoadAsync() => RunBusyAsync(async () =>
    {
        var customers = await customerService.GetCustomersAsync();
        if (AllowedTaxUnits is not null)
        {
            customers = customers.Where(c => AllowedTaxUnits.Contains(c.TaxUnit)).ToList();
        }

        if (BillingRootOnly)
        {
            customers = customers.Where(c => c.IsBillingRoot).ToList();
        }

        _allCustomers = customers;
        ApplyFilter();
    });

    partial void OnSearchKeywordChanged(string value) => ApplyFilter();

    private void ApplyFilter()
    {
        var keywords = SearchKeyword
            .Split(' ', '　')
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .ToArray();

        var filtered = keywords.Length == 0
            ? _allCustomers
            : _allCustomers.Where(c => keywords.All(k => Matches(c, k)));

        Results = SearchResultLimit.Take(filtered.Select(customer => CustomerSearchItem.FromEntity(customer)), out var notice);
        LimitNotice = notice;
        SelectedIndex = Results.Count > 0 ? 0 : -1;
    }

    private static bool Matches(Customer customer, string keyword) =>
        Contains(customer.CustomerCode, keyword)
        || Contains(customer.CustomerName, keyword)
        || Contains(customer.CustomerNameKana, keyword)
        || Contains(customer.Address1, keyword)
        || Contains(customer.ContactPersonName, keyword);

    private static bool Contains(string? source, string keyword) =>
        source is not null && source.Contains(keyword, StringComparison.CurrentCultureIgnoreCase);

    /// <summary>一覧で選択した得意先を確定する（RowActivationBehavior から Enter で呼ばれる）。</summary>
    [RelayCommand]
    private void Confirm(object? item)
    {
        if (item is not CustomerSearchItem searchItem)
        {
            return;
        }

        var customer = _allCustomers.SingleOrDefault(c => c.CustomerCode == searchItem.CustomerCode);
        if (customer is not null)
        {
            CloseWith(customer);
        }
    }
}

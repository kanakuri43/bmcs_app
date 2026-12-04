using bmcs_app.Application.Master;
using bmcs_app.Domain.Entities;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace bmcs_app.ViewModels.Common;

/// <summary>
/// コピー機マスタ画面向けの機番検索モーダル。
/// <see cref="BankAccountMasterSearchDialogViewModel"/>と同じく、マスタ全件ロード後にメモリで絞り込む。
/// </summary>
public partial class CopierMachineMasterSearchDialogViewModel(CopierMachineService copierMachineService, CustomerService customerService)
    : DialogViewModelBase<CopierMachine>
{
    private List<CopierMachine> _allMachines = [];
    private Dictionary<string, string> _customerNames = [];

    /// <summary>絞り込みのたびに丸ごと差し替える（1件ずつ追加すると件数分の変更通知が飛ぶため）。</summary>
    [ObservableProperty]
    public partial IReadOnlyList<CopierMachineSearchItem> Results { get; set; } = [];

    /// <summary>該当が上限を超えたときの案内。超えていなければ空。</summary>
    [ObservableProperty]
    public partial string LimitNotice { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SearchKeyword { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int SelectedIndex { get; set; } = -1;

    [RelayCommand]
    private Task LoadAsync() => RunBusyAsync(async () =>
    {
        _allMachines = await copierMachineService.GetCopierMachinesAsync();
        _customerNames = (await customerService.GetCustomersAsync()).ToDictionary(c => c.CustomerCode, c => c.CustomerName);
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
            ? _allMachines
            : _allMachines.Where(m => keywords.All(k => Matches(m, CustomerNameOf(m), k)));

        Results = SearchResultLimit.Take(filtered.Select(machine => CopierMachineSearchItem.FromEntity(machine, CustomerNameOf(machine))), out var notice);
        LimitNotice = notice;
        SelectedIndex = Results.Count > 0 ? 0 : -1;
    }

    private string CustomerNameOf(CopierMachine machine) =>
        _customerNames.GetValueOrDefault(machine.CustomerCode, "（該当なし）");

    private static bool Matches(CopierMachine machine, string customerName, string keyword) =>
        Contains(machine.MachineNo, keyword)
        || Contains(machine.CustomerCode, keyword)
        || Contains(customerName, keyword)
        || Contains(machine.Remarks, keyword);

    private static bool Contains(string? source, string keyword) =>
        source is not null && source.Contains(keyword, StringComparison.CurrentCultureIgnoreCase);

    /// <summary>一覧で選択した機番を確定する（RowActivationBehavior から Enter で呼ばれる）。</summary>
    [RelayCommand]
    private void Confirm(object? item)
    {
        if (item is not CopierMachineSearchItem searchItem)
        {
            return;
        }

        var machine = _allMachines.SingleOrDefault(m => m.MachineNo == searchItem.MachineNo);
        if (machine is not null)
        {
            CloseWith(machine);
        }
    }
}

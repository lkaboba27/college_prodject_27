using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using SubHub.Desktop.Services;
using SubHub.Desktop.ViewModels;
using SubHub.Desktop.Views;
// ViewModels/SubscriptionsViewModel.cs
namespace SubHub.Desktop.ViewModels;

public partial class SubscriptionsViewModel(ApiClient api) : ObservableObject, ILoadable
{
    public ObservableCollection<SubscriptionDto> Items { get; } = new();
    public List<KeyValuePair<string, string>> Statuses { get; } = new()
    { new("", "Статус: все"), new("active", "Активна"), new("paused", "Приостановлена"), new("expired", "Истекла"), new("cancelled", "Отменена") };
    public ObservableCollection<ServiceDto> ServicesFilter { get; } = new();

    [ObservableProperty] private string _search = "";
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private ServiceDto? _serviceFilter;
    [ObservableProperty] private SubscriptionDto? _selected;
    [ObservableProperty] private int _page = 1;
    [ObservableProperty] private int _total;
    public int PageSize => 25;
    public int Pages => Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));
    public string PageInfo => $"Показано {(Total == 0 ? 0 : (Page - 1) * PageSize + 1)}–{Math.Min(Page * PageSize, Total)} из {Total}";

    public async Task LoadAsync()
    {
        if (ServicesFilter.Count == 0)
        {
            ServicesFilter.Add(new ServiceDto(0, "Сервис: все", null, "", "", 0, 0, true, null));
            foreach (var s in await api.Services()) ServicesFilter.Add(s);
            ServiceFilter = ServicesFilter[0];
        }
        var r = await api.Subscriptions(Status, ServiceFilter?.ServiceId, Search, Page, PageSize);
        Items.Clear(); foreach (var i in r.Items) Items.Add(i);
        Total = r.Total; OnPropertyChanged(nameof(Pages)); OnPropertyChanged(nameof(PageInfo));
    }

    [RelayCommand] private Task Apply() { Page = 1; return LoadAsync(); }
    [RelayCommand] private Task Reset() { Search = ""; Status = ""; ServiceFilter = ServicesFilter.FirstOrDefault(); Page = 1; return LoadAsync(); }
    [RelayCommand] private Task Prev() { if (Page > 1) Page--; return LoadAsync(); }
    [RelayCommand] private Task Next() { if (Page < Pages) Page++; return LoadAsync(); }

    [RelayCommand]
    private async Task SetStatus(string status)
    {
        if (Selected is null) return;
        if (status == "cancelled" && MessageBox.Show($"Отменить подписку #{Selected.SubscriptionId} ({Selected.Email})?", "Подтверждение",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        await api.SetSubscriptionStatus(Selected.SubscriptionId, status);
        await LoadAsync();
    }

    [RelayCommand]
    private async Task Export()
    {
        var status = Status;
        var serviceId = ServiceFilter?.ServiceId;
        var query = Search;
        const int exportPageSize = 250;
        var first = await api.Subscriptions(status, serviceId, query, 1, exportPageSize);
        var items = first.Items;
        for (var page = 2; (long)(page - 1) * exportPageSize < first.Total; page++)
        {
            var next = await api.Subscriptions(status, serviceId, query, page, exportPageSize);
            items.AddRange(next.Items);
        }
        items = items.DistinctBy(s => s.SubscriptionId).ToList();
        if (items.Count != first.Total) throw new InvalidOperationException("Список подписок изменился. Повторите экспорт.");
        ExcelExport.Save("Подписки", items, new()
        {
            ["ID"] = s => s.SubscriptionId, ["Пользователь"] = s => s.UserName, ["Email"] = s => s.Email,
            ["Сервис"] = s => s.ServiceName, ["Тариф"] = s => s.PlanName, ["Цена"] = s => s.Price,
            ["Начало"] = s => s.StartDate.ToDateTime(TimeOnly.MinValue), ["Окончание"] = s => s.EndDate.ToDateTime(TimeOnly.MinValue),
            ["Автопродление"] = s => s.AutoRenewText, ["Статус"] = s => s.StatusText
        });
    }
}

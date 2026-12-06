using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using SubHub.Desktop.Services;
using SubHub.Desktop.ViewModels;
using SubHub.Desktop.Views;
// ViewModels/ServicesViewModel.cs
namespace SubHub.Desktop.ViewModels;

public partial class ServicesViewModel(ApiClient api) : ObservableObject, ILoadable
{
    private int _refreshVersion;

    public ObservableCollection<ServiceDto> Services { get; } = new();
    public ObservableCollection<CategoryDto> Categories { get; } = new();
    [ObservableProperty] private string _search = "";
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddPlanCommand))]
    private ServiceDto? _selected;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EditPlanCommand), nameof(DeletePlanCommand))]
    private PlanDto? _selectedPlan;
    public IEnumerable<PlanDto> Plans => Selected?.Plans ?? Enumerable.Empty<PlanDto>();

    public Task LoadAsync() => RefreshAsync();

    private async Task RefreshAsync(int? serviceId = null, int? planId = null)
    {
        var version = ++_refreshVersion;
        var search = Search;
        var categories = Categories.Count == 0 ? await api.Categories() : null;
        var services = await api.Services(search);
        if (version != _refreshVersion) return;

        if (categories is not null && Categories.Count == 0)
            foreach (var category in categories) Categories.Add(category);
        var keep = serviceId ?? Selected?.ServiceId;
        var keepPlan = planId ?? SelectedPlan?.PlanId;
        Services.Clear(); foreach (var s in services) Services.Add(s);
        Selected = Services.FirstOrDefault(s => s.ServiceId == keep) ?? Services.FirstOrDefault();
        if (Selected?.ServiceId == keep && keepPlan is int selectedPlanId)
            SelectedPlan = Plans.FirstOrDefault(p => p.PlanId == selectedPlanId) ?? SelectedPlan;
    }
    partial void OnSearchChanged(string value) => _ = LoadAsync();

    partial void OnSelectedChanged(ServiceDto? value)
    {
        OnPropertyChanged(nameof(Plans));
        SelectedPlan = value?.Plans?.FirstOrDefault();
    }

    private bool CanAddPlan() => Selected is not null;
    private bool CanChangePlan() => SelectedPlan is not null;

    [RelayCommand]
    private async Task AddService()
    {
        var dlg = new ServiceEditDialog(Categories.ToList(), null);
        if (dlg.ShowDialog() != true || dlg.Result is not { } draft) return;
        var service = await api.Post<ServiceDto>("api/admin/services", draft);
        Search = "";
        await RefreshAsync(serviceId: service.ServiceId);
    }
    [RelayCommand]
    private async Task EditService()
    {
        if (Selected is null) return;
        var dlg = new ServiceEditDialog(Categories.ToList(), Selected);
        if (dlg.ShowDialog() == true) { await api.Put($"api/admin/services/{Selected.ServiceId}", dlg.Result!); await LoadAsync(); }
    }
    [RelayCommand]
    private async Task DeleteService()
    {
        if (Selected is null) return;
        if (MessageBox.Show($"Удалить сервис «{Selected.Name}» вместе с тарифами?\nЕсли по нему есть подписки, он будет только скрыт из каталога.",
            "Подтверждение", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        await api.Delete($"api/admin/services/{Selected.ServiceId}"); Selected = null; await LoadAsync();
    }

    [RelayCommand(CanExecute = nameof(CanAddPlan))]
    private async Task AddPlan()
    {
        if (Selected is not { } service) return;
        var vm = new PlanEditViewModel(service.ServiceId, service.Name, null);
        if (new PlanEditDialog { DataContext = vm }.ShowDialog() != true) return;
        var plan = await api.Post<PlanDto>("api/admin/plans", vm.ToUpsert());
        await RefreshAsync(service.ServiceId, plan.PlanId);
    }
    [RelayCommand(CanExecute = nameof(CanChangePlan))]
    private async Task EditPlan()
    {
        if (Selected is not { } service || SelectedPlan is not { } plan) return;
        var vm = new PlanEditViewModel(service.ServiceId, service.Name, plan);
        if (new PlanEditDialog { DataContext = vm }.ShowDialog() == true)
        {
            await api.Put($"api/admin/plans/{plan.PlanId}", vm.ToUpsert());
            await LoadAsync();
        }
    }
    [RelayCommand(CanExecute = nameof(CanChangePlan))]
    private async Task DeletePlan()
    {
        if (SelectedPlan is not { } plan) return;
        if (MessageBox.Show($"Удалить тариф «{plan.Name}»?", "Подтверждение", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        await api.Delete($"api/admin/plans/{plan.PlanId}"); await LoadAsync();
    }
}

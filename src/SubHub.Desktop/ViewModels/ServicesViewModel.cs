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
    public ObservableCollection<ServiceDto> Services { get; } = new();
    public ObservableCollection<CategoryDto> Categories { get; } = new();
    [ObservableProperty] private string _search = "";
    [ObservableProperty][NotifyPropertyChangedFor(nameof(Plans))] private ServiceDto? _selected;
    [ObservableProperty] private PlanDto? _selectedPlan;
    public IEnumerable<PlanDto> Plans => Selected?.Plans ?? Enumerable.Empty<PlanDto>();

    public async Task LoadAsync()
    {
        if (Categories.Count == 0) foreach (var c in await api.Categories()) Categories.Add(c);
        var keep = Selected?.ServiceId;
        Services.Clear(); foreach (var s in await api.Services(Search)) Services.Add(s);
        Selected = Services.FirstOrDefault(s => s.ServiceId == keep) ?? Services.FirstOrDefault();
    }
    partial void OnSearchChanged(string value) => _ = LoadAsync();

    [RelayCommand]
    private async Task AddService()
    {
        var dlg = new ServiceEditDialog(Categories.ToList(), null);
        if (dlg.ShowDialog() == true) { await api.Post<ServiceDto>("api/admin/services", dlg.Result!); await LoadAsync(); }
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

    [RelayCommand]
    private async Task AddPlan()
    {
        if (Selected is null) return;
        var vm = new PlanEditViewModel(Selected.ServiceId, Selected.Name, null);
        if (new PlanEditDialog { DataContext = vm }.ShowDialog() == true) { await api.Post<PlanDto>("api/admin/plans", vm.ToUpsert()); await LoadAsync(); }
    }
    [RelayCommand]
    private async Task EditPlan()
    {
        if (Selected is null || SelectedPlan is null) return;
        var vm = new PlanEditViewModel(Selected.ServiceId, Selected.Name, SelectedPlan);
        if (new PlanEditDialog { DataContext = vm }.ShowDialog() == true) { await api.Put($"api/admin/plans/{SelectedPlan.PlanId}", vm.ToUpsert()); await LoadAsync(); }
    }
    [RelayCommand]
    private async Task DeletePlan()
    {
        if (SelectedPlan is null) return;
        if (MessageBox.Show($"Удалить тариф «{SelectedPlan.Name}»?", "Подтверждение", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        await api.Delete($"api/admin/plans/{SelectedPlan.PlanId}"); await LoadAsync();
    }
}

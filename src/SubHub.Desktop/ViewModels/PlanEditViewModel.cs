using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using SubHub.Desktop.Services;
using SubHub.Desktop.ViewModels;
using SubHub.Desktop.Views;
// ViewModels/PlanEditViewModel.cs — валидация как на макете («Цена должна быть больше или равна 0»)
using System.ComponentModel.DataAnnotations;

namespace SubHub.Desktop.ViewModels;

public partial class PlanEditViewModel : ObservableValidator
{
    public int ServiceId { get; }
    public string ServiceName { get; }
    public int? PlanId { get; }
    public string Title => PlanId is null ? "Тариф — добавление" : "Тариф — изменение";

    [ObservableProperty][NotifyDataErrorInfo][Required(ErrorMessage = "Введите название")][MaxLength(100)] private string _name = "";
    [ObservableProperty][NotifyDataErrorInfo][Range(0, 999999, ErrorMessage = "Цена должна быть больше или равна 0")] private decimal _price;
    [ObservableProperty][NotifyDataErrorInfo][Range(1, 3650, ErrorMessage = "Период от 1 до 3650 дней")] private int _periodDays = 30;
    [ObservableProperty] private string _features = "";
    [ObservableProperty] private bool _isPopular;
    [ObservableProperty] private bool _isActive = true;

    public PlanEditViewModel(int serviceId, string serviceName, PlanDto? p)
    {
        ServiceId = serviceId; ServiceName = serviceName;
        if (p is not null) { PlanId = p.PlanId; Name = p.Name; Price = p.Price; PeriodDays = p.PeriodDays;
                             Features = string.Join("; ", p.Features); IsPopular = p.IsPopular; IsActive = p.IsActive; }
    }
    public bool Validate() { ValidateAllProperties(); return !HasErrors; }
    public PlanUpsert ToUpsert() => new(ServiceId, Name.Trim(), Price, PeriodDays, Features, IsPopular, IsActive);
}

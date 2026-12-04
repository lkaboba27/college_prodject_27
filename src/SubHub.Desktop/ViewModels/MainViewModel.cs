using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using SubHub.Desktop.Services;
using SubHub.Desktop.ViewModels;
using SubHub.Desktop.Views;
// ViewModels/MainViewModel.cs
namespace SubHub.Desktop.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly IServiceProvider _sp;
    private readonly ApiClient _api;
    [ObservableProperty] private ObservableObject? _current;
    [ObservableProperty] private string _title = "Дашборд";
    public string UserName => _api.UserName ?? "";
    public string ApiStatus => _api.IsConnected ? "API: подключено" : "API: нет связи";

    public MainViewModel(IServiceProvider sp, ApiClient api) { _sp = sp; _api = api; _ = Navigate("dashboard"); }

    [RelayCommand]
    private async Task Navigate(string key)
    {
        (ObservableObject Model, string Title) section = key switch
        {
            "services" => (_sp.GetRequiredService<ServicesViewModel>(), "Сервисы и тарифы"),
            "users" => (_sp.GetRequiredService<UsersViewModel>(), "Пользователи"),
            "subs" => (_sp.GetRequiredService<SubscriptionsViewModel>(), "Подписки"),
            "reports" => (_sp.GetRequiredService<ReportsViewModel>(), "Отчёты"),
            "audit" => (_sp.GetRequiredService<AuditViewModel>(), "Журнал действий"),
            _ => (_sp.GetRequiredService<DashboardViewModel>(), "Дашборд")
        };
        Current = section.Model;
        Title = section.Title;
        if (section.Model is ILoadable l)
        {
            try { await l.LoadAsync(); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "SubHub Admin", MessageBoxButton.OK, MessageBoxImage.Error); }
        }
    }
}
public interface ILoadable { Task LoadAsync(); }

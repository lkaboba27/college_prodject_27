using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using SubHub.Desktop.Services;
using SubHub.Desktop.ViewModels;
using SubHub.Desktop.Views;
// ViewModels/LoginViewModel.cs

namespace SubHub.Desktop.ViewModels;

public partial class LoginViewModel(ApiClient api) : ObservableObject
{
    [ObservableProperty] private string _email = "admin@subhub.local";
    [ObservableProperty] private string _password = "";
    [ObservableProperty] private string _error = "";
    public event Action? Succeeded;

    [RelayCommand]
    private async Task Login()
    {
        Error = "";
        try
        {
            if (await api.LoginAsync(Email.Trim(), Password)) Succeeded?.Invoke();
            else Error = "Неверный email или пароль";
        }
        catch (System.Net.Http.HttpRequestException ex) when (ex.InnerException is not null) { Error = "API недоступно. Запустите SubHub.Api"; }
        catch (TaskCanceledException) { Error = "API не ответил вовремя"; }
        catch (Exception ex) { Error = ex.Message; }
    }
}

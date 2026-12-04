using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using SubHub.Desktop.Services;
using SubHub.Desktop.ViewModels;
using SubHub.Desktop.Views;
// ViewModels/AuditViewModel.cs
namespace SubHub.Desktop.ViewModels;

public partial class AuditViewModel(ApiClient api) : ObservableObject, ILoadable
{
    public ObservableCollection<AuditRow> Items { get; } = new();
    public async Task LoadAsync() { Items.Clear(); foreach (var a in await api.Audit()) Items.Add(a); }
    [RelayCommand] private Task Refresh() => LoadAsync();
}

using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using SubHub.Desktop.Services;
using SubHub.Desktop.ViewModels;
using SubHub.Desktop.Views;
// ViewModels/UsersViewModel.cs
namespace SubHub.Desktop.ViewModels;

public partial class UsersViewModel(ApiClient api) : ObservableObject, ILoadable
{
    public ObservableCollection<UserAdminDto> Items { get; } = new();
    [ObservableProperty] private string _search = "";
    [ObservableProperty][NotifyCanExecuteChangedFor(nameof(ToggleBlockCommand))] private UserAdminDto? _selected;
    public string ToggleText => Selected?.IsBlocked == true ? "Разблокировать" : "Заблокировать";

    public async Task LoadAsync()
    {
        var keep = Selected?.UserId;
        Items.Clear(); foreach (var u in await api.Users(Search)) Items.Add(u);
        Selected = Items.FirstOrDefault(u => u.UserId == keep);
    }
    partial void OnSearchChanged(string value) => _ = LoadAsync();
    partial void OnSelectedChanged(UserAdminDto? value) => OnPropertyChanged(nameof(ToggleText));

    private bool CanToggle() => Selected is { Role: "user" };

    [RelayCommand(CanExecute = nameof(CanToggle))]
    private async Task ToggleBlock()
    {
        var u = Selected!;
        var q = u.IsBlocked ? $"Разблокировать {u.FullName}? Приостановленные подписки снова станут активными."
                            : $"Заблокировать {u.FullName}? Его активные подписки будут приостановлены.";
        if (MessageBox.Show(q, "Подтверждение", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        await api.BlockUser(u.UserId, !u.IsBlocked);
        await LoadAsync();
    }
}

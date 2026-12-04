using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using SubHub.Desktop.Services;
using SubHub.Desktop.ViewModels;
using SubHub.Desktop.Views;
// Views/ServiceEditDialog.xaml.cs
namespace SubHub.Desktop.Views;

public partial class ServiceEditDialog : Window
{
    public ServiceUpsert? Result { get; private set; }
    private readonly ServiceEditViewModel _vm;
    public ServiceEditDialog(List<CategoryDto> categories, ServiceDto? s)
    {
        InitializeComponent();
        if (Application.Current.MainWindow is { IsVisible: true } owner) Owner = owner;
        DataContext = _vm = new ServiceEditViewModel(categories, s);
    }
    private void Save_Click(object sender, RoutedEventArgs e)
    { if (_vm.Validate()) { Result = _vm.ToUpsert(); DialogResult = true; } }
}

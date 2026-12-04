using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using SubHub.Desktop.Services;
using SubHub.Desktop.ViewModels;
using SubHub.Desktop.Views;
// Views/PlanEditDialog.xaml.cs
namespace SubHub.Desktop.Views;

public partial class PlanEditDialog : Window
{
    public PlanEditDialog()
    {
        InitializeComponent();
        if (Application.Current.MainWindow is { IsVisible: true } owner) Owner = owner;
    }
    private void Save_Click(object s, RoutedEventArgs e)
    {
        var isValid = ((PlanEditViewModel)DataContext).Validate();
        if (isValid && !Validation.GetHasError(PriceInput) && !Validation.GetHasError(PeriodInput)) DialogResult = true;
    }
}

using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using SubHub.Desktop.Services;
using SubHub.Desktop.ViewModels;
using SubHub.Desktop.Views;
// Views/LoginWindow.xaml.cs
namespace SubHub.Desktop.Views;

public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => ((LoginViewModel)DataContext).Succeeded += () => DialogResult = true;
    }
    private void Pwd_PasswordChanged(object s, RoutedEventArgs e) => ((LoginViewModel)DataContext).Password = Pwd.Password;
}

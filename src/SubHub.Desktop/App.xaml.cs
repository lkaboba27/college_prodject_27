using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using SubHub.Desktop.Services;
using SubHub.Desktop.ViewModels;
using SubHub.Desktop.Views;
// App.xaml.cs

namespace SubHub.Desktop;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var culture = System.Globalization.CultureInfo.GetCultureInfo("ru-RU");
        System.Globalization.CultureInfo.CurrentCulture = culture;
        System.Globalization.CultureInfo.CurrentUICulture = culture;
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(System.Windows.Markup.XmlLanguage.GetLanguage(culture.IetfLanguageTag)));
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show(args.Exception.Message, "SubHub Admin", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };
        var sc = new ServiceCollection();
        var baseUrl = Environment.GetEnvironmentVariable("SUBHUB_API_URL") ?? "http://127.0.0.1:5080/";
        sc.AddSingleton(new ApiClient(baseUrl.TrimEnd('/') + "/"));
        sc.AddTransient<LoginViewModel>(); sc.AddTransient<MainViewModel>();
        sc.AddTransient<DashboardViewModel>(); sc.AddTransient<SubscriptionsViewModel>();
        sc.AddTransient<ServicesViewModel>(); sc.AddTransient<UsersViewModel>();
        sc.AddTransient<ReportsViewModel>(); sc.AddTransient<AuditViewModel>();
        Services = sc.BuildServiceProvider();

        var login = new LoginWindow { DataContext = Services.GetRequiredService<LoginViewModel>() };
        if (login.ShowDialog() == true)
        {
            var main = new MainWindow { DataContext = Services.GetRequiredService<MainViewModel>() };
            MainWindow = main;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            main.Show();
        }
        else Shutdown();
    }
}

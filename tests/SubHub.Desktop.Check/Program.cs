using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Threading;
using ClosedXML.Excel;
using SubHub.Desktop.Services;
using SubHub.Desktop.ViewModels;
using SubHub.Desktop.Views;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length != 3) return 2;
        var culture = CultureInfo.GetCultureInfo("ru-RU");
        CultureInfo.CurrentCulture = culture;
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(culture.IetfLanguageTag)));
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("/SubHub.Desktop;component/Themes/Styles.xaml", UriKind.Relative)
        });
        app.Dispatcher.InvokeAsync(async () =>
        {
            try
            {
                var password = System.IO.File.ReadAllText(System.IO.Path.Combine(args[2], "demo-password.key")).Trim();
                await Check(args[0], args[1], password);
                app.Shutdown(0);
            }
            catch (Exception error) { Console.Error.WriteLine(error); app.Shutdown(1); }
        });
        return app.Run();
    }

    private static async Task Check(string baseUrl, string workbookPath, string password)
    {
        var api = new ApiClient(baseUrl);
        var loginView = new LoginWindow { DataContext = new LoginViewModel(api) };
        Require(loginView.FindName("Pwd") is PasswordBox, "Password field missing");
        try
        {
            await api.LoginAsync("ivanov@subhub.test", password);
            throw new Exception("WPF client admitted a user role");
        }
        catch (InvalidOperationException error) when (error.Message == "Доступ только для администраторов") { }
        Require(await api.LoginAsync("admin@subhub.local", password), "Admin login failed");
        Console.WriteLine("PASS T13b WPF client role restriction and admin sign-in client");

        var dashboard = new DashboardViewModel(api);
        await dashboard.LoadAsync();
        var subscriptions = new SubscriptionsViewModel(api);
        await subscriptions.LoadAsync();
        var services = new ServicesViewModel(api);
        await services.LoadAsync();
        var users = new UsersViewModel(api);
        await users.LoadAsync();
        var reports = new ReportsViewModel(api);
        await reports.LoadAsync();
        var audit = new AuditViewModel(api);
        await audit.LoadAsync();
        Require(dashboard.Error == "" && dashboard.Data?.ActiveSubs > 0 && dashboard.RevenueSeries.Length > 0 && dashboard.TopSeries.Length > 0,
            "Dashboard did not populate KPIs and graphs");
        Require(subscriptions.Items.Count > 0 && services.Services.Count > 0 && users.Items.Count > 0 && reports.Top.Count > 0, "Admin view data missing");
        var views = new (UserControl Control, object Model)[]
        {
            (new DashboardView(), dashboard), (new SubscriptionsView(), subscriptions), (new ServicesView(), services),
            (new UsersView(), users), (new ReportsView(), reports), (new AuditView(), audit)
        };
        foreach (var (control, model) in views)
        {
            control.DataContext = model;
            control.Measure(new Size(1000, 690));
            control.Arrange(new Rect(0, 0, 1000, 690));
            control.UpdateLayout();
        }
        _ = new MainWindow();
        Console.WriteLine("PASS six WPF views loaded with live API data");

        var plan = new PlanEditViewModel(1, "КиноСтрим", null) { Name = "Проверка", Price = -1 };
        Require(!plan.Validate() && plan.GetErrors(nameof(plan.Price)).Any(), "The model accepted a negative price");
        var planDialog = new PlanEditDialog { DataContext = plan, ShowActivated = false, ShowInTaskbar = false, Opacity = 0 };
        planDialog.Show();
        try
        {
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var priceInput = (TextBox)planDialog.FindName("PriceInput");
            Require(Validation.GetHasError(priceInput), "The price field did not receive the validation error");
            priceInput.SetCurrentValue(TextBox.TextProperty, "0");
            priceInput.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            Require(plan.Price == 0 && plan.Validate(), "The price field failed to accept zero");
        }
        finally { planDialog.Close(); }
        var site = new ServiceEditDialog(services.Categories.ToList(), services.Selected);
        Require(site.Resources["HexToColor"] is HexToColorConverter && planDialog.FindName("PriceInput") is TextBox,
            "Dialog resources or price field missing");
        Console.WriteLine("PASS T14 WPF tariff validation and dialog resources");

        var page = await api.Subscriptions(null, null, null, 1, 250);
        ExcelExport.WriteWorkbook(workbookPath, "Подписки", page.Items, new()
        { ["ID"] = item => item.SubscriptionId, ["Email"] = item => item.Email, ["Цена"] = item => item.Price });
        using var workbook = new XLWorkbook(workbookPath);
        var sheet = workbook.Worksheet("Подписки");
        Require(sheet.LastRowUsed()?.RowNumber() == page.Total + 1, "Unexpected workbook row count");
        Require(sheet.Cell(2, 1).GetValue<int>() == page.Items[0].SubscriptionId, "Unexpected workbook data");
        Console.WriteLine($"PASS T19 XLSX reopened with {page.Total} subscription rows");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

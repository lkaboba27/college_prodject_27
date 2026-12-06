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
        await CheckPlanEditing(api);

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

    private static async Task CheckPlanEditing(ApiClient api)
    {
        var model = new ServicesViewModel(api);
        var view = new ServicesView { DataContext = model };
        var owner = new Window { Content = view, Width = 1180, Height = 650, ShowActivated = false, ShowInTaskbar = false, Opacity = 0 };
        var application = Application.Current;
        var previous = application.MainWindow;
        application.MainWindow = owner;
        owner.Show();
        try
        {
            var grid = (DataGrid)view.FindName("PlanGrid");
            var edit = (Button)view.FindName("EditPlanButton");
            Require(edit.Command is not null && !edit.IsEnabled, "Editing should be disabled before plans load");
            await model.LoadAsync();
            var service = model.Services.Single(s => s.Name == "ОблакоДиск");
            model.Selected = service;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var first = service.Plans![0];
            var target = service.Plans[1];
            Require(grid.SelectedItem is PlanDto selected && selected.PlanId == first.PlanId && edit.IsEnabled,
                "Selecting a service did not highlight its first tariff and enable editing");

            grid.SetCurrentValue(DataGrid.SelectedItemProperty, target);
            Require(model.SelectedPlan?.PlanId == target.PlanId && edit.IsEnabled, "Tariff selection did not reach the edit command");
            var newPrice = target.Price + 0.50m;
            await RunEditor<PlanEditDialog>(edit, dialog =>
            {
                Require(dialog.DataContext is PlanEditViewModel editModel && editModel.PlanId == target.PlanId,
                    "The edit command opened the wrong tariff");
                var input = (TextBox)dialog.FindName("PriceInput");
                input.SetCurrentValue(TextBox.TextProperty, newPrice.ToString(CultureInfo.CurrentCulture));
                input.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            }, "SavePlanButton");
            Require(model.SelectedPlan?.PlanId == target.PlanId, "Saving lost the selected tariff");
            var updated = (await api.Services()).Single(s => s.ServiceId == service.ServiceId);
            Require(updated.Plans!.Single(p => p.PlanId == target.PlanId).Price == newPrice &&
                    updated.Plans!.Single(p => p.PlanId == first.PlanId).Price == first.Price,
                "The new price was not saved to the selected tariff on the server");

            model.Search = service.Name;
            await model.LoadAsync();
            var newServiceName = "Тестовый сервис " + Guid.NewGuid().ToString("N")[..8];
            var addService = (Button)view.FindName("AddServiceButton");
            await RunEditor<ServiceEditDialog>(addService, dialog =>
            {
                var draft = (ServiceEditViewModel)dialog.DataContext;
                draft.Category = model.Categories.First(c => c.CategoryId == service.CategoryId);
                draft.Name = newServiceName;
            }, "SaveServiceButton");
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Require(model.Search == "" && model.Selected?.Name == newServiceName,
                "The newly created service was hidden by search or did not become selected");
            Require(model.SelectedPlan is null && !edit.IsEnabled, "Editing is enabled for a service without plans");
            Console.WriteLine("PASS WPF tariff: selected by default, edited the intended row, saved through API, disabled for an empty service.");

            var addedServiceId = model.Selected!.ServiceId;
            var addPlan = (Button)view.FindName("AddPlanButton");
            await RunEditor<PlanEditDialog>(addPlan, dialog =>
            {
                var draft = (PlanEditViewModel)dialog.DataContext;
                Require(draft.ServiceId == addedServiceId, "The add tariff form targets an earlier service");
                draft.Name = "Первый тариф";
                draft.Price = 399m;
            }, "SavePlanButton");
            Require(model.Selected?.ServiceId == addedServiceId && model.SelectedPlan?.Name == "Первый тариф" && edit.IsEnabled,
                "The first tariff of the new service was not selected");
            var addedPlanId = model.SelectedPlan!.PlanId;
            await RunEditor<PlanEditDialog>(edit, dialog =>
            {
                var draft = (PlanEditViewModel)dialog.DataContext;
                Require(draft.PlanId == addedPlanId, "The edit form opened a different tariff");
                draft.Price = 449.50m;
            }, "SavePlanButton");
            var added = (await api.Services()).Single(s => s.ServiceId == addedServiceId);
            Require(added.Plans!.Single(p => p.PlanId == addedPlanId).Price == 449.50m,
                "The price of the first tariff in a newly created service was not saved");
            Console.WriteLine("PASS WPF new service: created under a search filter, selected the service, added its first tariff and edited its price.");
        }
        finally
        {
            application.MainWindow = previous;
            owner.Close();
        }
    }

    private static async Task RunEditor<TWindow>(Button button, Action<TWindow> fill, string saveButtonName)
        where TWindow : Window
    {
        var command = button.Command as CommunityToolkit.Mvvm.Input.IAsyncRelayCommand
            ?? throw new InvalidOperationException("The editor button is missing its async command.");
        Exception? dialogError = null;
        var saved = false;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        timer.Tick += (_, _) =>
        {
            var dialog = Application.Current.Windows.OfType<TWindow>().FirstOrDefault(w => w.IsVisible);
            if (dialog is null) return;
            timer.Stop();
            try
            {
                fill(dialog);
                var save = (Button)dialog.FindName(saveButtonName);
                save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, save));
                saved = !dialog.IsVisible;
                Require(saved, "A valid editor stayed open after saving");
            }
            catch (Exception error)
            {
                dialogError = error;
                if (dialog.IsVisible) dialog.DialogResult = false;
            }
        };
        timer.Start();
        try { await command.ExecuteAsync(button.CommandParameter); }
        finally { timer.Stop(); }
        if (dialogError is not null) throw dialogError;
        Require(saved, "The editor button did not open a dialogue");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

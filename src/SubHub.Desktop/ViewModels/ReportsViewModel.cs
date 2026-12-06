using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using SubHub.Desktop.Services;
using SubHub.Desktop.Themes;
using SubHub.Desktop.ViewModels;
using SubHub.Desktop.Views;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
// ViewModels/ReportsViewModel.cs
namespace SubHub.Desktop.ViewModels;

public partial class ReportsViewModel(ApiClient api) : ObservableObject, ILoadable
{
    [ObservableProperty] private DateTime _from = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-5);
    [ObservableProperty] private DateTime _to = DateTime.Today;
    [ObservableProperty] private int _tab;                                   // 0 выручка, 1 топ сервисов, 2 статусы
    public ObservableCollection<RevenuePoint> Rows { get; } = new();
    public ObservableCollection<TopService> Top { get; } = new();
    public ObservableCollection<StatusCount> Statuses { get; } = new();
    [ObservableProperty] private ISeries[] _series = Array.Empty<ISeries>();
    [ObservableProperty] private Axis[] _xAxes = Array.Empty<Axis>();
    public Axis[] YAxes { get; } = [ChartStyle.Axis()];
    public Axis[] TopXAxes { get; } = [ChartStyle.Axis()];
    [ObservableProperty] private Axis[] _topYAxes = Array.Empty<Axis>();
    [ObservableProperty] private ISeries[] _topSeries = Array.Empty<ISeries>();
    public decimal TotalRevenue => Rows.Sum(r => r.Revenue);
    public int TotalPayments => Rows.Sum(r => r.PaymentsCount);
    public decimal AvgCheck => TotalPayments == 0 ? 0 : Math.Round(TotalRevenue / TotalPayments);

    public async Task LoadAsync()
    {
        var ru = new System.Globalization.CultureInfo("ru-RU");
        var data = await api.Revenue(DateOnly.FromDateTime(From), DateOnly.FromDateTime(To).AddDays(1));
        Rows.Clear(); foreach (var r in data) Rows.Add(r);
        Series = new ISeries[] { new LineSeries<decimal> { Values = data.Select(r => r.Revenue).ToArray(), GeometrySize = 8, Name = "Выручка",
            Stroke = ChartStyle.AccentStroke, Fill = ChartStyle.AccentFill, GeometryFill = ChartStyle.Accent, GeometryStroke = null } };
        XAxes = [ChartStyle.Axis(data.Select(r => r.Month.ToString("MMM yy", ru)).ToArray())];

        var top = await api.TopServices();
        Top.Clear(); foreach (var t in top) Top.Add(t);
        TopSeries = new ISeries[] { new RowSeries<int> { Values = top.Select(t => t.ActiveSubs).ToArray(), Name = "Активных",
            Fill = ChartStyle.Accent } };
        TopYAxes = [ChartStyle.Axis(top.Select(t => t.Name).ToArray())];

        Statuses.Clear(); foreach (var s in await api.StatusSummary()) Statuses.Add(s);
        OnPropertyChanged(nameof(TotalRevenue)); OnPropertyChanged(nameof(TotalPayments)); OnPropertyChanged(nameof(AvgCheck));
    }

    [RelayCommand] private Task Build() => LoadAsync();

    [RelayCommand]
    private void ExportExcel()
    {
        var ru = new System.Globalization.CultureInfo("ru-RU");
        switch (Tab)
        {
            case 0: ExcelExport.Save("Выручка", Rows.ToList(), new()
                { ["Месяц"] = r => r.Month.ToString("MMMM yyyy", ru), ["Выручка, ₽"] = r => r.Revenue, ["Платежей"] = r => r.PaymentsCount }); break;
            case 1: ExcelExport.Save("Топ сервисов", Top.ToList(), new()
                { ["Сервис"] = t => t.Name, ["Активных подписок"] = t => t.ActiveSubs, ["Выручка, ₽"] = t => t.TotalRevenue }); break;
            default: ExcelExport.Save("Статусы", Statuses.ToList(), new()
                { ["Статус"] = s => s.StatusText, ["Количество"] = s => s.Count }); break;
        }
    }
}

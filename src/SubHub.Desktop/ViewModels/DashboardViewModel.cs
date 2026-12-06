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
// ViewModels/DashboardViewModel.cs
using LiveChartsCore; using LiveChartsCore.SkiaSharpView; using LiveChartsCore.SkiaSharpView.Painting; using SkiaSharp;

namespace SubHub.Desktop.ViewModels;

public partial class DashboardViewModel(ApiClient api) : ObservableObject, ILoadable
{
    [ObservableProperty] private DashboardDto? _data;
    [ObservableProperty] private ISeries[] _revenueSeries = Array.Empty<ISeries>();
    [ObservableProperty] private Axis[] _revenueX = Array.Empty<Axis>();
    public Axis[] RevenueY { get; } = [ChartStyle.Axis()];
    [ObservableProperty] private ISeries[] _topSeries = Array.Empty<ISeries>();
    [ObservableProperty] private bool _busy;
    [ObservableProperty] private string _error = "";

    public async Task LoadAsync()
    {
        Busy = true; Error = "";
        try
        {
            Data = await api.Dashboard();
            RevenueSeries = new ISeries[] { new ColumnSeries<decimal> { Values = Data.Revenue.Select(r => r.Revenue).ToArray(),
                Fill = ChartStyle.Accent, Rx = 4, Ry = 4, Name = "Выручка" } };
            RevenueX = [ChartStyle.Axis(Data.Revenue.Select(r => r.Month.ToString("MMM", new System.Globalization.CultureInfo("ru-RU"))).ToArray())];
            TopSeries = Data.TopServices.Take(5).Select(t => (ISeries)new PieSeries<int> { Values = new[] { t.ActiveSubs }, Name = t.Name,
                Fill = new SolidColorPaint(SKColor.Parse(t.Color)), InnerRadius = 55 }).ToArray();
        }
        catch (Exception ex) { Error = ex.Message; }
        finally { Busy = false; }
    }

    [RelayCommand] private Task Refresh() => LoadAsync();
    [RelayCommand] private async Task RunMaintenance() { await api.RunMaintenance(); await LoadAsync(); }
}

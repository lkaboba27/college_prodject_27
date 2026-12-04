using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using SubHub.Desktop.Services;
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
                Fill = new SolidColorPaint(SKColor.Parse("#4F46E5")), Rx = 4, Ry = 4, Name = "Выручка" } };
            RevenueX = new[] { new Axis { Labels = Data.Revenue.Select(r => r.Month.ToString("MMM", new System.Globalization.CultureInfo("ru-RU"))).ToArray(),
                LabelsPaint = new SolidColorPaint(SKColors.Gray) } };
            TopSeries = Data.TopServices.Take(5).Select(t => (ISeries)new PieSeries<int> { Values = new[] { t.ActiveSubs }, Name = t.Name,
                Fill = new SolidColorPaint(SKColor.Parse(t.Color)), InnerRadius = 55 }).ToArray();
        }
        catch (Exception ex) { Error = ex.Message; }
        finally { Busy = false; }
    }

    [RelayCommand] private Task Refresh() => LoadAsync();
    [RelayCommand] private async Task RunMaintenance() { await api.RunMaintenance(); await LoadAsync(); }
}

using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using SubHub.Desktop.Services;
using SubHub.Desktop.ViewModels;
using SubHub.Desktop.Views;
// Services/HexToColorConverter.cs
namespace SubHub.Desktop.Services;

public class HexToColorConverter : System.Windows.Data.IValueConverter
{
    public object Convert(object v, Type t, object p, System.Globalization.CultureInfo c)
    { try { return (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString((string)v); } catch { return System.Windows.Media.Colors.Gray; } }
    public object ConvertBack(object v, Type t, object p, System.Globalization.CultureInfo c) => throw new NotSupportedException();
}

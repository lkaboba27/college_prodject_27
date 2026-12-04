using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;
using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using SubHub.Desktop.Services;
using SubHub.Desktop.ViewModels;
using SubHub.Desktop.Views;
// ViewModels/ServiceEditViewModel.cs
namespace SubHub.Desktop.ViewModels;

public partial class ServiceEditViewModel : ObservableValidator
{
    public List<CategoryDto> Categories { get; }
    public string Title { get; }
    [ObservableProperty][NotifyDataErrorInfo][Required(ErrorMessage = "Выберите категорию")] private CategoryDto? _category;
    [ObservableProperty][NotifyDataErrorInfo][Required(ErrorMessage = "Введите название")][MaxLength(150)] private string _name = "";
    [ObservableProperty] private string _description = "";
    [ObservableProperty][NotifyDataErrorInfo][RegularExpression("^#[0-9A-Fa-f]{6}$", ErrorMessage = "Цвет в формате #RRGGBB")] private string _color = "#4F46E5";
    [ObservableProperty] private bool _isActive = true;

    public ServiceEditViewModel(List<CategoryDto> categories, ServiceDto? s)
    {
        Categories = categories;
        Title = s is null ? "Сервис — добавление" : "Сервис — изменение";
        if (s is not null) { Category = categories.FirstOrDefault(c => c.CategoryId == s.CategoryId); Name = s.Name;
                             Description = s.Description ?? ""; Color = s.Color; IsActive = s.IsActive; }
    }
    public bool Validate() { ValidateAllProperties(); return !HasErrors; }
    public ServiceUpsert ToUpsert() => new(Category!.CategoryId, Name.Trim(), Description, Color, IsActive);
}

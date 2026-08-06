using EscanerVC_App.Helpers;
using EscanerVC_App.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EscanerVC_App.Views;

public sealed partial class ConfiguracionPage : Page
{
    public ConfiguracionViewModel ViewModel { get; }

    public ConfiguracionPage()
    {
        ViewModel = App.Services.GetRequiredService<ConfiguracionViewModel>();
        InitializeComponent();
    }

    private async void CargarClp_Click(object sender, RoutedEventArgs e)
    {
        var ruta = await PickerHelper.PickFileAsync(".xls", ".xlsx");
        if (ruta is not null)
        {
            ViewModel.CargarClp(ruta);
        }
    }

    private async void CargarShu_Click(object sender, RoutedEventArgs e)
    {
        var ruta = await PickerHelper.PickFileAsync(".xls", ".xlsx");
        if (ruta is not null)
        {
            ViewModel.CargarShu(ruta);
        }
    }

    private async void CargarReporte_Click(object sender, RoutedEventArgs e)
    {
        var ruta = await PickerHelper.PickFileAsync(".xls", ".xlsx");
        if (ruta is not null)
        {
            ViewModel.CargarReporte(ruta);
        }
    }

    private async void CargarBase_Click(object sender, RoutedEventArgs e)
    {
        var ruta = await PickerHelper.PickFileAsync(".json");
        if (ruta is not null)
        {
            ViewModel.CargarBase(ruta);
        }
    }

    private string MostrarRuta(string ruta) => string.IsNullOrEmpty(ruta) ? "No seleccionado" : ruta;

    private string FormatoRegistros(int total) => $"Registros en el índice: {total:N0}";

    private string FormatoUltimaActualizacion(string valor) => $"Última actualización: {valor}";

    private bool NoEsta(bool valor) => !valor;

    private Visibility TieneTexto(string? texto) => string.IsNullOrEmpty(texto) ? Visibility.Collapsed : Visibility.Visible;
}

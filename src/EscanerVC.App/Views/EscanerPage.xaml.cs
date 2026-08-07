using EscanerVC_App.Helpers;
using EscanerVC_App.Services;
using EscanerVC_App.ViewModels;
using EscanerVC_App.Views.Dialogs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace EscanerVC_App.Views;

public sealed partial class EscanerPage : Page
{
    public EscanerViewModel ViewModel { get; }

    public EscanerPage()
    {
        ViewModel = App.Services.GetRequiredService<EscanerViewModel>();
        InitializeComponent();
    }

    private void CodigoBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter && ViewModel.BuscarCommand.CanExecute(null))
        {
            ViewModel.BuscarCommand.Execute(null);
        }
    }

    private async void ExportarReporte_Click(object sender, RoutedEventArgs e)
    {
        var carpeta = await PickerHelper.PickFolderAsync();
        if (carpeta is null)
        {
            return;
        }

        var logoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Logo.png");
        var (pdfOk, excelOk) = await ViewModel.ExportarReporteAsync(carpeta, File.Exists(logoPath) ? logoPath : null);

        await MostrarMensaje(
            pdfOk && excelOk ? "Reporte exportado" : "Exportación incompleta",
            pdfOk && excelOk
                ? "Se generaron el PDF y el Excel correctamente."
                : $"PDF: {(pdfOk ? "OK" : "falló")} — Excel: {(excelOk ? "OK" : "falló")}");
    }

    private Task<ContentDialogResult> MostrarMensaje(string titulo, string mensaje) =>
        new ContentDialog { Title = titulo, Content = mensaje, CloseButtonText = "Aceptar", XamlRoot = XamlRoot }.ShowAsync().AsTask();

    private Visibility TieneTexto(string? texto) => string.IsNullOrEmpty(texto) ? Visibility.Collapsed : Visibility.Visible;

    private bool HayResultados(int count) => count > 0;

    private async void VerificarBase_Click(object sender, RoutedEventArgs e)
    {
        if (!ViewModel.BaseDatosCargada)
        {
            await MostrarMensaje("Base de Datos Requerida",
                "Debe cargar primero la base de datos general para poder verificar items faltantes.\n\n" +
                "Vaya a Configuración > Cargar Archivo Base para seleccionar el archivo JSON.");
            return;
        }

        if (ViewModel.Resultados.Count == 0)
        {
            await MostrarMensaje("Verificación", "No hay resultados del escaneo actual para verificar.");
            return;
        }

        var itemsFaltantes = ViewModel.ObtenerItemsFaltantesActuales();
        if (itemsFaltantes.Count == 0)
        {
            await MostrarMensaje("Verificación", "Todos los items del escaneo actual están en la base de datos.");
            return;
        }

        var infoPorItem = ViewModel.ObtenerFilaReportePorItem();
        var selector = new MissingItemsSelectorDialog(itemsFaltantes, infoPorItem) { XamlRoot = XamlRoot };
        if (await selector.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        var captura = new CaptureItemsDialog(selector.ItemsSeleccionados, infoPorItem) { XamlRoot = XamlRoot };
        if (await captura.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        foreach (var item in selector.ItemsSeleccionados)
        {
            var info = infoPorItem.GetValueOrDefault(item, new EscanerVC.Core.Services.ExcelIndexService.FilaReporte("", "", "", ""));
            ViewModel.GuardarItemCapturado(item, captura.DatosCapturados[item], info.Norma, info.Descripcion);
        }

        await MostrarMensaje("Procesamiento Completado",
            $"Se procesaron {selector.ItemsSeleccionados.Count} items faltantes.\n\n" +
            "Los datos se guardaron en la base de datos general y en el archivo de Tipos de Proceso.");
    }

    private async void EditarItems_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.Resultados.Count == 0)
        {
            return;
        }

        var infoPorItem = ViewModel.ObtenerFilaReportePorItem();
        var items = ViewModel.Resultados.Select(r => r.Item).ToList();
        var editor = new ItemEditorDialog(items, infoPorItem)
        {
            XamlRoot = XamlRoot,
            RequestedTheme = App.Services.GetRequiredService<ThemeService>().CurrentElementTheme,
        };

        if (await editor.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        var cambios = ViewModel.GuardarEdicionesDeItems(editor.Ediciones);
        if (cambios > 0)
        {
            CodigoBox.Focus(FocusState.Programmatic);
        }
    }
}

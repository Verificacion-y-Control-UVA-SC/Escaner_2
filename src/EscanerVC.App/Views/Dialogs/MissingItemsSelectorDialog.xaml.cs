using System.Collections.ObjectModel;
using EscanerVC.Core.Services;
using EscanerVC_App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EscanerVC_App.Views.Dialogs;

/// <summary>
/// Checklist de items faltantes para elegir cuáles capturar. Equivale a
/// mostrar_selector_items_individual en Escaner_1_0_1a.py.
/// </summary>
public sealed partial class MissingItemsSelectorDialog : ContentDialog
{
    public ObservableCollection<SelectableMissingItem> Items { get; } = new();
    public List<string> ItemsSeleccionados { get; private set; } = new();

    public MissingItemsSelectorDialog(IReadOnlyList<string> itemsFaltantes, IReadOnlyDictionary<string, ExcelIndexService.FilaReporte> infoPorItem)
    {
        InitializeComponent();

        InfoTextBlock.Text = $"{itemsFaltantes.Count} items faltantes - Selecciona los que deseas capturar:";
        foreach (var item in itemsFaltantes)
        {
            var info = infoPorItem.GetValueOrDefault(item, new ExcelIndexService.FilaReporte("", "", "", ""));
            Items.Add(new SelectableMissingItem(item, info.Norma, info.Descripcion));
        }
        ActualizarContador();
    }

    private void SeleccionarTodos_Click(object sender, RoutedEventArgs e)
    {
        foreach (var i in Items)
        {
            i.IsSelected = true;
        }
        ActualizarContador();
    }

    private void DeseleccionarTodos_Click(object sender, RoutedEventArgs e)
    {
        foreach (var i in Items)
        {
            i.IsSelected = false;
        }
        ActualizarContador();
    }

    private void Checkbox_Changed(object sender, RoutedEventArgs e) => ActualizarContador();

    private void ActualizarContador() =>
        ContadorTextBlock.Text = $"Seleccionados: {Items.Count(i => i.IsSelected)}";

    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        ItemsSeleccionados = Items.Where(i => i.IsSelected).Select(i => i.Item).ToList();
        if (ItemsSeleccionados.Count == 0)
        {
            AdvertenciaTextBlock.Visibility = Visibility.Visible;
            args.Cancel = true;
        }
    }
}

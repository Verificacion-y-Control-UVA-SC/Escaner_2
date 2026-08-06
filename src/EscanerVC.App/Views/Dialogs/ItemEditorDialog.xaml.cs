using EscanerVC.Core.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EscanerVC_App.Views.Dialogs;

/// <summary>
/// Editor del Tipo de Proceso y Criterio de los items del último escaneo. Port de
/// abrir_editor_items/guardar_cambios_items en Escaner_1_0_1a.py.
///
/// Simplificación deliberada de UI: el original alterna entre un OptionMenu y un Entry
/// de texto libre para "Criterio" (con un valor sentinela "INGRESAR TEXTO"); aquí se usa
/// un ComboBox editable (IsEditable=true), que permite lo mismo — elegir de la lista o
/// escribir cualquier texto — sin el valor sentinela ni el manejo manual de teclas.
/// </summary>
public sealed partial class ItemEditorDialog : ContentDialog
{
    private static readonly string[] TiposProceso = { "CUMPLE", "ADHERIBLE", "COSTURA", "SIN NORMA", "" };
    private static readonly string[] Criterios =
    {
        "CUMPLE", "REVISADO", "INSTRUCCIONES DE CUIDADO", "INSUMOS", "PAIS DE ORIGEN",
        "TALLA", "IMPORTADOR", "MARCA", "EDAD RECOMENDADA", "",
    };

    private readonly List<(string Item, ComboBox TipoCombo, ComboBox CriterioCombo)> _filas = new();

    public Dictionary<string, (string NuevoTipo, string NuevoCriterio)> Ediciones { get; } = new();

    public ItemEditorDialog(IReadOnlyList<string> items, IReadOnlyDictionary<string, ExcelIndexService.FilaReporte> infoPorItem)
    {
        InitializeComponent();
        foreach (var item in items.Distinct())
        {
            var info = infoPorItem.GetValueOrDefault(item, new ExcelIndexService.FilaReporte("", "", "", ""));
            AgregarFila(item, info.TipoProceso, info.Criterio);
        }
    }

    private void AgregarFila(string item, string tipoActual, string criterioActual)
    {
        var fila = new Grid();
        fila.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        fila.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
        fila.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var itemLabel = new TextBlock { Text = item, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };

        var tipoCombo = new ComboBox { ItemsSource = TiposProceso, Width = 150 };
        tipoCombo.SelectedItem = TiposProceso.Contains(tipoActual) ? tipoActual : "";

        var criterioCombo = new ComboBox { ItemsSource = Criterios, IsEditable = true, Width = 260 };
        criterioCombo.Text = criterioActual;
        if (Criterios.Contains(criterioActual))
        {
            criterioCombo.SelectedItem = criterioActual;
        }

        Grid.SetColumn(itemLabel, 0);
        Grid.SetColumn(tipoCombo, 1);
        Grid.SetColumn(criterioCombo, 2);
        fila.Children.Add(itemLabel);
        fila.Children.Add(tipoCombo);
        fila.Children.Add(criterioCombo);

        ItemsPanel.Children.Add(fila);
        _filas.Add((item, tipoCombo, criterioCombo));
    }

    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        Ediciones.Clear();
        foreach (var (item, tipoCombo, criterioCombo) in _filas)
        {
            var nuevoTipo = tipoCombo.SelectedItem as string ?? "";
            var nuevoCriterio = (criterioCombo.Text ?? "").Trim().ToUpperInvariant();
            Ediciones[item] = (nuevoTipo, nuevoCriterio);
        }
    }
}

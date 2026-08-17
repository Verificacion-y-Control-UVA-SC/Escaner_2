using EscanerVC.Core.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EscanerVC_App.Views.Dialogs;

/// <summary>
/// Formulario dinámico (los campos cambian según la NOM del item) con navegación entre
/// los items seleccionados; lo ya escrito se mantiene al cambiar de item. Equivale a
/// mostrar_ventana_captura_datos/navegar_item/crear_formulario_item_preservado en
/// Escaner_1_0_1a.py.
/// </summary>
public sealed partial class CaptureItemsDialog : ContentDialog
{
    private readonly List<string> _items;
    private readonly IReadOnlyDictionary<string, ExcelIndexService.FilaReporte> _infoPorItem;
    private readonly Dictionary<string, Dictionary<string, string>> _datosCapturados = new();
    private int _indiceActual;

    public IReadOnlyDictionary<string, Dictionary<string, string>> DatosCapturados => _datosCapturados;

    public CaptureItemsDialog(IReadOnlyList<string> items, IReadOnlyDictionary<string, ExcelIndexService.FilaReporte> infoPorItem)
    {
        InitializeComponent();
        _items = items.ToList();
        _infoPorItem = infoPorItem;
        foreach (var item in _items)
        {
            _datosCapturados[item] = new Dictionary<string, string>();
        }
        MostrarItemActual();
    }

    private void MostrarItemActual()
    {
        var item = _items[_indiceActual];
        var info = _infoPorItem.GetValueOrDefault(item, new ExcelIndexService.FilaReporte("", "", "", ""));

        NavegacionTextBlock.Text = $"Item {_indiceActual + 1} de {_items.Count}";
        ItemTitleTextBlock.Text = $"Item: {item}";

        var partesInfo = new List<string>();
        if (!string.IsNullOrWhiteSpace(info.Descripcion))
        {
            partesInfo.Add($"Desc: {info.Descripcion}");
        }
        if (!string.IsNullOrWhiteSpace(info.Norma))
        {
            partesInfo.Add($"NOM: {info.Norma}");
        }
        InfoTextBlock.Text = string.Join(" | ", partesInfo);

        AnteriorButton.IsEnabled = _indiceActual > 0;
        SiguienteButton.IsEnabled = _indiceActual < _items.Count - 1;

        CamposPanel.Children.Clear();
        var campos = NomFieldCatalog.ObtenerCamposPorNom(info.Norma);
        var datosItem = _datosCapturados[item];

        foreach (var (campo, placeholder) in campos)
        {
            var label = new TextBlock
            {
                Text = campo.Trim() + ":",
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 10, 0, 2),
            };
            var box = new TextBox { PlaceholderText = placeholder };
            if (datosItem.TryGetValue(campo, out var valorPrevio))
            {
                box.Text = valorPrevio;
            }
            box.TextChanged += (_, _) => datosItem[campo] = box.Text;

            CamposPanel.Children.Add(label);
            CamposPanel.Children.Add(box);
        }
    }

    private void Anterior_Click(object sender, RoutedEventArgs e)
    {
        if (_indiceActual > 0)
        {
            _indiceActual--;
            MostrarItemActual();
        }
    }

    private void Siguiente_Click(object sender, RoutedEventArgs e)
    {
        if (_indiceActual < _items.Count - 1)
        {
            _indiceActual++;
            MostrarItemActual();
        }
    }
}

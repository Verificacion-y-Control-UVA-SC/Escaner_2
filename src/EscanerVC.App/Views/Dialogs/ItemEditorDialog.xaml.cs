using EscanerVC.Core.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.System;

namespace EscanerVC_App.Views.Dialogs;

/// <summary>
/// Editor del Tipo de Proceso y Criterio de los items del último escaneo. Port de
/// abrir_editor_items/guardar_cambios_items en Escaner_1_0_1a.py.
///
/// Simplificación deliberada de UI: el original alterna entre un OptionMenu y un Entry
/// de texto libre para "Criterio" (con un valor sentinela "INGRESAR TEXTO" dentro de la
/// misma lista); aquí cada fila tiene un botón de lista (MenuFlyout) siempre visible más
/// un botón de lápiz que abre un Flyout con un TextBox para escribir un valor libre — el
/// desplegable nunca se reemplaza/oculta, solo cambia el texto que muestra.
///
/// Los desplegables usan Button+MenuFlyout en vez de ComboBox porque ComboBox recorta su
/// propio menú cuando queda dentro del ScrollViewer de esta lista (bug conocido de WinUI3:
/// el popup calcula el espacio disponible contra el viewport del ScrollViewer padre en vez
/// del área de la ventana). MenuFlyout no tiene ese problema.
/// </summary>
public sealed partial class ItemEditorDialog : ContentDialog
{
    private static readonly string[] TiposProceso = { "CUMPLE", "ADHERIBLE", "COSTURA", "SIN NORMA", "" };
    private static readonly string[] Criterios =
    {
        "CUMPLE", "REVISADO", "INSTRUCCIONES DE CUIDADO", "INSUMOS", "PAIS DE ORIGEN",
        "TALLA", "IMPORTADOR", "MARCA", "EDAD RECOMENDADA", "",
    };

    private sealed class FilaEditor
    {
        public required string Item;
        public required FrameworkElement Contenedor;
        public required Button TipoBoton;
        public required Button CriterioBoton;
    }

    private readonly List<FilaEditor> _filas = new();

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

        var tipoInicial = TiposProceso.Contains(tipoActual) ? tipoActual : "";
        var tipoBoton = CrearBotonDesplegable(TiposProceso, tipoInicial, 150);

        // El boton de Criterio muestra el valor tal cual venga, este o no en la lista de
        // opciones conocidas (CrearBotonDesplegable no valida contra `opciones`, solo la
        // usa para poblar el menu) -- asi un valor libre entrado antes tambien se ve aqui.
        var criterioBoton = CrearBotonDesplegable(Criterios, criterioActual, 190);
        var criterioAlternar = CrearBotonTextoLibre(criterioBoton);

        var criterioPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        criterioPanel.Children.Add(criterioBoton);
        criterioPanel.Children.Add(criterioAlternar);

        Grid.SetColumn(itemLabel, 0);
        Grid.SetColumn(tipoBoton, 1);
        Grid.SetColumn(criterioPanel, 2);
        fila.Children.Add(itemLabel);
        fila.Children.Add(tipoBoton);
        fila.Children.Add(criterioPanel);

        ItemsPanel.Children.Add(fila);

        _filas.Add(new FilaEditor
        {
            Item = item,
            Contenedor = fila,
            TipoBoton = tipoBoton,
            CriterioBoton = criterioBoton,
        });
    }

    /// <summary>
    /// Boton de lapiz fijo junto al desplegable de Criterio: abre un Flyout con un
    /// TextBox para escribir un valor libre, sin ocultar ni reemplazar el desplegable.
    /// </summary>
    private static Button CrearBotonTextoLibre(Button criterioBoton)
    {
        var boton = new Button
        {
            Content = new FontIcon { Glyph = "\uE70F", FontSize = 14 },
            Width = 34,
            Margin = new Thickness(6, 0, 0, 0),
        };
        ToolTipService.SetToolTip(boton, "Ingresar texto libre");

        var texto = new TextBox { Width = 220, PlaceholderText = "Texto libre para Criterio..." };
        var aceptar = new Button { Content = "Usar", Margin = new Thickness(6, 0, 0, 0) };
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Padding = new Thickness(4) };
        panel.Children.Add(texto);
        panel.Children.Add(aceptar);

        var flyout = new Flyout { Content = panel };

        void Confirmar()
        {
            var valor = texto.Text.Trim().ToUpperInvariant();
            criterioBoton.Tag = valor;
            ((TextBlock)((StackPanel)criterioBoton.Content).Children[0]).Text = FormatearValor(valor);
            flyout.Hide();
        }

        aceptar.Click += (s, e) => Confirmar();
        texto.KeyDown += (s, e) =>
        {
            if (e.Key == VirtualKey.Enter)
            {
                Confirmar();
            }
        };
        flyout.Opened += (s, e) =>
        {
            texto.Text = (string)(criterioBoton.Tag ?? "");
            texto.SelectAll();
            texto.Focus(FocusState.Programmatic);
        };

        boton.Flyout = flyout;
        return boton;
    }

    private static Button CrearBotonDesplegable(string[] opciones, string valorInicial, double width)
    {
        var texto = new TextBlock { Text = FormatearValor(valorInicial), TextTrimming = TextTrimming.CharacterEllipsis };
        var chevron = new FontIcon { Glyph = "", FontSize = 10, Margin = new Thickness(6, 0, 0, 0) };
        var contenido = new StackPanel { Orientation = Orientation.Horizontal };
        contenido.Children.Add(texto);
        contenido.Children.Add(chevron);

        var boton = new Button
        {
            Content = contenido,
            Width = width,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Tag = valorInicial,
        };

        var flyout = new MenuFlyout { Placement = FlyoutPlacementMode.Bottom };
        foreach (var opcion in opciones)
        {
            var opcionCapturada = opcion;
            var flyoutItem = new MenuFlyoutItem { Text = FormatearValor(opcion) };
            flyoutItem.Click += (s, e) =>
            {
                boton.Tag = opcionCapturada;
                texto.Text = FormatearValor(opcionCapturada);
            };
            flyout.Items.Add(flyoutItem);
        }
        boton.Flyout = flyout;
        return boton;
    }

    private static string FormatearValor(string valor) => string.IsNullOrEmpty(valor) ? "(sin valor)" : valor;

    private void BuscarBox_TextChanged(object sender, TextChangedEventArgs e) => FiltrarFilas();

    private void LimpiarBusqueda_Click(object sender, RoutedEventArgs e) => BuscarBox.Text = "";

    private void FiltrarFilas()
    {
        var busqueda = BuscarBox.Text.Trim().ToLowerInvariant();
        foreach (var fila in _filas)
        {
            fila.Contenedor.Visibility = string.IsNullOrEmpty(busqueda) || fila.Item.ToLowerInvariant().Contains(busqueda)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
    }

    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        Ediciones.Clear();
        foreach (var fila in _filas)
        {
            var nuevoTipo = (string)(fila.TipoBoton.Tag ?? "");
            var nuevoCriterio = (string)(fila.CriterioBoton.Tag ?? "");
            Ediciones[fila.Item] = (nuevoTipo, nuevoCriterio);
        }
    }
}

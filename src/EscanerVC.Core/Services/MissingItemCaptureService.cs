using System.Globalization;
using System.Text.Json.Nodes;
using ClosedXML.Excel;

namespace EscanerVC.Core.Services;

/// <summary>
/// Arma el registro completo de un item capturado a mano (el formulario dinámico según
/// la NOM) y lo guarda en la base de datos general y en la hoja "BaseDeEtiquetado" del
/// archivo de Tipos de Proceso. Equivale a guardar_datos_capturados/guardar_en_tipos_proceso
/// en Escaner_1_0_1a.py.
/// </summary>
public sealed class MissingItemCaptureService
{
    private const string HojaBaseDeEtiquetado = "BaseDeEtiquetado";

    // Mismo orden de columnas que datos_nuevo_item en el original.
    private static readonly string[] ColumnasBaseDeEtiquetado =
    {
        "EAN", "DESCRIPTION", "SALE PRICE", "COMPANY", "MODEL CODE", "MARCA", "CUIDADO",
        "CARACTERISTICAS", "MEDIDAS", "CONTENIDO", "MAGNITUD", "DENOMINACION", "LEYENDAS",
        "EDAD", "INSUMOS", "FORRO", "TALLA", "PAIS ORIGEN", "IMPORTADOR", "ITEM ESPAÑOL",
        "TYPE OF GOODS", "HS CODE", "NORMA", "CODIGO FORMATO", "TIPO DE ETIQUETA", "CLIENTE",
        "LOGO NOM", "CONTENIDO 2", "LISTA", "PAIS DE PROCEDENCIA", "NO DE INVENTARIO DE MEDICIÓN",
    };

    // Campos que se actualizan si el item ya existe en BaseDeEtiquetado. Mismo subconjunto
    // que el original: NORMA, CONTENIDO 2, LOGO NOM, etc. no se tocan al recapturar, igual
    // que en Python.
    private static readonly string[] CamposActualizables =
    {
        "MARCA", "CUIDADO", "CARACTERISTICAS", "MEDIDAS", "CONTENIDO", "DENOMINACION",
        "LEYENDAS", "EDAD ", "INSUMOS", "FORRO", "PAIS ORIGEN", "IMPORTADOR",
        "ITEM ESPAÑOL", "TYPE OF GOODS", "CODIGO FORMATO", "TIPO DE ETIQUETA", "CLIENTE",
    };

    /// <summary>
    /// Arma el registro completo para la base de datos general. Es el mismo armado de
    /// item_completo que hace guardar_datos_capturados.
    ///
    /// Dato curioso: en el diccionario original la clave "CONTENIDO" aparece dos veces
    /// (una con el valor capturado, otra más abajo con None), y en Python gana la última
    /// asignación — o sea que CONTENIDO siempre termina en null en la base general, no
    /// importa lo que haya escrito el usuario. Huele a bug de copy-paste, pero como el
    /// pedido fue portar el comportamiento tal cual, se deja así a propósito en vez de
    /// arreglarlo por atrás.
    /// </summary>
    public JsonObject ConstruirItemCompleto(
        string item, IReadOnlyDictionary<string, string> camposCapturados, string nomItem, string descripcionItem)
    {
        string? Campo(string clave) =>
            camposCapturados.TryGetValue(clave, out var v) && !string.IsNullOrWhiteSpace(v) ? v : null;

        JsonNode eanValue = long.TryParse(item, NumberStyles.Integer, CultureInfo.InvariantCulture, out var eanNumerico)
            ? JsonValue.Create(eanNumerico)
            : JsonValue.Create(item)!;

        return new JsonObject
        {
            ["EAN"] = eanValue,
            ["DESCRIPTION"] = string.IsNullOrEmpty(descripcionItem) ? null : descripcionItem,
            ["SALE PRICE"] = null,
            ["COMPANY"] = null,
            ["MODEL CODE"] = null,
            ["MARCA"] = Campo("MARCA"),
            ["CUIDADO"] = Campo("CUIDADO"),
            ["CARACTERISTICAS"] = Campo("CARACTERISTICAS"),
            ["MEDIDAS"] = Campo("MEDIDAS"),
            ["CONTENIDO"] = null, // null a propósito, ver nota arriba (bug heredado del original)
            ["MAGNITUD"] = null,
            ["DENOMINACION"] = Campo("DENOMINACION"),
            ["LEYENDAS"] = Campo("LEYENDAS"),
            ["EDAD "] = Campo("EDAD "),
            ["INSUMOS"] = Campo("INSUMOS"),
            ["FORRO"] = Campo("FORRO"),
            ["TALLA"] = null,
            ["PAIS ORIGEN"] = Campo("PAIS ORIGEN"),
            ["IMPORTADOR"] = Campo("IMPORTADOR"),
            ["ITEM ESPAÑOL"] = Campo("ITEM ESPAÑOL"),
            ["TYPE OF GOODS"] = Campo("TYPE OF GOODS"),
            ["HS CODE"] = null,
            ["NORMA"] = Campo("NORMA") ?? (string.IsNullOrEmpty(nomItem) ? null : nomItem),
            ["CODIGO FORMATO"] = Campo("CODIGO FORMATO"),
            ["TIPO DE ETIQUETA"] = Campo("TIPO DE ETIQUETA"),
            ["CLIENTE"] = Campo("CLIENTE"),
            ["LOGO NOM"] = 0,
            ["LISTA"] = null,
            ["PAIS DE PROCEDENCIA"] = Campo("PAIS ORIGEN"),
            ["NO DE INVENTARIO DE MEDICIÓN"] = null,
        };
    }

    /// <summary>
    /// Inserta o actualiza el item en la hoja "BaseDeEtiquetado" del archivo de Tipos de
    /// Proceso sin tocar las demás hojas del libro. A diferencia del editor de items,
    /// esta parte del original sí reescribía todas las hojas bien.
    /// </summary>
    public void GuardarEnBaseDeEtiquetado(
        string reportePath, string item, IReadOnlyDictionary<string, string> camposCapturados, string nomItem, string descripcionItem)
    {
        string Campo(string clave) => camposCapturados.TryGetValue(clave, out var v) ? v.Trim() : "";

        using var wb = new XLWorkbook(reportePath);
        var ws = wb.Worksheets.Contains(HojaBaseDeEtiquetado)
            ? wb.Worksheet(HojaBaseDeEtiquetado)
            : wb.Worksheets.Add(HojaBaseDeEtiquetado);

        if (ws.LastRowUsed() is null)
        {
            for (var c = 0; c < ColumnasBaseDeEtiquetado.Length; c++)
            {
                ws.Cell(1, c + 1).Value = ColumnasBaseDeEtiquetado[c];
            }
        }

        var columnaEan = Array.IndexOf(ColumnasBaseDeEtiquetado, "EAN") + 1;
        var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;

        var filaExistente = 0;
        for (var r = 2; r <= lastRow; r++)
        {
            if (ws.Cell(r, columnaEan).GetString().Trim() == item)
            {
                filaExistente = r;
                break;
            }
        }

        if (filaExistente == 0)
        {
            var nuevaFila = lastRow + 1;
            var valores = new Dictionary<string, string>
            {
                ["EAN"] = item,
                ["DESCRIPTION"] = descripcionItem,
                ["MARCA"] = Campo("MARCA"),
                ["CUIDADO"] = Campo("CUIDADO"),
                ["CARACTERISTICAS"] = Campo("CARACTERISTICAS"),
                ["MEDIDAS"] = Campo("MEDIDAS"),
                ["CONTENIDO"] = Campo("CONTENIDO"),
                ["DENOMINACION"] = Campo("DENOMINACION"),
                ["LEYENDAS"] = Campo("LEYENDAS"),
                ["EDAD"] = Campo("EDAD "),
                ["INSUMOS"] = Campo("INSUMOS"),
                ["FORRO"] = Campo("FORRO"),
                ["PAIS ORIGEN"] = Campo("PAIS ORIGEN"),
                ["IMPORTADOR"] = Campo("IMPORTADOR"),
                ["ITEM ESPAÑOL"] = Campo("ITEM ESPAÑOL"),
                ["TYPE OF GOODS"] = Campo("TYPE OF GOODS"),
                ["NORMA"] = nomItem,
                ["CODIGO FORMATO"] = Campo("CODIGO FORMATO"),
                ["TIPO DE ETIQUETA"] = Campo("TIPO DE ETIQUETA"),
                ["CLIENTE"] = Campo("CLIENTE"),
                ["CONTENIDO 2"] = Campo("CONTENIDO"),
            };
            for (var c = 0; c < ColumnasBaseDeEtiquetado.Length; c++)
            {
                ws.Cell(nuevaFila, c + 1).Value = valores.GetValueOrDefault(ColumnasBaseDeEtiquetado[c], "");
            }
        }
        else
        {
            foreach (var campo in CamposActualizables)
            {
                var valor = Campo(campo);
                if (valor.Length == 0)
                {
                    continue;
                }
                var nombreColumna = campo == "EDAD " ? "EDAD" : campo;
                var col = Array.IndexOf(ColumnasBaseDeEtiquetado, nombreColumna) + 1;
                if (col > 0)
                {
                    ws.Cell(filaExistente, col).Value = valor;
                }
            }
        }

        OrdenarPorNormaYEan(ws, columnaEan);
        wb.Save();
    }

    /// <summary>
    /// Orden simple y estable por NORMA y luego EAN, los dos como texto. El original hace
    /// un sort_values(['NORMA','EAN']) de pandas sobre una columna EAN de tipo mixto
    /// (según cómo la haya dejado Excel/pandas antes) — no vale la pena replicar ese orden
    /// exacto, esta hoja es solo un registro para que la lea un humano, no se usa para
    /// buscar nada después en la app.
    /// </summary>
    private static void OrdenarPorNormaYEan(IXLWorksheet ws, int columnaEan)
    {
        var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;
        if (lastRow <= 2)
        {
            return;
        }

        var columnaNorma = Array.IndexOf(ColumnasBaseDeEtiquetado, "NORMA") + 1;
        var filas = new List<List<string>>();
        for (var r = 2; r <= lastRow; r++)
        {
            var fila = new List<string>(ColumnasBaseDeEtiquetado.Length);
            for (var c = 1; c <= ColumnasBaseDeEtiquetado.Length; c++)
            {
                fila.Add(ws.Cell(r, c).GetString());
            }
            filas.Add(fila);
        }

        var filasOrdenadas = filas
            .OrderBy(f => f[columnaNorma - 1], StringComparer.OrdinalIgnoreCase)
            .ThenBy(f => f[columnaEan - 1], StringComparer.OrdinalIgnoreCase)
            .ToList();

        for (var i = 0; i < filasOrdenadas.Count; i++)
        {
            var r = i + 2;
            for (var c = 0; c < ColumnasBaseDeEtiquetado.Length; c++)
            {
                ws.Cell(r, c + 1).Value = filasOrdenadas[i][c];
            }
        }
    }
}

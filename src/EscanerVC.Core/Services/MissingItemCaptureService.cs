using System.Globalization;
using System.Text.Json.Nodes;
using ClosedXML.Excel;

namespace EscanerVC.Core.Services;

/// <summary>
/// Construye el registro completo de un item capturado manualmente (formulario dinámico
/// por NOM) y lo guarda tanto en la base de datos general como en la hoja
/// "BaseDeEtiquetado" del archivo de Tipos de Proceso. Port funcional de
/// guardar_datos_capturados/guardar_en_tipos_proceso en Escaner_1_0_1a.py.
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

    // Campos que sí se actualizan cuando el item ya existe en BaseDeEtiquetado (mismo
    // subconjunto que el original — NORMA, CONTENIDO 2, LOGO NOM, etc. deliberadamente no
    // se tocan en una recaptura, igual que en Python).
    private static readonly string[] CamposActualizables =
    {
        "MARCA", "CUIDADO", "CARACTERISTICAS", "MEDIDAS", "CONTENIDO", "DENOMINACION",
        "LEYENDAS", "EDAD ", "INSUMOS", "FORRO", "PAIS ORIGEN", "IMPORTADOR",
        "ITEM ESPAÑOL", "TYPE OF GOODS", "CODIGO FORMATO", "TIPO DE ETIQUETA", "CLIENTE",
    };

    /// <summary>
    /// Arma el registro completo para la base de datos general. Port de la construcción
    /// de item_completo dentro de guardar_datos_capturados.
    ///
    /// Nota de fidelidad: en el diccionario original, la clave "CONTENIDO" aparece dos
    /// veces en el literal (una con el valor capturado, otra más abajo con None) — en
    /// Python la segunda asignación gana, así que CONTENIDO siempre termina en null en la
    /// base de datos general sin importar lo que el usuario haya escrito ahí. Es casi con
    /// certeza un bug del original (copy-paste), pero el pedido fue portar comportamiento
    /// 1:1, así que se preserva aquí explícitamente en vez de "arreglarlo" en silencio.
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
            ["CONTENIDO"] = null, // ver nota: pisado por el original, se preserva el bug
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
    /// Proceso, preservando las demás hojas del libro (a diferencia del editor de items,
    /// esta operación en el original SÍ reescribe todas las hojas correctamente).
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
    /// Orden simplificado y estable por NORMA y luego EAN, ambos como texto. El original
    /// hace un sort_values(['NORMA','EAN']) de pandas sobre una columna EAN de tipo mixto
    /// (según cómo Excel/pandas la haya escrito antes); replicar ese orden mixto exacto no
    /// es relevante — esta hoja es un registro auxiliar de lectura humana, no se usa para
    /// ninguna búsqueda posterior en la app.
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

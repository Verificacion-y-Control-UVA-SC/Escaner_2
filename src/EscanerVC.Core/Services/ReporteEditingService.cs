using ClosedXML.Excel;

namespace EscanerVC.Core.Services;

/// <summary>
/// Edita el archivo de Tipos de Proceso desde el editor de items (Tipo de Proceso y
/// Criterio de los items del último escaneo). Port funcional de guardar_cambios_items en
/// Escaner_1_0_1a.py.
///
/// Desviación deliberada del original: guardar_cambios_items ahí hace
/// df_reporte.to_excel(reporte_path, index=False) sin especificar hoja, lo que en pandas
/// REESCRIBE TODO EL ARCHIVO con una sola hoja — si el libro tenía "ItemsActualizados"
/// (de actualizar_indice) o "BaseDeEtiquetado" (de la captura de faltantes), esas hojas se
/// pierden por completo al guardar una edición de tipo/criterio. Esto no parece
/// intencional (nadie querría perder datos de captura NOM al cambiar un dropdown), así
/// que aquí se abre el libro con ClosedXML y se edita solo la hoja principal in-place,
/// preservando el resto. Si se prefiere replicar el original al pie de la letra, avisar.
/// </summary>
public sealed class ReporteEditingService
{
    /// <summary>Item -> (nuevo tipo de proceso, nuevo criterio).</summary>
    public int GuardarEdiciones(string reportePath, IReadOnlyDictionary<string, (string NuevoTipo, string NuevoCriterio)> ediciones)
    {
        using var wb = new XLWorkbook(reportePath);
        var ws = wb.Worksheets.First();

        var cambios = 0;
        var itemsYaProcesados = new HashSet<string>();
        var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;

        for (var r = 2; r <= lastRow; r++)
        {
            var item = ws.Cell(r, 1).GetString().Trim();
            if (itemsYaProcesados.Contains(item) || !ediciones.TryGetValue(item, out var edicion))
            {
                continue;
            }
            itemsYaProcesados.Add(item);

            var tipoActual = ws.Cell(r, 2).GetString().Trim();
            var criterioActual = ws.Cell(r, 4).GetString().Trim();

            if (edicion.NuevoTipo != tipoActual || edicion.NuevoCriterio != criterioActual)
            {
                ws.Cell(r, 2).Value = edicion.NuevoTipo;
                ws.Cell(r, 4).Value = edicion.NuevoCriterio;
                cambios++;
            }
        }

        if (cambios > 0)
        {
            wb.Save();
        }
        return cambios;
    }
}

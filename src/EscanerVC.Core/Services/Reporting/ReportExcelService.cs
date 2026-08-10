using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using EscanerVC.Core.Models;

namespace EscanerVC.Core.Services.Reporting;

/// <summary>
/// Genera el Excel de detalle por item + resumen. Port funcional de
/// ExcelReportGenerator.generate_report (report_generator.py).
///
/// Diferencia deliberada de rendimiento: el original llama _obtener_datos_item_especifico
/// por cada item escaneado, y esa función vuelve a leer el archivo CLP/SHU y el de Tipos
/// de Proceso COMPLETOS desde disco en cada llamada (O(items × filas)). Aquí se
/// construyen los lookups una sola vez (ExcelIndexService.ObtenerDetallesPorItem /
/// ObtenerPrimeraFilaReportePorItem) y se consultan en O(1) por item — incluida la
/// "primera coincidencia gana" del original.
///
/// Dos diferencias deliberadas de comportamiento respecto al original, pedidas
/// directamente por el usuario tras detectarlas en producción:
/// (1) esos lookups ahora buscan por item LIMPIO (ver ExcelIndexService.LimpiarItem), no
///     crudo — el original comparaba el item contra el texto crudo de la celda sin
///     limpiar, lo que fallaba (dejando Cantidad forzada a 1 y Model/Factura/Tipo/Norma
///     en blanco) en cuanto el texto crudo no era idéntico a su forma limpia;
/// (2) "Item Code CLP"/"Item Code SHU" solo se llenan para la columna del tipo de
///     archivo activo, no ambas — el original llenaba las dos columnas con el mismo
///     item sin importar si el archivo activo era CLP o SHU.
/// </summary>
public sealed class ReportExcelService
{
    private static readonly Regex TipoDeProcesoPattern = new(@"\bTIPO\s+DE\s+PROCESO\s+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly string[] Headers =
    {
        "Item Code CLP", "Item Code SHU", "Model Code CLP", "Model Code SHU",
        "Factura CLP", "Factura SHU", "Tipo de Proceso", "Norma",
        "Cantidad", "Archivo", "Contenedor",
    };

    private readonly ExcelIndexService _excelIndexService;

    public ReportExcelService(ExcelIndexService excelIndexService)
    {
        _excelIndexService = excelIndexService;
    }

    public bool GenerarReporte(ReportData data, AppConfig config, string outputPath)
    {
        try
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Reporte de Escaneo");

            EscribirEncabezados(ws);

            var tipoArchivo = TipoArchivoExtensions.ParseConfigValue(config.TipoArchivoActivo);
            var archivoActivo = tipoArchivo == TipoArchivo.Clp ? config.Clp : config.Shu;

            var detallesPorItem = !string.IsNullOrEmpty(archivoActivo) && File.Exists(archivoActivo)
                ? _excelIndexService.ObtenerDetallesPorItem(archivoActivo, tipoArchivo)
                : new Dictionary<string, ExcelIndexService.ItemReportDetails>();
            var filaReportePorItem = !string.IsNullOrEmpty(config.Reporte) && File.Exists(config.Reporte)
                ? _excelIndexService.ObtenerPrimeraFilaReportePorItem(config.Reporte)
                : new Dictionary<string, ExcelIndexService.FilaReporte>();

            var archivoNombre = !string.IsNullOrEmpty(archivoActivo) ? Path.GetFileNameWithoutExtension(archivoActivo) : "";
            var contenedorNombrePorFila = ResolverContenedorNombre(config.Reporte);

            var rowNum = 2;
            foreach (var item in data.ItemsEscaneados)
            {
                var detalle = detallesPorItem.GetValueOrDefault(item, new ExcelIndexService.ItemReportDetails("", "", 1.0));
                var filaReporte = filaReportePorItem.GetValueOrDefault(item, new ExcelIndexService.FilaReporte("", "", "", ""));
                var tipo = filaReporte.TipoProceso;
                var norma = filaReporte.Norma;

                var modelClp = tipoArchivo == TipoArchivo.Clp ? detalle.ModelCode : "";
                var modelShu = tipoArchivo == TipoArchivo.Shu ? detalle.ModelCode : "";
                var facturaClp = tipoArchivo == TipoArchivo.Clp ? detalle.Factura : "";
                const string facturaShu = ""; // SHU no tiene columna de factura, igual que el original
                var itemCodeClp = tipoArchivo == TipoArchivo.Clp ? item : "";
                var itemCodeShu = tipoArchivo == TipoArchivo.Shu ? item : "";

                EscribirFilaDatos(ws, rowNum, new[]
                {
                    SafeExcelValue(itemCodeClp), // Item Code CLP: solo si el archivo activo es CLP
                    SafeExcelValue(itemCodeShu), // Item Code SHU: solo si el archivo activo es SHU
                    SafeExcelValue(modelClp),
                    SafeExcelValue(modelShu),
                    SafeExcelValue(facturaClp),
                    SafeExcelValue(facturaShu),
                    SafeExcelValue(tipo),
                    SafeExcelValue(norma),
                });
                ws.Cell(rowNum, 9).Value = detalle.Cantidad;
                ws.Cell(rowNum, 9).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(rowNum, 9).Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin);
                EscribirFilaDatos(ws, rowNum, 10, new[] { SafeExcelValue(archivoNombre), SafeExcelValue(contenedorNombrePorFila) });

                rowNum++;
            }

            for (var col = 1; col <= Headers.Length; col++)
            {
                ws.Column(col).Width = 15;
            }

            rowNum++; // fila en blanco antes del resumen, igual que el original
            var resumenCell = ws.Cell(rowNum, 1);
            resumenCell.Value = "RESUMEN";
            resumenCell.Style.Font.Bold = true;
            resumenCell.Style.Font.FontSize = 12;
            rowNum++;

            EscribirResumen(ws, ref rowNum, data, config);

            wb.SaveAs(outputPath);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void EscribirEncabezados(IXLWorksheet ws)
    {
        for (var col = 0; col < Headers.Length; col++)
        {
            var cell = ws.Cell(1, col + 1);
            cell.Value = Headers[col];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#366092");
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            cell.Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin);
        }
    }

    private static void EscribirFilaDatos(IXLWorksheet ws, int row, string[] valores) => EscribirFilaDatos(ws, row, 1, valores);

    private static void EscribirFilaDatos(IXLWorksheet ws, int row, int colInicio, string[] valores)
    {
        for (var i = 0; i < valores.Length; i++)
        {
            var cell = ws.Cell(row, colInicio + i);
            cell.Value = valores[i];
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cell.Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin);
        }
    }

    private void EscribirResumen(IXLWorksheet ws, ref int rowNum, ReportData data, AppConfig config)
    {
        var tiempoTotal = CalcularTiempoTotalFormato(data.InicioEscaneo, data.FinEscaneo);
        var fechaExportacion = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

        var filas = new List<(string Label, string Value)>
        {
            ("=== RESUMEN DE ESCANEO ===", ""),
            ("Total de items escaneados:", data.ItemsEscaneados.Count.ToString(CultureInfo.InvariantCulture)),
            ("Total de items en embarque:", data.TotalItemsEmbarque.ToString(CultureInfo.InvariantCulture)),
            ("Tiempo total de escaneo:", tiempoTotal),
            ("Contenedor:", data.NombreReporte),
            ("Fecha de exportación:", fechaExportacion),
            ("", ""),
            ("=== TIPOS DE PROCESO ===", ""),
        };

        if (data.TiposProceso.Count > 0)
        {
            foreach (var (tipo, valor) in data.TiposProceso.OrderByDescending(kv => kv.Value))
            {
                var piezas = (long)data.CantidadesProceso.GetValueOrDefault(tipo);
                filas.Add(($"{tipo}:", $"{valor:N0} items, {piezas:N0} piezas"));
            }
            var totalItems = data.TiposProceso.Values.Sum();
            var totalPiezas = (long)data.CantidadesProceso.Values.Sum();
            filas.Add(("TOTAL:", $"{totalItems:N0} items, {totalPiezas:N0} piezas"));
        }

        filas.Add(("", ""));
        filas.Add(("=== ESTADO DE ETIQUETADO ===", ""));
        filas.Add(("ARTICULOS SIN ETIQUETAR:", $"{data.SinEtiquetarPiezas:N0} piezas"));
        filas.Add(("ARTICULOS POR ETIQUETAR:", $"{data.EtiquetadosPiezas:N0} piezas"));

        var totalEtiquetado = Math.Max(1, data.SinEtiquetarPiezas + data.EtiquetadosPiezas);
        var pctSinEtiquetar = (double)data.SinEtiquetarPiezas / totalEtiquetado * 100;
        var pctEtiquetados = (double)data.EtiquetadosPiezas / totalEtiquetado * 100;
        filas.Add(("Porcentaje sin etiquetar:", $"{pctSinEtiquetar.ToString("F1", CultureInfo.InvariantCulture)}%"));
        filas.Add(("Porcentaje por etiquetar:", $"{pctEtiquetados.ToString("F1", CultureInfo.InvariantCulture)}%"));

        foreach (var (label, value) in filas)
        {
            var labelCell = ws.Cell(rowNum, 1);
            labelCell.Value = SafeExcelValue(label);
            labelCell.Style.Font.Bold = true;

            var valueCell = ws.Cell(rowNum, 2);
            valueCell.Value = SafeExcelValue(value);

            rowNum++;
        }
    }

    /// <summary>
    /// Nombre de "contenedor" que se repite en cada fila de item (viene directo de la
    /// ruta del reporte de Tipos de Proceso, no de ReportData.NombreReporte — son cálculos
    /// independientes en el original, cada uno con su propia regex, y pueden divergir si
    /// el reporte configurado cambió después de la última actualización de índice).
    /// </summary>
    private static string ResolverContenedorNombre(string reportePath)
    {
        if (string.IsNullOrEmpty(reportePath))
        {
            return "No configurado";
        }
        var nombreSinExtension = Path.GetFileNameWithoutExtension(reportePath);
        var nombreLimpio = TipoDeProcesoPattern.Replace(nombreSinExtension, "").Trim();
        return nombreLimpio.Length > 0 ? nombreLimpio : nombreSinExtension;
    }

    private static string CalcularTiempoTotalFormato(string inicioEscaneo, string finEscaneo)
    {
        if (string.IsNullOrEmpty(inicioEscaneo) || string.IsNullOrEmpty(finEscaneo))
        {
            return "00:00:00";
        }
        try
        {
            var inicio = DateTime.Parse(inicioEscaneo, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
            var fin = DateTime.Parse(finEscaneo, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
            if (fin < inicio)
            {
                fin = DateTime.Now;
            }
            var total = fin - inicio;
            return $"{(int)total.TotalHours:D2}:{total.Minutes:D2}:{total.Seconds:D2}";
        }
        catch
        {
            return "00:00:00";
        }
    }

    private static string SafeExcelValue(string? value)
    {
        if (value is null)
        {
            return "";
        }
        var trimmed = value.Trim();
        if (trimmed.Length == 0)
        {
            return "";
        }
        if (trimmed[0] is '=' or '+' or '-' or '@' or '0')
        {
            return "'" + trimmed;
        }
        return trimmed.Replace("\0", "").Replace("\r", "").Replace("\n", " ");
    }
}

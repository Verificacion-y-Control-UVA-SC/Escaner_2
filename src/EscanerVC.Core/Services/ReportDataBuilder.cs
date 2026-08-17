using System.Globalization;
using System.Text.RegularExpressions;
using EscanerVC.Core.Models;

namespace EscanerVC.Core.Services;

/// <summary>
/// Arma el <see cref="ReportData"/> que luego se usa para generar el PDF/Excel de
/// estadísticas. Equivalente a _preparar_datos_reporte en Escaner_1_0_1a.py.
/// </summary>
public sealed class ReportDataBuilder
{
    private static readonly Regex TipoDeProcesoPattern = new(@"\bTIPO\s+DE\s+PROCESO\s+", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly ExcelIndexService _excelIndexService;

    public ReportDataBuilder(ExcelIndexService excelIndexService)
    {
        _excelIndexService = excelIndexService;
    }

    /// <param name="config">Configuración actual (rutas de archivos, tipo activo, técnico/usuario, timestamps).</param>
    /// <param name="itemsFaltantesActuales">Items faltantes detectados en la sesión de escaneo actual (items_faltantes_permanentes.json).</param>
    /// <param name="todosLosItemsEscaneados">Fallback: todos los items escaneados históricamente, usado solo si no hay faltantes actuales.</param>
    public ReportData Construir(
        AppConfig config,
        IReadOnlyCollection<string> itemsFaltantesActuales,
        IReadOnlyCollection<string> todosLosItemsEscaneados)
    {
        var data = new ReportData
        {
            ItemsEscaneados = itemsFaltantesActuales.Count > 0
                ? itemsFaltantesActuales.ToList()
                : todosLosItemsEscaneados.ToList(),
        };

        var tipoArchivo = TipoArchivoExtensions.ParseConfigValue(config.TipoArchivoActivo);
        var archivoActivo = tipoArchivo == TipoArchivo.Clp ? config.Clp : config.Shu;

        data.TotalItemsEmbarque = ContarItemsUnicosArchivoActivo(archivoActivo, tipoArchivo);
        data.InicioEscaneo = config.PrimerEscaneo;
        data.FinEscaneo = config.UltimoEscaneo;
        // uso ?? y no IsNullOrEmpty a propósito: si la clave ya existe en config.json aunque sea "",
        // hay que respetarla tal cual. Igual que dict.get en Python, que solo cae al default si falta la clave.
        data.NombreTecnico = config.NombreTecnico ?? config.Usuario ?? "Ejecutivo Técnico desconocido";
        data.NombreReporte = ResolverNombreReporte(config);

        data.ObjetivoKpi = data.TotalItemsEmbarque > 0 ? data.TotalItemsEmbarque : 1;
        data.PorcentajeKpi = data.ObjetivoKpi > 0
            ? data.ItemsEscaneados.Count / (double)data.ObjetivoKpi * 100.0
            : 0.0;

        data.MinutosTranscurridos = CalcularMinutosTranscurridos(data.InicioEscaneo, data.FinEscaneo);

        PrepararTiposDeProceso(data, archivoActivo, tipoArchivo, config.Reporte);

        return data;
    }

    private static string ResolverNombreReporte(AppConfig config)
    {
        var nombreReporteRaw = !string.IsNullOrEmpty(config.NombreArchivoReporte)
            ? config.NombreArchivoReporte
            : config.Reporte;

        if (string.IsNullOrEmpty(nombreReporteRaw))
        {
            return "No configurado";
        }

        var nombreSinExtension = Path.GetFileNameWithoutExtension(nombreReporteRaw);
        var nombreLimpio = TipoDeProcesoPattern.Replace(nombreSinExtension, "").Trim();
        return nombreLimpio.Length > 0 ? nombreLimpio : nombreSinExtension;
    }

    private static double CalcularMinutosTranscurridos(string inicioEscaneo, string finEscaneo)
    {
        if (string.IsNullOrEmpty(inicioEscaneo) || string.IsNullOrEmpty(finEscaneo))
        {
            return 1.0;
        }
        try
        {
            var inicio = DateTime.Parse(inicioEscaneo, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
            var fin = DateTime.Parse(finEscaneo, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
            if (fin < inicio)
            {
                fin = DateTime.Now;
            }
            var minutos = (fin - inicio).TotalMinutes;
            return minutos < 0.17 ? 0.17 : minutos;
        }
        catch
        {
            return 1.0;
        }
    }

    private int ContarItemsUnicosArchivoActivo(string archivoPath, TipoArchivo tipoArchivo)
    {
        if (string.IsNullOrEmpty(archivoPath) || !File.Exists(archivoPath))
        {
            return 0;
        }
        try
        {
            return _excelIndexService.ExtraerItemsCrudos(archivoPath, tipoArchivo).Distinct().Count();
        }
        catch
        {
            return 0;
        }
    }

    private void PrepararTiposDeProceso(ReportData data, string archivoActivo, TipoArchivo tipoArchivo, string reportePath)
    {
        try
        {
            var tiposConteo = new Dictionary<string, int>();
            var tiposCantidades = new Dictionary<string, double>();
            double sinEtiquetarPiezas = 0;
            double etiquetadosPiezas = 0;

            if (!string.IsNullOrEmpty(archivoActivo) && File.Exists(archivoActivo))
            {
                var itemTipoMap = !string.IsNullOrEmpty(reportePath) && File.Exists(reportePath)
                    ? _excelIndexService.ObtenerUltimoTipoPorItem(reportePath)
                    : new Dictionary<string, string>();

                var filas = _excelIndexService.ExtraerItemsConCantidad(archivoActivo, tipoArchivo);
                var itemsUnicosPorTipo = new Dictionary<string, HashSet<string>>();

                foreach (var fila in filas)
                {
                    var tipoVal = fila.Item.Length > 0 && itemTipoMap.TryGetValue(fila.Item, out var tipoEncontrado)
                        ? tipoEncontrado
                        : "SIN CLASIFICAR";

                    if (!itemsUnicosPorTipo.TryGetValue(tipoVal, out var set))
                    {
                        set = new HashSet<string>();
                        itemsUnicosPorTipo[tipoVal] = set;
                    }
                    set.Add(fila.Item);

                    tiposCantidades[tipoVal] = tiposCantidades.GetValueOrDefault(tipoVal) + fila.Cantidad;

                    var esSinEtiquetar = tipoVal.Equals("CUMPLE", StringComparison.OrdinalIgnoreCase)
                        || tipoVal.Equals("SIN NORMA", StringComparison.OrdinalIgnoreCase);
                    if (esSinEtiquetar)
                    {
                        sinEtiquetarPiezas += fila.Cantidad;
                    }
                    else
                    {
                        etiquetadosPiezas += fila.Cantidad;
                    }
                }

                foreach (var (tipo, set) in itemsUnicosPorTipo)
                {
                    tiposConteo[tipo] = set.Count;
                }
            }

            data.TiposProceso = tiposConteo;
            data.CantidadesProceso = tiposCantidades;
            data.SinEtiquetarPiezas = (int)sinEtiquetarPiezas;
            data.EtiquetadosPiezas = (int)etiquetadosPiezas;
        }
        catch
        {
            data.TiposProceso = new();
            data.CantidadesProceso = new();
            data.SinEtiquetarPiezas = 0;
            data.EtiquetadosPiezas = 0;
        }
    }
}

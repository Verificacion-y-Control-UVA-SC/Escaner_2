using System.Data;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using EscanerVC.Core.Models;
using ExcelDataReader;

namespace EscanerVC.Core.Services;

/// <summary>Resultado de construir el índice de búsqueda a partir de CLP/SHU + Tipos de Proceso.</summary>
public sealed record ExcelIndexResult(
    Dictionary<string, IndiceEntry> Indice,
    int ItemsProcesados,
    int ItemsConDatos,
    int Duplicados);

/// <summary>
/// Lee los archivos Excel de códigos (CLP/SHU, .xls o .xlsx) y el reporte de Tipos de
/// Proceso para construir el índice de búsqueda. Port de la lógica central de
/// actualizar_indice() en Escaner_1_0_1a.py — mismas columnas hardcodeadas, misma
/// limpieza de items y mismas reglas de resolución de resultado/detalles/norma, para
/// producir un indice.json idéntico al de la app original dado el mismo archivo fuente.
///
/// Usa ExcelDataReader (MIT, sin cuotas) en vez de NPOI: NPOI 2.8+ exige una cuota de
/// mantenimiento mensual a cualquier organización con ingresos, el mismo tipo de riesgo
/// de licenciamiento que se evitó al elegir PDFsharp sobre QuestPDF para los reportes.
/// </summary>
public sealed class ExcelIndexService
{
    private const int ClpColumnaItem = 0;   // Columna A
    private const int ClpColumnaCodigo = 5; // Columna F
    private const int ShuColumnaItem = 6;   // Columna G
    private const int ShuColumnaCodigo = 4; // Columna E

    private static readonly Regex NonDigit = new(@"\D", RegexOptions.Compiled);
    private static bool _codePagesRegistradas;

    static ExcelIndexService()
    {
        RegistrarCodePagesLegacy();
    }

    /// <summary>
    /// Los .xls legacy (BIFF) usan páginas de código (ej. Windows-1252) para texto no
    /// ASCII; .NET no las registra por defecto fuera de netfx. Necesario para leer
    /// correctamente archivos .xls reales como los de "Archivos de prueba".
    /// </summary>
    private static void RegistrarCodePagesLegacy()
    {
        if (_codePagesRegistradas)
        {
            return;
        }
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        _codePagesRegistradas = true;
    }

    public ExcelIndexResult ConstruirIndice(string archivoCodigosPath, string archivoReportePath, TipoArchivo tipoArchivo)
    {
        var tablaCodigos = LeerPrimeraHoja(archivoCodigosPath);
        var tablaReporte = LeerPrimeraHoja(archivoReportePath);

        var columnaItem = tipoArchivo == TipoArchivo.Clp ? ClpColumnaItem : ShuColumnaItem;
        var columnaCodigo = tipoArchivo == TipoArchivo.Clp ? ClpColumnaCodigo : ShuColumnaCodigo;

        var reporteDict = ConstruirReporteDict(tablaReporte);

        var datosIndice = new List<(string Clave, string Codigo, string Item, string Resultado, string Detalles, string Nom)>();
        var itemsProcesados = 0;
        var itemsConDatos = 0;

        // Fila 0 = encabezado (igual que pandas.read_excel con header=0 por defecto); los datos inician en la fila 1.
        for (var r = 1; r < tablaCodigos.Rows.Count; r++)
        {
            var fila = tablaCodigos.Rows[r];

            var itemCode = LimpiarItem(ObtenerTexto(fila, columnaItem));
            var codigoBarras = ObtenerTexto(fila, columnaCodigo).Trim();

            if (codigoBarras.Length > 0 && codigoBarras.Contains('e', StringComparison.OrdinalIgnoreCase)
                && double.TryParse(codigoBarras, NumberStyles.Float, CultureInfo.InvariantCulture, out var notacionCientifica))
            {
                codigoBarras = notacionCientifica.ToString("F0", CultureInfo.InvariantCulture);
            }

            if (itemCode.Length == 0 || codigoBarras.Length == 0)
            {
                continue;
            }

            var codigoLimpio = new string(codigoBarras.Where(char.IsDigit).ToArray());
            if (codigoLimpio.Length == 0)
            {
                continue;
            }

            itemsProcesados++;
            var clave = $"{codigoLimpio}|{itemCode}";

            string resultadoFinal, detallesTexto, nomVal;
            if (reporteDict.TryGetValue(itemCode, out var registros) && registros.Count > 0)
            {
                itemsConDatos++;
                var r0 = registros[0];
                var criterioVal = r0.Criterio.Trim();
                resultadoFinal = criterioVal.Length > 0 ? criterioVal : "SIN CRITERIO";
                detallesTexto = r0.Descripcion.Trim();
                nomVal = r0.Norma.Trim();
            }
            else
            {
                resultadoFinal = "SIN DATOS";
                detallesTexto = "";
                nomVal = "";
            }

            datosIndice.Add((clave, codigoLimpio, itemCode, resultadoFinal, detallesTexto, nomVal));
        }

        // Última entrada gana en caso de clave duplicada (misma semántica que asignar a un dict en Python).
        var indice = new Dictionary<string, IndiceEntry>();
        foreach (var registro in datosIndice)
        {
            indice[registro.Clave] = new IndiceEntry
            {
                Codigo = registro.Codigo,
                Item = registro.Item,
                Resultado = registro.Resultado,
                Detalles = registro.Detalles,
                Nom = registro.Nom,
            };
        }

        var duplicados = Math.Max(0, datosIndice.Count - indice.Count);
        return new ExcelIndexResult(indice, itemsProcesados, itemsConDatos, duplicados);
    }

    /// <summary>
    /// Extrae los items "crudos" (sin limpiar dígitos/ceros) de la columna de item del
    /// archivo CLP/SHU activo. Port de _obtener_items_clp_shu en base_verification.py,
    /// usado para comparar contra la base de datos general (que también guarda el item
    /// en su forma original, no la forma limpia usada por el índice de búsqueda).
    /// </summary>
    public List<string> ExtraerItemsCrudos(string archivoPath, TipoArchivo tipoArchivo)
    {
        var tabla = LeerPrimeraHoja(archivoPath);
        var columnaItem = tipoArchivo == TipoArchivo.Clp ? ClpColumnaItem : ShuColumnaItem;

        var items = new List<string>();
        for (var r = 1; r < tabla.Rows.Count; r++)
        {
            var texto = ObtenerTexto(tabla.Rows[r], columnaItem).Trim();
            if (texto.Length > 0)
            {
                items.Add(texto);
            }
        }
        return items;
    }

    /// <summary>Item crudo (sin limpiar) + cantidad (columna I) de cada fila de CLP/SHU, sin deduplicar.</summary>
    public sealed record ItemCantidadCruda(string Item, double Cantidad);

    private const int ColumnaCantidad = 8; // Columna I, igual para CLP y SHU

    /// <summary>
    /// Extrae item crudo + cantidad de cada fila de CLP/SHU, una entrada por fila (sin
    /// deduplicar ni filtrar filas con item vacío). Port de la extracción de item_val/
    /// cantidad dentro de _preparar_datos_reporte en Escaner_1_0_1a.py: una celda de
    /// cantidad vacía cuenta como 0; una celda con texto que no se puede convertir a
    /// número cuenta como 1 (dos casos distintos, ambos presentes en el original).
    /// </summary>
    public List<ItemCantidadCruda> ExtraerItemsConCantidad(string archivoPath, TipoArchivo tipoArchivo)
    {
        var tabla = LeerPrimeraHoja(archivoPath);
        var columnaItem = tipoArchivo == TipoArchivo.Clp ? ClpColumnaItem : ShuColumnaItem;

        var resultado = new List<ItemCantidadCruda>();
        for (var r = 1; r < tabla.Rows.Count; r++)
        {
            var fila = tabla.Rows[r];
            var item = ObtenerTexto(fila, columnaItem).Trim();
            var cantidadTexto = ObtenerTexto(fila, ColumnaCantidad).Trim();

            double cantidad;
            if (cantidadTexto.Length == 0)
            {
                cantidad = 0.0;
            }
            else if (double.TryParse(cantidadTexto, NumberStyles.Float, CultureInfo.InvariantCulture, out var val))
            {
                cantidad = val;
            }
            else
            {
                cantidad = 1.0;
            }

            resultado.Add(new ItemCantidadCruda(item, cantidad));
        }
        return resultado;
    }

    /// <summary>
    /// Item crudo -> tipo de proceso, tomando la ÚLTIMA fila que lo menciona (si el mismo
    /// item aparece varias veces, gana la última). Port literal de la construcción de
    /// item_tipo_map dentro de _preparar_datos_reporte: a diferencia de
    /// <see cref="ObtenerPrimeraFilaReportePorItem"/> (usada para el detalle por item del
    /// reporte Excel, que se queda con la PRIMERA coincidencia), esta usa la última. Es
    /// una inconsistencia real del código original, no un error de este port.
    /// </summary>
    public Dictionary<string, string> ObtenerUltimoTipoPorItem(string reportePath)
    {
        var tabla = LeerPrimeraHoja(reportePath);
        var map = new Dictionary<string, string>();
        for (var r = 1; r < tabla.Rows.Count; r++)
        {
            var fila = tabla.Rows[r];
            var item = ObtenerTexto(fila, 0).Trim();
            var tipo = ObtenerTexto(fila, 1).Trim();
            if (item.Length > 0 && tipo.Length > 0)
            {
                map[item] = tipo;
            }
        }
        return map;
    }

    /// <summary>Una fila del reporte de Tipos de Proceso, tal cual se necesita en distintos puntos de la app.</summary>
    public sealed record FilaReporte(string TipoProceso, string Norma, string Criterio, string Descripcion);

    /// <summary>
    /// Item limpio -> fila completa del reporte (tipo de proceso, norma, criterio,
    /// descripción), quedándose con la PRIMERA fila que lo menciona. Port consolidado de
    /// tres búsquedas equivalentes del original que solo diferían en qué columnas
    /// tomaban de la misma fila encontrada (siempre "primera coincidencia, break"):
    /// la búsqueda de tipo_proceso/norma dentro de _obtener_datos_item_especifico
    /// (report_generator.py), la de nom/descripcion dentro de
    /// obtener_nom_y_descripcion_desde_tipos_proceso, y la de tipo/criterio dentro del
    /// editor de items (abrir_editor_items) — las tres leían el mismo archivo por
    /// separado cada vez que se necesitaban; aquí es un solo recorrido reutilizable.
    ///
    /// Clave por item LIMPIO (<see cref="LimpiarItem"/>), no crudo: los items que se
    /// iteran al generar el reporte (<c>data.ItemsEscaneados</c>) vienen del índice de
    /// búsqueda, que ya está limpio (dígitos, sin ceros a la izquierda) — igual que
    /// <see cref="ConstruirReporteDict"/>. Buscar por texto crudo sin limpiar (bug real
    /// heredado del original, donde _obtener_datos_item_especifico compara contra
    /// pd.read_excel sin limpiar) hace que la búsqueda falle en cuanto el texto crudo de
    /// la celda no sea idéntico a su forma limpia (ceros a la izquierda, notación
    /// numérica, etc.), dejando Tipo de Proceso/Norma en blanco para casi todos los items.
    /// </summary>
    public Dictionary<string, FilaReporte> ObtenerPrimeraFilaReportePorItem(string reportePath)
    {
        var tabla = LeerPrimeraHoja(reportePath);
        var map = new Dictionary<string, FilaReporte>();
        for (var r = 1; r < tabla.Rows.Count; r++)
        {
            var fila = tabla.Rows[r];
            var item = LimpiarItem(ObtenerTexto(fila, 0));
            if (item.Length == 0 || map.ContainsKey(item))
            {
                continue;
            }
            map[item] = new FilaReporte(
                TipoProceso: ObtenerTexto(fila, 1).Trim(),
                Norma: ObtenerTexto(fila, 2).Trim(),
                Criterio: ObtenerTexto(fila, 3).Trim(),
                Descripcion: ObtenerTexto(fila, 4).Trim());
        }
        return map;
    }

    /// <summary>Detalle por item (modelo/factura/cantidad) leído de CLP o SHU, para el reporte Excel.</summary>
    public sealed record ItemReportDetails(string ModelCode, string Factura, double Cantidad);

    private const int ClpColumnaModelo = 6;
    private const int ClpColumnaFactura = 24;
    private const int ShuColumnaModelo = 14;

    /// <summary>
    /// Item limpio -> (modelo, factura, cantidad), quedándose con la PRIMERA fila que lo
    /// menciona. SHU no tiene columna de factura (siempre ""). Si la cantidad termina en
    /// 0 (celda vacía, valor "0" explícito o texto no numérico) se fuerza a 1, igual que
    /// el "if not cantidad: cantidad = 1" del final de _obtener_datos_item_especifico.
    ///
    /// Clave por item LIMPIO, no crudo — mismo motivo que <see cref="ObtenerPrimeraFilaReportePorItem"/>:
    /// data.ItemsEscaneados ya viene limpio del índice de búsqueda, así que buscar por
    /// texto crudo sin limpiar deja Model Code/Factura/Cantidad en blanco (o forzados al
    /// valor por defecto) para cualquier item cuyo texto crudo en la celda no coincida
    /// carácter por carácter con su forma limpia.
    /// </summary>
    public Dictionary<string, ItemReportDetails> ObtenerDetallesPorItem(string archivoPath, TipoArchivo tipoArchivo)
    {
        var tabla = LeerPrimeraHoja(archivoPath);
        var columnaItem = tipoArchivo == TipoArchivo.Clp ? ClpColumnaItem : ShuColumnaItem;
        var map = new Dictionary<string, ItemReportDetails>();

        for (var r = 1; r < tabla.Rows.Count; r++)
        {
            var fila = tabla.Rows[r];
            var item = LimpiarItem(ObtenerTexto(fila, columnaItem));
            if (item.Length == 0 || map.ContainsKey(item))
            {
                continue;
            }

            var cantidadTexto = ObtenerTexto(fila, ColumnaCantidad).Trim();
            var cantidad = double.TryParse(cantidadTexto, NumberStyles.Float, CultureInfo.InvariantCulture, out var val) ? val : 0.0;
            if (cantidad == 0.0)
            {
                cantidad = 1.0;
            }

            if (tipoArchivo == TipoArchivo.Clp)
            {
                map[item] = new ItemReportDetails(
                    ObtenerTexto(fila, ClpColumnaModelo).Trim(),
                    ObtenerTexto(fila, ClpColumnaFactura).Trim(),
                    cantidad);
            }
            else
            {
                map[item] = new ItemReportDetails(ObtenerTexto(fila, ShuColumnaModelo).Trim(), "", cantidad);
            }
        }
        return map;
    }

    private static Dictionary<string, List<(string TipoProceso, string Norma, string Criterio, string Descripcion)>> ConstruirReporteDict(DataTable tablaReporte)
    {
        var dict = new Dictionary<string, List<(string, string, string, string)>>();

        for (var r = 1; r < tablaReporte.Rows.Count; r++)
        {
            var fila = tablaReporte.Rows[r];

            var item = ObtenerTexto(fila, 0).Trim();
            var tipoProceso = ObtenerTexto(fila, 1).Trim();
            var norma = ObtenerTexto(fila, 2).Trim();
            var criterio = ObtenerTexto(fila, 3).Trim();
            var descripcion = ObtenerTexto(fila, 4).Trim();

            if (string.Equals(tipoProceso, "cumple", StringComparison.OrdinalIgnoreCase) && criterio.Length == 0)
            {
                criterio = "CUMPLE";
            }

            if (item.Length == 0)
            {
                continue;
            }

            var itemLimpio = LimpiarItem(item);
            if (itemLimpio.Length == 0)
            {
                continue;
            }

            if (!dict.TryGetValue(itemLimpio, out var lista))
            {
                lista = new List<(string, string, string, string)>();
                dict[itemLimpio] = lista;
            }
            lista.Add((tipoProceso, norma, criterio, descripcion));
        }

        return dict;
    }

    /// <summary>Port de limpiar_item(): deja solo dígitos y recorta ceros a la izquierda.</summary>
    internal static string LimpiarItem(string? valor)
    {
        if (string.IsNullOrEmpty(valor))
        {
            return "";
        }
        var trimmed = valor.Trim();
        if (trimmed.Length == 0)
        {
            return "";
        }
        var lower = trimmed.ToLowerInvariant();
        if (lower is "nan" or "none")
        {
            return "";
        }
        var soloNumeros = NonDigit.Replace(trimmed, "");
        return soloNumeros.Length == 0 ? "" : soloNumeros.TrimStart('0');
    }

    private static DataTable LeerPrimeraHoja(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = ExcelReaderFactory.CreateReader(stream);
        var dataSet = reader.AsDataSet();
        return dataSet.Tables[0];
    }

    private static string ObtenerTexto(DataRow fila, int columnIndex)
    {
        if (columnIndex >= fila.Table.Columns.Count)
        {
            return "";
        }
        var valor = fila[columnIndex];
        return valor switch
        {
            null or DBNull => "",
            string s => s,
            double d => FormatearNumeroComoPandas(d),
            bool b => b ? "True" : "False",
            DateTime dt => dt.ToString("O", CultureInfo.InvariantCulture),
            _ => valor.ToString() ?? "",
        };
    }

    /// <summary>
    /// Emula cómo pandas (con dtype=str) representa una celda numérica leída por openpyxl/xlrd.
    /// Esas librerías devuelven un <c>int</c> de Python cuando el valor no tiene parte
    /// fraccionaria (ej. la columna ITEM del reporte de Tipos de Proceso, que Excel guarda
    /// como número), y ahí dtype=str produce "1285132", no "1285132.0"; solo para valores
    /// genuinamente fraccionarios produce el sufijo decimal. ExcelDataReader, a diferencia
    /// de openpyxl, siempre entrega los números como double sin distinguir si el valor
    /// original era entero o flotante, así que esa distinción se recupera aquí a partir del
    /// propio valor.
    /// </summary>
    private static string FormatearNumeroComoPandas(double value)
    {
        if (!double.IsInfinity(value) && !double.IsNaN(value) && value == Math.Truncate(value))
        {
            return value.ToString("F0", CultureInfo.InvariantCulture);
        }
        return value.ToString(CultureInfo.InvariantCulture);
    }
}

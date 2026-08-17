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
/// Proceso para construir el índice de búsqueda. Es el port de la lógica central de
/// actualizar_indice() en Escaner_1_0_1a.py — mismas columnas hardcodeadas, misma
/// limpieza de items y mismas reglas para resolver resultado/detalles/norma, de forma
/// que el indice.json salga idéntico al de la app original con el mismo archivo fuente.
///
/// Usamos ExcelDataReader (MIT, sin cuotas) en vez de NPOI: NPOI 2.8+ cobra una cuota
/// mensual de mantenimiento a cualquier organización con ingresos, el mismo tipo de lío
/// de licencias que ya evitamos usando PDFsharp en vez de QuestPDF para los reportes.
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
    /// Los .xls legacy (BIFF) usan páginas de código (tipo Windows-1252) para el texto
    /// que no es ASCII, y .NET no las trae registradas por defecto fuera de netfx. Sin
    /// esto no se pueden leer bien los .xls reales como los de "Archivos de prueba".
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

        // Fila 0 es el encabezado (como pandas.read_excel con header=0 por defecto); los datos arrancan en la fila 1.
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

        // Con clave duplicada gana la última entrada, igual que asignar dos veces la misma key en un dict de Python.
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
    /// Saca los items "crudos" (sin limpiar dígitos ni ceros) de la columna item del
    /// CLP/SHU activo. Port de _obtener_items_clp_shu en base_verification.py: se usa
    /// para comparar contra la base de datos general, que también guarda el item en su
    /// forma original y no en la forma limpia que usa el índice de búsqueda.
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
    /// deduplicar ni filtrar filas con item vacío). Viene de cómo _preparar_datos_reporte
    /// en Escaner_1_0_1a.py sacaba item_val/cantidad: celda de cantidad vacía cuenta como
    /// 0, y celda con texto que no convierte a número cuenta como 1 — sí, son dos casos
    /// distintos, los dos están en el original.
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
    /// Item crudo -> tipo de proceso, quedándose con la ÚLTIMA fila que lo menciona (si el
    /// item se repite, gana la última). Calca cómo se arma item_tipo_map en
    /// _preparar_datos_reporte: a diferencia de <see cref="ObtenerPrimeraFilaReportePorItem"/>
    /// (que usa la PRIMERA coincidencia, para el detalle del reporte Excel), acá gana la
    /// última. Es una inconsistencia real del original, no algo que se coló al portarlo.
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
    /// descripción), quedándose con la PRIMERA fila que lo menciona. Junta en un solo
    /// recorrido tres búsquedas del original que hacían básicamente lo mismo pero cada
    /// una se quedaba con distintas columnas de la fila encontrada (siempre "primera
    /// coincidencia, break"): la de tipo_proceso/norma en _obtener_datos_item_especifico
    /// (report_generator.py), la de nom/descripcion en
    /// obtener_nom_y_descripcion_desde_tipos_proceso, y la de tipo/criterio en el editor
    /// de items (abrir_editor_items). Las tres releían el mismo archivo cada vez que
    /// hacía falta; aquí es un solo recorrido que se reutiliza.
    ///
    /// La clave es el item LIMPIO (<see cref="LimpiarItem"/>), no el crudo: los items que
    /// se recorren al generar el reporte (<c>data.ItemsEscaneados</c>) ya vienen limpios
    /// del índice de búsqueda, igual que en <see cref="ConstruirReporteDict"/>. Buscar por
    /// texto crudo era un bug real del original (_obtener_datos_item_especifico comparaba
    /// contra pd.read_excel sin limpiar) que dejaba Tipo de Proceso/Norma en blanco para
    /// casi todos los items en cuanto el texto crudo de la celda no coincidía exacto con
    /// su forma limpia (ceros a la izquierda, notación numérica, etc.).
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
    /// menciona. SHU no tiene columna de factura (siempre ""). Si la cantidad da 0 (celda
    /// vacía, un "0" explícito o texto que no es número) se fuerza a 1, calcando el
    /// "if not cantidad: cantidad = 1" al final de _obtener_datos_item_especifico.
    ///
    /// Clave por item LIMPIO, no crudo — mismo motivo que en
    /// <see cref="ObtenerPrimeraFilaReportePorItem"/>: data.ItemsEscaneados ya viene
    /// limpio del índice de búsqueda, así que buscar por texto crudo deja Model
    /// Code/Factura/Cantidad en blanco (o en su valor por defecto) para cualquier item
    /// cuyo texto crudo no coincida carácter por carácter con su forma limpia.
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

    /// <summary>Calca limpiar_item(): deja solo dígitos y recorta ceros a la izquierda.</summary>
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
    /// Imita cómo pandas (con dtype=str) muestra una celda numérica leída por openpyxl/xlrd:
    /// esas librerías devuelven un <c>int</c> de Python cuando el valor no tiene parte
    /// fraccionaria (por ejemplo la columna ITEM del reporte de Tipos de Proceso, que
    /// Excel guarda como número), así que dtype=str da "1285132" y no "1285132.0" — el
    /// sufijo decimal solo aparece si el valor de verdad tiene fracción. ExcelDataReader
    /// en cambio siempre entrega doubles, sin distinguir si el original era entero o
    /// flotante, así que esa distinción hay que recuperarla acá a partir del propio valor.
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

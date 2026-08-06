using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Unicode;

namespace EscanerVC.Core.Services;

/// <summary>Estadísticas de la base de datos general cargada.</summary>
public sealed record BaseVerificationStats(
    int TotalElementos,
    int ElementosIndexados,
    bool ArchivoCargado,
    string? NombreArchivo);

/// <summary>
/// Verifica items escaneados contra la "base de datos general" (un JSON con una lista
/// de objetos, cada uno con una clave EAN) y gestiona el "segundo índice": el conjunto
/// de items detectados como faltantes en esa base. Port de base_verification.py.
///
/// A diferencia del original, esta clase no lee/escribe segundo_indice.json por su
/// cuenta: ese archivo vive en la carpeta de datos de la app (igual que config.json e
/// indice.json), así que su persistencia es responsabilidad de <see cref="PersistenceService"/>;
/// aquí solo se expone el conjunto en memoria y la lógica para recalcularlo. La base de
/// datos general en cambio sí es una ruta arbitraria elegida por el usuario (como en el
/// original), por lo que su lectura/escritura se mantiene aquí.
/// </summary>
public sealed class BaseVerificationService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    public string? BasePath { get; private set; }
    public List<JsonObject> BaseData { get; private set; } = new();
    public Dictionary<string, JsonObject> EanIndex { get; } = new();
    public HashSet<string> SegundoIndice { get; set; } = new();

    /// <summary>Descarta la base de datos general cargada y su índice (ej. al limpiar la selección de archivo).</summary>
    public void Reset()
    {
        BasePath = null;
        BaseData = new List<JsonObject>();
        EanIndex.Clear();
        SegundoIndice = new HashSet<string>();
    }

    public bool CargarBaseDesdeRuta(string rutaArchivo)
    {
        if (!File.Exists(rutaArchivo))
        {
            return false;
        }

        try
        {
            var json = File.ReadAllText(rutaArchivo);
            if (JsonNode.Parse(json) is not JsonArray array)
            {
                return false;
            }

            BaseData = array.Select(n => n!.AsObject()).ToList();
            BasePath = rutaArchivo;
            CrearIndices();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void CrearIndices()
    {
        EanIndex.Clear();
        foreach (var item in BaseData)
        {
            var ean = ObtenerEanComoTexto(item);
            if (ean is not null)
            {
                EanIndex[ean] = item;
            }
        }
    }

    /// <summary>Verificación ultra-rápida (O(1)) de si un código ya está en la base general.</summary>
    public bool VerificarCodigoInmediato(string codigo) => EanIndex.ContainsKey(codigo);

    /// <summary>
    /// Agrega un registro ya armado externamente (ej. por <see cref="MissingItemCaptureService.ConstruirItemCompleto"/>,
    /// con datos capturados a mano) a la base en memoria. Port de las líneas de
    /// guardar_datos_capturados que hacen base_data.append(...)/ean_index[...]=...; a
    /// diferencia de <see cref="ProcesarCodigoFaltante"/> (que crea su propio stub), aquí
    /// el llamador ya construyó el registro completo. Igual que el original, no toca
    /// <see cref="SegundoIndice"/> — ese solo se recalcula en una actualización de índice.
    /// </summary>
    public void AgregarItemCompleto(JsonObject item)
    {
        BaseData.Add(item);
        var eanTexto = ObtenerEanComoTexto(item);
        if (eanTexto is not null)
        {
            EanIndex[eanTexto] = item;
        }
    }

    public JsonObject? ObtenerDatosItem(string ean) => EanIndex.GetValueOrDefault(ean);

    public List<string> VerificarItemsFaltantes(IEnumerable<string> items) =>
        items.Where(item => !EanIndex.ContainsKey(item)).ToList();

    /// <summary>
    /// Crea un registro "stub" para un item faltante (mismos campos y placeholders que
    /// procesar_codigo_faltante en base_verification.py) y lo agrega a la base en memoria.
    /// </summary>
    public bool ProcesarCodigoFaltante(string codigo)
    {
        try
        {
            JsonNode eanValue = long.TryParse(codigo, NumberStyles.Integer, CultureInfo.InvariantCulture, out var eanNumerico)
                ? JsonValue.Create(eanNumerico)
                : JsonValue.Create(codigo)!;

            var itemFaltante = new JsonObject
            {
                ["EAN"] = eanValue,
                ["DESCRIPTION"] = $"Item {codigo} - Datos capturados automáticamente",
                ["SALE PRICE"] = null,
                ["COMPANY"] = null,
                ["MODEL CODE"] = null,
                ["MARCA"] = "POR CAPTURAR",
                ["CUIDADO"] = null,
                ["CARACTERISTICAS"] = null,
                ["MEDIDAS"] = "POR CAPTURAR",
                ["CONTENIDO"] = null,
                ["MAGNITUD"] = null,
                ["DENOMINACION"] = null,
                ["LEYENDAS"] = null,
                ["EDAD "] = null,
                ["INSUMOS"] = "POR CAPTURAR",
                ["FORRO"] = null,
                ["TALLA"] = null,
                ["PAIS ORIGEN"] = "POR CAPTURAR",
                ["IMPORTADOR"] = "POR CAPTURAR",
                ["ITEM ESPAÑOL"] = "POR CAPTURAR",
                ["TYPE OF GOODS"] = "POR CAPTURAR",
                ["HS CODE"] = null,
                ["NORMA"] = "POR CAPTURAR",
                ["CODIGO FORMATO"] = "POR CAPTURAR",
                ["TIPO DE ETIQUETA"] = "POR CAPTURAR",
                ["CLIENTE"] = "POR CAPTURAR",
                ["LOGO NOM"] = 0,
                ["CONTENIDO.1"] = "PZA",
                ["LISTA"] = null,
                ["PAIS DE PROCEDENCIA"] = "POR CAPTURAR",
                ["NO DE INVENTARIO DE MEDICIÓN"] = null,
                ["FECHA_CAPTURA"] = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss.ffffff", CultureInfo.InvariantCulture),
                ["ESTADO"] = "PENDIENTE_REVISION",
            };

            BaseData.Add(itemFaltante);
            var eanTexto = ObtenerEanComoTexto(itemFaltante)!;
            EanIndex[eanTexto] = itemFaltante;
            SegundoIndice.Add(eanTexto);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public bool GuardarBaseDatos()
    {
        if (BasePath is null)
        {
            return false;
        }
        try
        {
            var array = new JsonArray(BaseData.Select(o => (JsonNode?)o.DeepClone()).ToArray());
            File.WriteAllText(BasePath, array.ToJsonString(JsonOptions));
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Recalcula el segundo índice: los items (crudos, tal como vienen del CLP/SHU vía
    /// <see cref="ExcelIndexService.ExtraerItemsCrudos"/>) que no están en la base
    /// general. Port de _crear_segundo_indice/_obtener_items_clp_shu.
    /// </summary>
    public void RecalcularSegundoIndice(IEnumerable<string> itemsClpShu) =>
        SegundoIndice = new HashSet<string>(itemsClpShu.Where(item => !EanIndex.ContainsKey(item)));

    public BaseVerificationStats ObtenerEstadisticas() => new(
        TotalElementos: BaseData.Count,
        ElementosIndexados: EanIndex.Count,
        ArchivoCargado: BasePath is not null,
        NombreArchivo: BasePath is not null ? Path.GetFileName(BasePath) : null);

    private static string? ObtenerEanComoTexto(JsonObject item)
    {
        if (!item.TryGetPropertyValue("EAN", out var node) || node is not JsonValue value)
        {
            return null;
        }
        if (value.TryGetValue<long>(out var l))
        {
            return l.ToString(CultureInfo.InvariantCulture);
        }
        if (value.TryGetValue<double>(out var d))
        {
            return d.ToString(CultureInfo.InvariantCulture);
        }
        if (value.TryGetValue<string>(out var s))
        {
            return s;
        }
        return value.ToString();
    }
}

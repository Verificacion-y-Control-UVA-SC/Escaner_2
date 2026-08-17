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
/// de objetos, cada uno con clave EAN) y lleva el "segundo índice": los items que salen
/// como faltantes en esa base. Port de base_verification.py.
///
/// Ojo: esta clase no lee ni escribe segundo_indice.json por su cuenta — ese archivo
/// vive junto a config.json e indice.json, así que guardarlo es trabajo de
/// <see cref="PersistenceService"/>. Aquí solo se expone el set en memoria y el cálculo.
/// La base de datos general sí es una ruta que elige el usuario a mano (como en el
/// original), así que su lectura/escritura se quedó aquí.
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
    /// Mete a la base en memoria un registro que ya viene armado desde afuera (por
    /// ejemplo, <see cref="MissingItemCaptureService.ConstruirItemCompleto"/> con datos
    /// capturados a mano). Equivale a las líneas de guardar_datos_capturados que hacen
    /// base_data.append(...)/ean_index[...]=.... A diferencia de
    /// <see cref="ProcesarCodigoFaltante"/> (que arma su propio stub), aquí el llamador ya
    /// trae el registro completo. Como en el original, no toca <see cref="SegundoIndice"/>;
    /// eso se recalcula aparte.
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
    /// Recalcula el segundo índice: items crudos del CLP/SHU (vía
    /// <see cref="ExcelIndexService.ExtraerItemsCrudos"/>) que no aparecen en la base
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

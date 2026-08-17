using System.Text.Json;
using System.Text.Json.Serialization;
using EscanerVC.Core.Json;

namespace EscanerVC.Core.Models;

/// <summary>
/// Espejo tipado de config.json. Los campos que no reconocemos se guardan tal cual en
/// <see cref="ExtensionData"/> para no perder nada al leer el config.json de una
/// instalación que todavía viene de la app Python original.
/// </summary>
public sealed class AppConfig
{
    [JsonPropertyName("clp")]
    public string Clp { get; set; } = "";

    [JsonPropertyName("shu")]
    public string Shu { get; set; } = "";

    [JsonPropertyName("reporte")]
    public string Reporte { get; set; } = "";

    [JsonPropertyName("base_datos")]
    public string BaseDatos { get; set; } = "";

    [JsonPropertyName("tipo_archivo_activo")]
    public string TipoArchivoActivo { get; set; } = "clp";

    [JsonPropertyName("ultima_actualizacion")]
    public string UltimaActualizacion { get; set; } = "Nunca";

    [JsonPropertyName("nombre_archivo_reporte")]
    public string NombreArchivoReporte { get; set; } = "";

    [JsonPropertyName("items_escaneados")]
    [JsonConverter(typeof(PythonStringListJsonConverter))]
    public List<string> ItemsEscaneados { get; set; } = new();

    [JsonPropertyName("total_escaneos")]
    [JsonConverter(typeof(FlexibleIntJsonConverter))]
    public int TotalEscaneos { get; set; } = 0;

    [JsonPropertyName("kpi_inicio")]
    public string KpiInicio { get; set; } = "";

    [JsonPropertyName("primer_escaneo")]
    public string PrimerEscaneo { get; set; } = "";

    [JsonPropertyName("ultimo_escaneo")]
    public string UltimoEscaneo { get; set; } = "";

    [JsonPropertyName("usuario")]
    public string? Usuario { get; set; }

    [JsonPropertyName("nombre_tecnico")]
    public string? NombreTecnico { get; set; }

    [JsonPropertyName("tema_oscuro")]
    public bool TemaOscuro { get; set; } = false;

    /// <summary>Claves de config.json no modeladas explícitamente; se conservan tal cual al guardar.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

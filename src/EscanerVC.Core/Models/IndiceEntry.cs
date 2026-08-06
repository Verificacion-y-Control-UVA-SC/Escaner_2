using System.Text.Json.Serialization;

namespace EscanerVC.Core.Models;

/// <summary>
/// Valor de una entrada del índice de búsqueda (indice.json), asociado a una clave
/// compuesta "{codigoDeBarras}|{item}". Mismos campos que la app Python original para
/// mantener compatibilidad de archivo.
/// </summary>
public sealed class IndiceEntry
{
    [JsonPropertyName("codigo")]
    public string Codigo { get; set; } = "";

    [JsonPropertyName("item")]
    public string Item { get; set; } = "";

    [JsonPropertyName("resultado")]
    public string Resultado { get; set; } = "";

    [JsonPropertyName("detalles")]
    public string Detalles { get; set; } = "";

    [JsonPropertyName("nom")]
    public string Nom { get; set; } = "";
}

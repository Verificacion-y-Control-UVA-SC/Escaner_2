using System.Text.Json.Serialization;

namespace EscanerVC_Admin.Models;

public sealed class Tecnico
{
    [JsonPropertyName("id")]
    public long Id { get; set; }

    [JsonPropertyName("usuario")]
    public string Usuario { get; set; } = string.Empty;

    [JsonPropertyName("nombre_tecnico")]
    public string? NombreTecnico { get; set; }

    [JsonPropertyName("created_at")]
    public DateTimeOffset CreatedAt { get; set; }
}

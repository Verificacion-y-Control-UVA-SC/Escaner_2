using System.Text.Json.Serialization;

namespace EscanerVC.Core.Models;

/// <summary>Registro de un intento de acceso (login), persistido en accesos_local.json.</summary>
public sealed class AccesoRecord
{
    [JsonPropertyName("fecha_hora")]
    public string FechaHora { get; set; } = "";

    [JsonPropertyName("usuario")]
    public string Usuario { get; set; } = "";

    [JsonPropertyName("resultado")]
    public string Resultado { get; set; } = ""; // "OK" | "FAIL"

    [JsonPropertyName("consecutivos_fallidos")]
    public int ConsecutivosFallidos { get; set; }

    [JsonPropertyName("usuario_registrado")]
    public string UsuarioRegistrado { get; set; } = "NO"; // "SI" | "NO"

    [JsonPropertyName("observaciones")]
    public string Observaciones { get; set; } = "";
}

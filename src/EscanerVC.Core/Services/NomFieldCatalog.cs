using System.Text.RegularExpressions;

namespace EscanerVC.Core.Services;

/// <summary>
/// Mapea la norma NOM de un item a los campos requeridos para capturar sus datos
/// faltantes. Port 1:1 de obtener_campos_por_nom() en Escaner_1_0_1a.py — mismas
/// normas, mismos campos y mismos placeholders de ejemplo.
/// </summary>
public static class NomFieldCatalog
{
    private static readonly Regex NomPattern = new(@"(NOM-\d+)", RegexOptions.Compiled);

    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> CamposPorNom =
        new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["NOM-004"] = new Dictionary<string, string>
            {
                ["INSUMOS"] = "Materiales/Insumos (ej: 100% poliéster)",
                ["FORRO"] = "Forro del producto",
                ["CUIDADO"] = "Instrucciones de cuidado (ej: Lavar en máquina con agua fría)",
                ["PAIS ORIGEN"] = "País de origen (ej: BANGLADESH)",
            },
            ["NOM-024"] = new Dictionary<string, string>
            {
                ["CARACTERISTICAS"] = "Características eléctricas (ej: BATERIA DE 3 V)",
                ["PAIS ORIGEN"] = "País de origen (ej: CHINA)",
            },
            ["NOM-015"] = new Dictionary<string, string>
            {
                ["EDAD "] = "Edad recomendada (ej: 8 AÑOS EN ADELANTE)",
                ["LEYENDAS"] = "Leyendas del producto",
                ["PAIS ORIGEN"] = "País de origen (ej: CHINA)",
            },
            ["NOM-020"] = new Dictionary<string, string>
            {
                ["INSUMOS"] = "Materiales/Insumos (ej: 100% poliéster)",
                ["FORRO"] = "Forro del producto",
                ["PAIS ORIGEN"] = "País de origen (ej: BANGLADESH)",
            },
            ["NOM-050"] = new Dictionary<string, string>
            {
                ["PAIS ORIGEN"] = "País de origen (ej: CHINA)",
                ["CONTENIDO"] = "Contenido del producto",
            },
            ["NOM-141"] = new Dictionary<string, string>
            {
                ["PAIS ORIGEN"] = "País de origen (ej: CHINA)",
                ["CONTENIDO"] = "Contenido del producto (ej: NETO: 9.5 g)",
                ["LEYENDAS"] = "Leyendas e ingredientes (ej: INGREDIENTES: ACEITE DE RICINO...)",
                ["DENOMINACION"] = "Denominación del producto (ej: PROTECTOR SOLAR PARA EL ROSTRO)",
            },
            ["NOM-189"] = new Dictionary<string, string>
            {
                ["PAIS ORIGEN"] = "País de origen (ej: FRANCIA)",
                ["CONTENIDO"] = "Contenido del producto (ej: CONT: 1 PZA)",
                ["LEYENDAS"] = "Leyendas del producto",
                ["DENOMINACION"] = "Denominación del producto",
            },
        };

    private static readonly IReadOnlyDictionary<string, string> CamposPorDefecto = new Dictionary<string, string>
    {
        ["MARCA"] = "Marca del producto",
        ["MEDIDAS"] = "Medidas del producto",
        ["PAIS ORIGEN"] = "País de origen",
    };

    /// <summary>Devuelve los campos requeridos (nombre -> placeholder) para la NOM dada.</summary>
    public static IReadOnlyDictionary<string, string> ObtenerCamposPorNom(string? nom)
    {
        if (!string.IsNullOrEmpty(nom))
        {
            var match = NomPattern.Match(nom.ToUpperInvariant());
            if (match.Success && CamposPorNom.TryGetValue(match.Groups[1].Value, out var campos))
            {
                return campos;
            }
        }
        return CamposPorDefecto;
    }
}

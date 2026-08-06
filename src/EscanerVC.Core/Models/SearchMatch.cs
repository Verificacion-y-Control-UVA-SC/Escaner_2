namespace EscanerVC.Core.Models;

public enum TipoCoincidencia
{
    /// <summary>El código escaneado coincide exactamente con el segmento de código de la clave.</summary>
    Exacta,
    /// <summary>El código escaneado aparece como subcadena dentro del segmento de código de la clave.</summary>
    Parcial,
    /// <summary>Coincidencia por los últimos 8 dígitos del código (último recurso).</summary>
    Final
}

/// <summary>Resultado de una búsqueda de código, análogo al dict "coincidencia" de la app original.</summary>
public sealed record SearchMatch(
    string Clave,
    string Item,
    string Resultado,
    string Detalles,
    string Nom,
    TipoCoincidencia TipoCoincidencia);

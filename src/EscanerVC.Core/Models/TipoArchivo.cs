namespace EscanerVC.Core.Models;

/// <summary>Tipo de archivo de códigos activo: CLP o SHU.</summary>
public enum TipoArchivo
{
    Clp,
    Shu
}

public static class TipoArchivoExtensions
{
    /// <summary>Convierte desde el string persistido en config.json ("clp"/"shu").</summary>
    public static TipoArchivo ParseConfigValue(string? value) =>
        string.Equals(value, "shu", StringComparison.OrdinalIgnoreCase) ? TipoArchivo.Shu : TipoArchivo.Clp;

    /// <summary>Valor a persistir en config.json.</summary>
    public static string ToConfigValue(this TipoArchivo tipo) =>
        tipo == TipoArchivo.Shu ? "shu" : "clp";
}

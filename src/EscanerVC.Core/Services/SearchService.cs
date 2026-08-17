using EscanerVC.Core.Models;

namespace EscanerVC.Core.Services;

/// <summary>
/// Busca códigos en el índice replicando las 3 estrategias en cascada de buscar_codigo()
/// en Escaner_1_0_1a.py: exacta, luego parcial, luego últimos 8 dígitos como último
/// recurso. La diferencia es que aquí precalculamos un par de diccionarios al construir
/// el servicio en vez de recorrer todo el índice en cada búsqueda, así que las
/// estrategias 1 y 3 quedan en O(1). La 2 (subcadena en cualquier posición) no se puede
/// volver O(1) con un hash normal, pero al menos iteramos solo sobre los códigos únicos
/// y no sobre cada clave del índice.
/// Quitamos la caché de resultados por código que tenía el original (y que igual solo
/// cubría la estrategia 3, medio a medias): ya no aporta nada con 1 y 3 en O(1).
/// </summary>
public sealed class SearchService
{
    private readonly Dictionary<string, IndiceEntry> _indice;
    private readonly Dictionary<string, List<string>> _clavesPorCodigo;
    private readonly Dictionary<string, List<string>> _codigosPorSufijo8;

    public SearchService(Dictionary<string, IndiceEntry> indice)
    {
        _indice = indice;
        _clavesPorCodigo = new Dictionary<string, List<string>>();

        foreach (var (clave, entry) in indice)
        {
            if (!_clavesPorCodigo.TryGetValue(entry.Codigo, out var claves))
            {
                claves = new List<string>();
                _clavesPorCodigo[entry.Codigo] = claves;
            }
            claves.Add(clave);
        }

        _codigosPorSufijo8 = new Dictionary<string, List<string>>();
        foreach (var codigo in _clavesPorCodigo.Keys)
        {
            if (codigo.Length < 8)
            {
                continue;
            }
            var sufijo = codigo[^8..];
            if (!_codigosPorSufijo8.TryGetValue(sufijo, out var codigos))
            {
                codigos = new List<string>();
                _codigosPorSufijo8[sufijo] = codigos;
            }
            codigos.Add(codigo);
        }
    }

    public IReadOnlyList<SearchMatch> Buscar(string codigoEscaneado)
    {
        var codigoLimpio = new string((codigoEscaneado ?? "").Where(char.IsDigit).ToArray());
        if (codigoLimpio.Length == 0)
        {
            return Array.Empty<SearchMatch>();
        }

        if (_clavesPorCodigo.TryGetValue(codigoLimpio, out var clavesExactas) && clavesExactas.Count > 0)
        {
            return clavesExactas.Select(c => ToMatch(c, TipoCoincidencia.Exacta)).ToList();
        }

        var codigosParciales = _clavesPorCodigo.Keys
            .Where(codigo => codigo.Contains(codigoLimpio, StringComparison.Ordinal))
            .ToList();
        if (codigosParciales.Count > 0)
        {
            return codigosParciales
                .SelectMany(codigo => _clavesPorCodigo[codigo])
                .Select(c => ToMatch(c, TipoCoincidencia.Parcial))
                .ToList();
        }

        if (codigoLimpio.Length >= 8)
        {
            var sufijo = codigoLimpio[^8..];
            if (_codigosPorSufijo8.TryGetValue(sufijo, out var codigosFinales) && codigosFinales.Count > 0)
            {
                return codigosFinales
                    .SelectMany(codigo => _clavesPorCodigo[codigo])
                    .Select(c => ToMatch(c, TipoCoincidencia.Final))
                    .ToList();
            }
        }

        return Array.Empty<SearchMatch>();
    }

    private SearchMatch ToMatch(string clave, TipoCoincidencia tipo)
    {
        var entry = _indice[clave];
        return new SearchMatch(clave, entry.Item, entry.Resultado, entry.Detalles, entry.Nom, tipo);
    }
}

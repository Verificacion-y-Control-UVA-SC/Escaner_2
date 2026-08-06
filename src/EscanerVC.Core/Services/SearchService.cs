using EscanerVC.Core.Models;

namespace EscanerVC.Core.Services;

/// <summary>
/// Busca códigos escaneados dentro del índice cargado, replicando las 3 estrategias en
/// cascada de buscar_codigo() en Escaner_1_0_1a.py (exacta -> parcial -> últimos 8
/// dígitos), pero precalculando estructuras auxiliares al construirse en vez de recorrer
/// todo el índice en cada búsqueda:
///   - Estrategia 1 (exacta) y 3 (sufijo de 8 dígitos) pasan de O(n) por búsqueda a O(1).
///   - Estrategia 2 (subcadena arbitraria en cualquier posición) no es reducible a O(1)
///     con una estructura de hash simple; aquí se itera solo sobre los códigos ÚNICOS
///     en vez de sobre todas las claves del índice, lo que igual reduce el costo cuando
///     varios items comparten código de barras.
/// A diferencia del original, no se mantiene una caché de resultados por código: con
/// las estrategias 1 y 3 ya en O(1) esa caché (que en el original solo cubría la
/// estrategia 3, de forma inconsistente) dejó de aportar valor real.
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

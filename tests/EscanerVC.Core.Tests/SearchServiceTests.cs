using EscanerVC.Core.Models;
using EscanerVC.Core.Services;

namespace EscanerVC.Core.Tests;

public class SearchServiceTests
{
    private static Dictionary<string, IndiceEntry> IndiceDePrueba() => new()
    {
        ["12345678|ITEM-A"] = new IndiceEntry { Codigo = "12345678", Item = "ITEM-A", Resultado = "CUMPLE", Detalles = "det-a", Nom = "NOM-004" },
        ["99912345678|ITEM-B"] = new IndiceEntry { Codigo = "99912345678", Item = "ITEM-B", Resultado = "SIN DATOS", Detalles = "", Nom = "" },
        ["555512345678|ITEM-C"] = new IndiceEntry { Codigo = "555512345678", Item = "ITEM-C", Resultado = "SIN CRITERIO", Detalles = "det-c", Nom = "NOM-050" },
    };

    [Fact]
    public void Buscar_CoincidenciaExacta_TieneMayorPrioridad()
    {
        var service = new SearchService(IndiceDePrueba());

        var resultados = service.Buscar("12345678");

        var match = Assert.Single(resultados);
        Assert.Equal(TipoCoincidencia.Exacta, match.TipoCoincidencia);
        Assert.Equal("ITEM-A", match.Item);
    }

    [Fact]
    public void Buscar_SinCoincidenciaExacta_CaeASubcadena()
    {
        var service = new SearchService(IndiceDePrueba());

        // "912345678" es subcadena de "99912345678", pero no coincide con ningún código completo.
        var resultados = service.Buscar("912345678");

        var match = Assert.Single(resultados);
        Assert.Equal(TipoCoincidencia.Parcial, match.TipoCoincidencia);
        Assert.Equal("ITEM-B", match.Item);
    }

    [Fact]
    public void Buscar_SinExactaNiParcial_CaeAUltimos8Digitos()
    {
        // Índice dedicado (no el compartido IndiceDePrueba): sus 3 códigos comparten a
        // propósito el sufijo "12345678", así que reusarlo aquí haría que los 3 matchearan
        // por tier 3 en vez de solo uno, y volvería la prueba ambigua.
        var indice = new Dictionary<string, IndiceEntry>
        {
            ["555512345678|ITEM-C"] = new IndiceEntry { Codigo = "555512345678", Item = "ITEM-C", Resultado = "SIN CRITERIO", Detalles = "det-c", Nom = "NOM-050" },
        };
        var service = new SearchService(indice);

        // Los últimos 8 dígitos de "555512345678" son "12345678", pero como código completo
        // "000012345678" no existe ni es subcadena de "555512345678".
        var resultados = service.Buscar("000012345678");

        var match = Assert.Single(resultados);
        Assert.Equal(TipoCoincidencia.Final, match.TipoCoincidencia);
        Assert.Equal("ITEM-C", match.Item);
    }

    [Fact]
    public void Buscar_CodigoInexistente_NoDevuelveResultados()
    {
        var service = new SearchService(IndiceDePrueba());

        Assert.Empty(service.Buscar("00000000"));
    }

    [Fact]
    public void Buscar_IgnoraCaracteresNoNumericos()
    {
        var service = new SearchService(IndiceDePrueba());

        var resultados = service.Buscar("1-2345.678");

        var match = Assert.Single(resultados);
        Assert.Equal(TipoCoincidencia.Exacta, match.TipoCoincidencia);
    }

    [Fact]
    public void Buscar_SobreIndiceRealClp_EncuentraElItemCorrecto()
    {
        var fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures");
        var indexService = new ExcelIndexService();
        var indice = indexService.ConstruirIndice(
            Path.Combine(fixture, "Archivo CLP.xls"),
            Path.Combine(fixture, "Archivos TIpos de Proceso CLP.xlsx"),
            TipoArchivo.Clp).Indice;

        var search = new SearchService(indice);

        var resultados = search.Buscar("29860000327785901012");

        var match = Assert.Single(resultados);
        Assert.Equal(TipoCoincidencia.Exacta, match.TipoCoincidencia);
        Assert.Equal("333642", match.Item);
    }
}

using System.Text.Json;
using EscanerVC.Core.Models;
using EscanerVC.Core.Services;

namespace EscanerVC.Core.Tests;

/// <summary>
/// Verifica ExcelIndexService contra los archivos de prueba REALES del repo original
/// ("Archivos de prueba/*"), comparando el índice resultante contra un "golden" generado
/// ejecutando el algoritmo original en Python/pandas sobre esos mismos archivos
/// (ver scripts/golden_index.py). Esto valida paridad de comportamiento real, no solo
/// que el código compile.
/// </summary>
public class ExcelIndexServiceTests
{
    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    private static Dictionary<string, IndiceEntry> LoadGolden(string name)
    {
        var json = File.ReadAllText(Fixture(name));
        return JsonSerializer.Deserialize<Dictionary<string, IndiceEntry>>(json)!;
    }

    [Fact]
    public void ConstruirIndice_Clp_CoincideExactamenteConElGoldenDePython()
    {
        var service = new ExcelIndexService();

        var result = service.ConstruirIndice(
            Fixture("Archivo CLP.xls"),
            Fixture("Archivos TIpos de Proceso CLP.xlsx"),
            TipoArchivo.Clp);

        Assert.Equal(1380, result.ItemsProcesados);
        Assert.Equal(1380, result.ItemsConDatos);
        Assert.Equal(128, result.Duplicados);
        Assert.Equal(1252, result.Indice.Count);

        var golden = LoadGolden("golden_clp_indice.json");
        AssertIndicesIguales(golden, result.Indice);
    }

    [Fact]
    public void ConstruirIndice_Shu_CoincideExactamenteConElGoldenDePython()
    {
        var service = new ExcelIndexService();

        var result = service.ConstruirIndice(
            Fixture("Archivo SHU.xls"),
            Fixture("Tipos de proceso para SHU.xlsx"),
            TipoArchivo.Shu);

        Assert.Equal(1024, result.ItemsProcesados);
        Assert.Equal(1024, result.ItemsConDatos);
        Assert.Equal(0, result.Duplicados);
        Assert.Equal(1024, result.Indice.Count);

        var golden = LoadGolden("golden_shu_indice.json");
        AssertIndicesIguales(golden, result.Indice);
    }

    [Fact]
    public void ExtraerItemsCrudos_Clp_NoAplicaLimpiezaDeDigitos()
    {
        var service = new ExcelIndexService();

        var items = service.ExtraerItemsCrudos(Fixture("Archivo CLP.xls"), TipoArchivo.Clp);

        Assert.NotEmpty(items);
        Assert.Contains("333642", items);
        // Crudo: no se recortan ceros a la izquierda ni se limpia formato (a diferencia de LimpiarItem).
        Assert.All(items, item => Assert.False(string.IsNullOrWhiteSpace(item)));
    }

    [Theory]
    [InlineData("0333642", "333642")]
    [InlineData("000", "")]
    [InlineData("  123-ABC  ", "123")]
    [InlineData("", "")]
    [InlineData("nan", "")]
    public void LimpiarItem_ReplicaLaLimpiezaDePython(string entrada, string esperado)
    {
        Assert.Equal(esperado, ExcelIndexService.LimpiarItem(entrada));
    }

    private static void AssertIndicesIguales(Dictionary<string, IndiceEntry> esperado, Dictionary<string, IndiceEntry> actual)
    {
        Assert.Equal(esperado.Count, actual.Count);
        foreach (var (clave, entryEsperado) in esperado)
        {
            Assert.True(actual.TryGetValue(clave, out var entryActual), $"Falta la clave '{clave}' en el índice generado por C#.");
            Assert.Equal(entryEsperado.Codigo, entryActual!.Codigo);
            Assert.Equal(entryEsperado.Item, entryActual.Item);
            Assert.Equal(entryEsperado.Resultado, entryActual.Resultado);
            Assert.Equal(entryEsperado.Detalles, entryActual.Detalles);
            Assert.Equal(entryEsperado.Nom, entryActual.Nom);
        }
    }
}

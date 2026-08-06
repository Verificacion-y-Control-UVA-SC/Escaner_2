using System.Text.Json.Nodes;
using EscanerVC.Core.Services;

namespace EscanerVC.Core.Tests;

public class BaseVerificationServiceTests : IDisposable
{
    private readonly string _tempDir;

    public BaseVerificationServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "EscanerVC.Tests." + Guid.NewGuid());
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);

    private string CrearBaseDatosPrueba()
    {
        var json = """
        [
          { "EAN": 333642, "DESCRIPTION": "Sillin de bicicleta", "MARCA": "ACME" },
          { "EAN": "4236893", "DESCRIPTION": "Calzado", "MARCA": "OTRA" }
        ]
        """;
        var path = Path.Combine(_tempDir, "base_datos.json");
        File.WriteAllText(path, json);
        return path;
    }

    [Fact]
    public void CargarBaseDesdeRuta_IndexaPorEanComoTexto()
    {
        var service = new BaseVerificationService();

        var cargado = service.CargarBaseDesdeRuta(CrearBaseDatosPrueba());

        Assert.True(cargado);
        Assert.Equal(2, service.BaseData.Count);
        Assert.True(service.VerificarCodigoInmediato("333642"));
        Assert.True(service.VerificarCodigoInmediato("4236893"));
        Assert.False(service.VerificarCodigoInmediato("999999"));
    }

    [Fact]
    public void VerificarItemsFaltantes_DevuelveSoloLosQueNoEstanEnLaBase()
    {
        var service = new BaseVerificationService();
        service.CargarBaseDesdeRuta(CrearBaseDatosPrueba());

        var faltantes = service.VerificarItemsFaltantes(new[] { "333642", "4236893", "7777777" });

        Assert.Equal(new[] { "7777777" }, faltantes);
    }

    [Fact]
    public void ProcesarCodigoFaltante_CreaStubConEstadoPendienteYLoIndexa()
    {
        var service = new BaseVerificationService();
        service.CargarBaseDesdeRuta(CrearBaseDatosPrueba());

        var ok = service.ProcesarCodigoFaltante("555555");

        Assert.True(ok);
        Assert.True(service.VerificarCodigoInmediato("555555"));
        Assert.Contains("555555", service.SegundoIndice);

        var item = service.ObtenerDatosItem("555555");
        Assert.NotNull(item);
        Assert.Equal("PENDIENTE_REVISION", item!["ESTADO"]!.GetValue<string>());
        Assert.Equal("POR CAPTURAR", item["MARCA"]!.GetValue<string>());
        Assert.Equal(555555L, item["EAN"]!.GetValue<long>());
    }

    [Fact]
    public void GuardarBaseDatos_PersisteLosCambiosEnElArchivoOriginal()
    {
        var path = CrearBaseDatosPrueba();
        var service = new BaseVerificationService();
        service.CargarBaseDesdeRuta(path);
        service.ProcesarCodigoFaltante("111111");

        var guardado = service.GuardarBaseDatos();

        Assert.True(guardado);

        var relectura = new BaseVerificationService();
        relectura.CargarBaseDesdeRuta(path);
        Assert.Equal(3, relectura.BaseData.Count);
        Assert.True(relectura.VerificarCodigoInmediato("111111"));
    }

    [Fact]
    public void RecalcularSegundoIndice_SoloIncluyeItemsAusentesDeLaBase()
    {
        var service = new BaseVerificationService();
        service.CargarBaseDesdeRuta(CrearBaseDatosPrueba());

        service.RecalcularSegundoIndice(new[] { "333642", "4236893", "1010101", "1010101" });

        Assert.Single(service.SegundoIndice);
        Assert.Contains("1010101", service.SegundoIndice);
    }
}

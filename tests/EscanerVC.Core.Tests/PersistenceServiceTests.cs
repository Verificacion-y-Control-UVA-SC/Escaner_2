using EscanerVC.Core.Models;
using EscanerVC.Core.Services;

namespace EscanerVC.Core.Tests;

/// <summary>
/// Usa PersistenceService.ForDirectory para apuntar a una carpeta temporal en vez de
/// la carpeta real de Documentos del usuario que ejecuta las pruebas.
/// </summary>
public class PersistenceServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly PersistenceService _service;

    public PersistenceServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "EscanerVC.Tests." + Guid.NewGuid());
        _service = PersistenceService.ForDirectory(_tempDir);
    }

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);

    [Fact]
    public void LoadConfig_SinArchivoPrevio_DevuelveConfiguracionPorDefecto()
    {
        var config = _service.LoadConfig();

        Assert.Equal("", config.Clp);
        Assert.Equal("clp", config.TipoArchivoActivo);
        Assert.Equal("Nunca", config.UltimaActualizacion);
        Assert.Empty(config.ItemsEscaneados);
        Assert.Equal(0, config.TotalEscaneos);
    }

    [Fact]
    public void SaveConfig_LuegoLoadConfig_PreservaLosValores()
    {
        var config = _service.LoadConfig();
        config.Clp = @"C:\ruta\archivo.xls";
        config.TipoArchivoActivo = "shu";
        config.ItemsEscaneados = new List<string> { "A1", "A2" };
        config.TotalEscaneos = 42;

        _service.SaveConfig(config);
        var recargado = _service.LoadConfig();

        Assert.Equal(config.Clp, recargado.Clp);
        Assert.Equal("shu", recargado.TipoArchivoActivo);
        Assert.Equal(new[] { "A1", "A2" }, recargado.ItemsEscaneados);
        Assert.Equal(42, recargado.TotalEscaneos);
    }

    [Fact]
    public void LoadConfig_LeeItemsEscaneadosEnFormatoReprDePython()
    {
        // config.json escrito por la app Python original con str(list(...)) en vez de un array JSON real.
        File.WriteAllText(_service.ConfigPath, """{ "items_escaneados": "['ITEM1', 'ITEM2']", "total_escaneos": "7" }""");

        var config = _service.LoadConfig();

        Assert.Equal(new[] { "ITEM1", "ITEM2" }, config.ItemsEscaneados);
        Assert.Equal(7, config.TotalEscaneos);
    }

    [Fact]
    public void LoadConfig_SincronizaNombreArchivoReporteSiFalta()
    {
        File.WriteAllText(_service.ConfigPath, """{ "reporte": "C:\\tipos_proceso.xlsx" }""");

        var config = _service.LoadConfig();

        Assert.Equal(config.Reporte, config.NombreArchivoReporte);
    }

    [Fact]
    public void Indice_SaveYLoad_RoundTrip()
    {
        var indice = new Dictionary<string, IndiceEntry>
        {
            ["123|ABC"] = new IndiceEntry { Codigo = "123", Item = "ABC", Resultado = "CUMPLE", Detalles = "d", Nom = "NOM-004" },
        };

        _service.SaveIndice(indice);
        var recargado = _service.LoadIndice();

        Assert.Single(recargado);
        Assert.Equal("ABC", recargado["123|ABC"].Item);
    }

    [Fact]
    public void SegundoIndice_SaveYLoad_RoundTrip()
    {
        _service.SaveSegundoIndice(new[] { "111", "222" });

        var recargado = _service.LoadSegundoIndice();

        Assert.Equal(new HashSet<string> { "111", "222" }, recargado);
    }

    [Fact]
    public void AppendAcceso_AcumulaRegistrosEnElArchivo()
    {
        _service.AppendAcceso(new AccesoRecord { Usuario = "tecnico1", Resultado = "OK" });
        _service.AppendAcceso(new AccesoRecord { Usuario = "tecnico1", Resultado = "FAIL", ConsecutivosFallidos = 1 });

        var accesos = _service.LoadAccesos();

        Assert.Equal(2, accesos.Count);
        Assert.Equal("FAIL", accesos[1].Resultado);
        Assert.Equal(1, accesos[1].ConsecutivosFallidos);
    }

    [Fact]
    public void AppendItemFaltantePermanente_NoDuplicaSiYaExiste()
    {
        var agregado1 = _service.AppendItemFaltantePermanente("333642");
        var agregado2 = _service.AppendItemFaltantePermanente("333642");
        var agregado3 = _service.AppendItemFaltantePermanente("4236893");

        Assert.True(agregado1);
        Assert.False(agregado2);
        Assert.True(agregado3);
        Assert.Equal(new[] { "333642", "4236893" }, _service.LoadItemsFaltantesPermanentes());
    }

    [Fact]
    public void LimpiarItemsFaltantesPermanentes_DejaLaListaVacia()
    {
        _service.AppendItemFaltantePermanente("333642");

        _service.LimpiarItemsFaltantesPermanentes();

        Assert.Empty(_service.LoadItemsFaltantesPermanentes());
    }
}

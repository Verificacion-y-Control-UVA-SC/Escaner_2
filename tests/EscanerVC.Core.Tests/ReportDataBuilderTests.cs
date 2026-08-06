using EscanerVC.Core.Models;
using EscanerVC.Core.Services;

namespace EscanerVC.Core.Tests;

/// <summary>
/// Contra el CLP real de "Archivos de prueba", comparado con un golden generado
/// ejecutando la lógica original en Python/pandas (ver scripts/golden_report_data.py).
/// </summary>
public class ReportDataBuilderTests
{
    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    private static AppConfig ConfigClp() => new()
    {
        Clp = Fixture("Archivo CLP.xls"),
        Reporte = Fixture("Archivos TIpos de Proceso CLP.xlsx"),
        TipoArchivoActivo = "clp",
    };

    [Fact]
    public void Construir_TiposDeProcesoYPiezas_CoincideConElGoldenDePython()
    {
        var builder = new ReportDataBuilder(new ExcelIndexService());
        var config = ConfigClp();

        var data = builder.Construir(config, itemsFaltantesActuales: Array.Empty<string>(), todosLosItemsEscaneados: Array.Empty<string>());

        Assert.Equal(496, data.TotalItemsEmbarque);

        var tiposEsperados = new Dictionary<string, int>
        {
            ["SIN NORMA"] = 44,
            ["COSTURA"] = 153,
            ["CUMPLE"] = 245,
            ["ADHERIBLE"] = 54,
        };
        Assert.Equal(tiposEsperados, data.TiposProceso);

        Assert.Equal(1260.0, data.CantidadesProceso["SIN NORMA"]);
        Assert.Equal(3899.0, data.CantidadesProceso["COSTURA"]);
        Assert.Equal(6509.0, data.CantidadesProceso["CUMPLE"]);
        Assert.Equal(2455.0, data.CantidadesProceso["ADHERIBLE"]);

        Assert.Equal(7769, data.SinEtiquetarPiezas);
        Assert.Equal(6354, data.EtiquetadosPiezas);
    }

    [Fact]
    public void Construir_ItemsFaltantesActuales_TienePrioridadSobreElHistorico()
    {
        var builder = new ReportDataBuilder(new ExcelIndexService());
        var config = ConfigClp();

        var data = builder.Construir(config, itemsFaltantesActuales: new[] { "A", "B" }, todosLosItemsEscaneados: new[] { "X", "Y", "Z" });

        Assert.Equal(new[] { "A", "B" }, data.ItemsEscaneados);
    }

    [Fact]
    public void Construir_SinItemsFaltantesActuales_CaeAlHistoricoCompleto()
    {
        var builder = new ReportDataBuilder(new ExcelIndexService());
        var config = ConfigClp();

        var data = builder.Construir(config, itemsFaltantesActuales: Array.Empty<string>(), todosLosItemsEscaneados: new[] { "X", "Y", "Z" });

        Assert.Equal(new[] { "X", "Y", "Z" }, data.ItemsEscaneados);
    }

    [Fact]
    public void Construir_ObjetivoKpiYPorcentaje_SeCalculanSobreTotalItemsEmbarque()
    {
        var builder = new ReportDataBuilder(new ExcelIndexService());
        var config = ConfigClp();

        var data = builder.Construir(config, itemsFaltantesActuales: Array.Empty<string>(),
            todosLosItemsEscaneados: Enumerable.Range(1, 50).Select(i => $"ITEM{i}").ToArray());

        Assert.Equal(496, data.ObjetivoKpi);
        Assert.Equal(50.0 / 496.0 * 100.0, data.PorcentajeKpi, precision: 6);
    }

    [Fact]
    public void Construir_NombreTecnico_UsaNombreTecnicoSiExiste()
    {
        var builder = new ReportDataBuilder(new ExcelIndexService());
        var config = ConfigClp();
        config.NombreTecnico = "Ana";
        config.Usuario = "ana.usuario";

        var data = builder.Construir(config, Array.Empty<string>(), Array.Empty<string>());

        Assert.Equal("Ana", data.NombreTecnico);
    }

    [Fact]
    public void Construir_NombreTecnico_CaeAUsuarioSiNombreTecnicoEsNull()
    {
        var builder = new ReportDataBuilder(new ExcelIndexService());
        var config = ConfigClp();
        config.NombreTecnico = null;
        config.Usuario = "ana.usuario";

        var data = builder.Construir(config, Array.Empty<string>(), Array.Empty<string>());

        Assert.Equal("ana.usuario", data.NombreTecnico);
    }

    [Fact]
    public void Construir_NombreTecnico_UsaValorPorDefectoSiNadaConfigurado()
    {
        var builder = new ReportDataBuilder(new ExcelIndexService());
        var config = ConfigClp();
        config.NombreTecnico = null;
        config.Usuario = null;

        var data = builder.Construir(config, Array.Empty<string>(), Array.Empty<string>());

        Assert.Equal("Ejecutivo Técnico desconocido", data.NombreTecnico);
    }

    [Fact]
    public void Construir_NombreReporte_LimpiaPrefijoTipoDeProcesoYExtension()
    {
        var builder = new ReportDataBuilder(new ExcelIndexService());
        var config = ConfigClp();
        config.NombreArchivoReporte = @"C:\ruta\TIPO DE PROCESO CONTENEDOR MX25000283.xlsx";

        var data = builder.Construir(config, Array.Empty<string>(), Array.Empty<string>());

        Assert.Equal("CONTENEDOR MX25000283", data.NombreReporte);
    }

    [Fact]
    public void Construir_SinArchivosConfigurados_DevuelveDatosVaciosSinLanzar()
    {
        var builder = new ReportDataBuilder(new ExcelIndexService());
        var config = new AppConfig();

        var data = builder.Construir(config, Array.Empty<string>(), Array.Empty<string>());

        Assert.Equal(0, data.TotalItemsEmbarque);
        Assert.Empty(data.TiposProceso);
        Assert.Equal("No configurado", data.NombreReporte);
    }
}

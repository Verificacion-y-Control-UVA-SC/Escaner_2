using EscanerVC.Core.Models;
using EscanerVC.Core.Services;

namespace EscanerVC.Core.Tests;

/// <summary>
/// Cubre los lookups agregados en la Fase 2 para el generador de reportes, contra el CLP
/// real de "Archivos de prueba" (valores confirmados con scripts/golden_report_data.py).
/// </summary>
public class ExcelIndexServiceReportLookupsTests
{
    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    [Fact]
    public void ObtenerDetallesPorItem_TomaLaPrimeraFilaCuandoElItemSeRepite()
    {
        var service = new ExcelIndexService();

        // "333642" aparece 2 veces en Archivo CLP.xls con el mismo model/factura/cantidad;
        // sirve para confirmar que se usa la primera coincidencia (no la última).
        var detalles = service.ObtenerDetallesPorItem(Fixture("Archivo CLP.xls"), TipoArchivo.Clp);

        Assert.True(detalles.TryGetValue("333642", out var detalle));
        Assert.Equal("8315962", detalle!.ModelCode);
        Assert.Equal("MX25000283", detalle.Factura);
        Assert.Equal(21.0, detalle.Cantidad);
    }

    [Fact]
    public void ObtenerDetallesPorItem_OtroItem()
    {
        var service = new ExcelIndexService();

        var detalles = service.ObtenerDetallesPorItem(Fixture("Archivo CLP.xls"), TipoArchivo.Clp);

        Assert.True(detalles.TryGetValue("4236893", out var detalle));
        Assert.Equal("8618769", detalle!.ModelCode);
        Assert.Equal("MX25000283", detalle.Factura);
        Assert.Equal(10.0, detalle.Cantidad);
    }

    [Fact]
    public void ObtenerDetallesPorItem_ItemInexistente_NoTieneEntrada()
    {
        var service = new ExcelIndexService();

        var detalles = service.ObtenerDetallesPorItem(Fixture("Archivo CLP.xls"), TipoArchivo.Clp);

        Assert.False(detalles.ContainsKey("NOEXISTE123"));
    }

    [Fact]
    public void ObtenerPrimeraFilaReportePorItem_CoincideConElGolden()
    {
        var service = new ExcelIndexService();

        var map = service.ObtenerPrimeraFilaReportePorItem(Fixture("Archivos TIpos de Proceso CLP.xlsx"));

        var fila333642 = map["333642"];
        Assert.Equal("SIN NORMA", fila333642.TipoProceso);
        Assert.Equal("SIN NORMA", fila333642.Norma);
        Assert.Equal("SIN NORMA", fila333642.Criterio);
        Assert.Equal("SILLINES (ASIENTOS PARA BICICLETAS)", fila333642.Descripcion);

        var fila4236893 = map["4236893"];
        Assert.Equal("COSTURA", fila4236893.TipoProceso);
        Assert.Equal("NOM-020-SCFI-1997", fila4236893.Norma);
        Assert.Equal("INSUMOS", fila4236893.Criterio);
        Assert.Equal("CALZADO PARA HOMBRES O JOVENES QUE CUBRE EL TOBILLO, CORTE TEXTIL Y SUELA DE CAUCHO O PLASTICO", fila4236893.Descripcion);
    }

    [Fact]
    public void ExtraerItemsConCantidad_DevuelveUnaEntradaPorFilaSinDeduplicar()
    {
        var service = new ExcelIndexService();

        var filas = service.ExtraerItemsConCantidad(Fixture("Archivo CLP.xls"), TipoArchivo.Clp);

        // "333642" aparece 2 veces en el archivo -> 2 entradas, no 1.
        Assert.Equal(2, filas.Count(f => f.Item == "333642"));
        Assert.All(filas, f => Assert.True(f.Cantidad >= 0));
    }
}

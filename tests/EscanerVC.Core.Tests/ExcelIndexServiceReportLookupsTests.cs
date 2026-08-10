using ClosedXML.Excel;
using EscanerVC.Core.Models;
using EscanerVC.Core.Services;

namespace EscanerVC.Core.Tests;

/// <summary>
/// Cubre los lookups agregados en la Fase 2 para el generador de reportes, contra el CLP
/// real de "Archivos de prueba" (valores confirmados con scripts/golden_report_data.py).
/// </summary>
public class ExcelIndexServiceReportLookupsTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "EscanerVC.Tests." + Guid.NewGuid());

    public ExcelIndexServiceReportLookupsTests() => Directory.CreateDirectory(_tempDir);

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);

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

    // ---- Regresión: los items escaneados (data.ItemsEscaneados) siempre vienen en su
    // forma LIMPIA (ver ExcelIndexService.LimpiarItem, mismo valor que IndiceEntry.Item).
    // Si un item en el CLP/SHU o en el reporte de Tipos de Proceso está escrito con ceros
    // a la izquierda, estos lookups deben encontrarlo igual — buscar por el texto crudo
    // sin limpiar (bug reportado por el usuario: Cantidad siempre 1 y Model/Factura/Tipo/
    // Norma en blanco para casi todos los items exportados) fallaría aquí.

    private string CrearClpXlsxConItem(string itemCrudo, string modelo, string factura, string cantidad)
    {
        var path = Path.Combine(_tempDir, "clp_" + Guid.NewGuid() + ".xlsx");
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Hoja1");
        ws.Cell(1, 1).Value = "ITEM"; // encabezado, fila 0 se ignora al leer
        ws.Cell(2, 1).Value = itemCrudo;         // columna A: item
        ws.Cell(2, 7).Value = modelo;            // columna G: modelo
        ws.Cell(2, 9).Value = cantidad;           // columna I: cantidad
        ws.Cell(2, 25).Value = factura;          // columna Y: factura
        wb.SaveAs(path);
        return path;
    }

    private string CrearReporteXlsxConItem(string itemCrudo, string tipoProceso, string norma)
    {
        var path = Path.Combine(_tempDir, "reporte_" + Guid.NewGuid() + ".xlsx");
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Hoja1");
        ws.Cell(1, 1).Value = "ITEM";
        ws.Cell(2, 1).Value = itemCrudo;      // columna A: item
        ws.Cell(2, 2).Value = tipoProceso;    // columna B: tipo de proceso
        ws.Cell(2, 3).Value = norma;          // columna C: norma
        wb.SaveAs(path);
        return path;
    }

    [Fact]
    public void ObtenerDetallesPorItem_ItemConCerosALaIzquierda_SeEncuentraPorLaFormaLimpia()
    {
        var service = new ExcelIndexService();
        var path = CrearClpXlsxConItem("0004464731", "8732246", "MX25000283", "3");

        var detalles = service.ObtenerDetallesPorItem(path, TipoArchivo.Clp);

        Assert.False(detalles.ContainsKey("0004464731")); // no queda indexado por el texto crudo
        Assert.True(detalles.TryGetValue("4464731", out var detalle)); // sí por la forma limpia
        Assert.Equal("8732246", detalle!.ModelCode);
        Assert.Equal("MX25000283", detalle.Factura);
        Assert.Equal(3.0, detalle.Cantidad);
    }

    [Fact]
    public void ObtenerPrimeraFilaReportePorItem_ItemConCerosALaIzquierda_SeEncuentraPorLaFormaLimpia()
    {
        var service = new ExcelIndexService();
        var path = CrearReporteXlsxConItem("0004464731", "COSTURA", "NOM-004-SE-2021");

        var map = service.ObtenerPrimeraFilaReportePorItem(path);

        Assert.False(map.ContainsKey("0004464731"));
        Assert.True(map.TryGetValue("4464731", out var fila));
        Assert.Equal("COSTURA", fila!.TipoProceso);
        Assert.Equal("NOM-004-SE-2021", fila.Norma);
    }
}

using ClosedXML.Excel;
using EscanerVC.Core.Models;
using EscanerVC.Core.Services;
using EscanerVC.Core.Services.Reporting;

namespace EscanerVC.Core.Tests;

public class ReportGenerationTests : IDisposable
{
    private readonly string _tempDir;

    public ReportGenerationTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "EscanerVC.Tests." + Guid.NewGuid());
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);

    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    private static ReportData DatosDePrueba() => new()
    {
        ItemsEscaneados = new List<string> { "333642", "4236893" },
        TotalItemsEmbarque = 496,
        InicioEscaneo = DateTime.Now.AddHours(-1).ToString("yyyy-MM-ddTHH:mm:ss.ffffff"),
        FinEscaneo = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss.ffffff"),
        NombreReporte = "CONTENEDOR MX25000283",
        NombreTecnico = "Técnico de Prueba",
        TiposProceso = new Dictionary<string, int> { ["CUMPLE"] = 1, ["COSTURA"] = 1 },
        CantidadesProceso = new Dictionary<string, double> { ["CUMPLE"] = 21, ["COSTURA"] = 10 },
        ObjetivoKpi = 496,
        PorcentajeKpi = 2.0 / 496.0 * 100.0,
        SinEtiquetarPiezas = 21,
        EtiquetadosPiezas = 10,
    };

    [Fact]
    public void ReportPdfService_GeneraUnArchivoPdfNoVacio()
    {
        var service = new ReportPdfService();
        var outPath = Path.Combine(_tempDir, "reporte.pdf");

        var ok = service.GenerarReporte(DatosDePrueba(), outPath, logoPath: null);

        Assert.True(ok);
        Assert.True(File.Exists(outPath));
        Assert.True(new FileInfo(outPath).Length > 1000);
    }

    [Fact]
    public void ReportPdfService_SinTiposDeProceso_NoLanzaYOmiteEsaSeccion()
    {
        var service = new ReportPdfService();
        var data = DatosDePrueba();
        data.TiposProceso.Clear();
        data.CantidadesProceso.Clear();
        data.SinEtiquetarPiezas = 0;
        data.EtiquetadosPiezas = 0;
        var outPath = Path.Combine(_tempDir, "reporte_sin_tipos.pdf");

        var ok = service.GenerarReporte(data, outPath);

        Assert.True(ok);
        Assert.True(File.Exists(outPath));
    }

    [Fact]
    public void ReportExcelService_GeneraFilaPorItemMasResumen()
    {
        var excelIndexService = new ExcelIndexService();
        var service = new ReportExcelService(excelIndexService);
        var config = new AppConfig
        {
            Clp = Fixture("Archivo CLP.xls"),
            Reporte = Fixture("Archivos TIpos de Proceso CLP.xlsx"),
            TipoArchivoActivo = "clp",
        };
        var data = DatosDePrueba();
        var outPath = Path.Combine(_tempDir, "reporte.xlsx");

        var ok = service.GenerarReporte(data, config, outPath);

        Assert.True(ok);
        using var wb = new XLWorkbook(outPath);
        var ws = wb.Worksheet("Reporte de Escaneo");

        Assert.Equal("Item Code CLP", ws.Cell(1, 1).GetString());
        Assert.Equal("333642", ws.Cell(2, 1).GetString());
        Assert.Equal("8315962", ws.Cell(2, 3).GetString()); // Model Code CLP
        Assert.Equal(21.0, ws.Cell(2, 9).GetDouble());
        Assert.Equal("4236893", ws.Cell(3, 1).GetString());

        // Fila 4 en blanco, fila 5 = "RESUMEN"
        Assert.Equal("RESUMEN", ws.Cell(5, 1).GetString());
        Assert.Equal("=== RESUMEN DE ESCANEO ===", ws.Cell(6, 1).GetString());
    }

    // Regresión: reportó el usuario que en producción la columna Cantidad siempre salía
    // en 1 y Model/Factura en blanco para casi todos los items, y que Item Code CLP/SHU
    // se llenaban ambas con el mismo item sin importar el tipo de archivo activo. Causa
    // raíz: data.ItemsEscaneados viene en forma LIMPIA (sin ceros a la izquierda, ver
    // ExcelIndexService.LimpiarItem) pero los lookups buscaban por el texto crudo de la
    // celda. Este test usa un item con ceros a la izquierda para reproducirlo.
    [Fact]
    public void ReportExcelService_ItemConCerosALaIzquierda_ResuelveCantidadYSoloLlenaColumnaClp()
    {
        var clpPath = Path.Combine(_tempDir, "clp.xlsx");
        using (var wb = new XLWorkbook())
        {
            var ws = wb.Worksheets.Add("Hoja1");
            ws.Cell(1, 1).Value = "ITEM";
            ws.Cell(2, 1).Value = "0004464731"; // columna A: item con ceros a la izquierda
            ws.Cell(2, 7).Value = "8732246";    // columna G: modelo
            ws.Cell(2, 9).Value = "3";          // columna I: cantidad
            ws.Cell(2, 25).Value = "MX25000283"; // columna Y: factura
            wb.SaveAs(clpPath);
        }

        var excelIndexService = new ExcelIndexService();
        var service = new ReportExcelService(excelIndexService);
        var config = new AppConfig { Clp = clpPath, Reporte = "", TipoArchivoActivo = "clp" };
        var data = DatosDePrueba();
        data.ItemsEscaneados = new List<string> { "4464731" }; // ya limpio, como lo entrega el índice
        var outPath = Path.Combine(_tempDir, "reporte_ceros.xlsx");

        var ok = service.GenerarReporte(data, config, outPath);

        Assert.True(ok);
        using var wbOut = new XLWorkbook(outPath);
        var wsOut = wbOut.Worksheet("Reporte de Escaneo");

        Assert.Equal("4464731", wsOut.Cell(2, 1).GetString()); // Item Code CLP
        Assert.Equal("", wsOut.Cell(2, 2).GetString());        // Item Code SHU: vacía, archivo activo es CLP
        Assert.Equal("8732246", wsOut.Cell(2, 3).GetString()); // Model Code CLP
        Assert.Equal(3.0, wsOut.Cell(2, 9).GetDouble());       // Cantidad real, no el default de 1
    }

    [Fact]
    public void ReportExcelService_ArchivoActivoShu_SoloLlenaItemCodeShu()
    {
        var shuPath = Path.Combine(_tempDir, "shu.xlsx");
        using (var wb = new XLWorkbook())
        {
            var ws = wb.Worksheets.Add("Hoja1");
            ws.Cell(1, 1).Value = "ITEM";
            ws.Cell(2, 7).Value = "4464731"; // columna G: item (SHU)
            ws.Cell(2, 15).Value = "MODELO-SHU"; // columna O: modelo SHU
            ws.Cell(2, 9).Value = "5"; // columna I: cantidad
            wb.SaveAs(shuPath);
        }

        var excelIndexService = new ExcelIndexService();
        var service = new ReportExcelService(excelIndexService);
        var config = new AppConfig { Shu = shuPath, Reporte = "", TipoArchivoActivo = "shu" };
        var data = DatosDePrueba();
        data.ItemsEscaneados = new List<string> { "4464731" };
        var outPath = Path.Combine(_tempDir, "reporte_shu.xlsx");

        var ok = service.GenerarReporte(data, config, outPath);

        Assert.True(ok);
        using var wbOut = new XLWorkbook(outPath);
        var wsOut = wbOut.Worksheet("Reporte de Escaneo");

        Assert.Equal("", wsOut.Cell(2, 1).GetString());        // Item Code CLP: vacía, archivo activo es SHU
        Assert.Equal("4464731", wsOut.Cell(2, 2).GetString()); // Item Code SHU
        Assert.Equal("MODELO-SHU", wsOut.Cell(2, 4).GetString()); // Model Code SHU
        Assert.Equal(5.0, wsOut.Cell(2, 9).GetDouble());
    }

    [Fact]
    public void ReportGenerator_GenerarAmbos_ProduceLosDosArchivos()
    {
        var excelIndexService = new ExcelIndexService();
        var generator = new ReportGenerator(new ReportPdfService(), new ReportExcelService(excelIndexService));
        var config = new AppConfig
        {
            Clp = Fixture("Archivo CLP.xls"),
            Reporte = Fixture("Archivos TIpos de Proceso CLP.xlsx"),
            TipoArchivoActivo = "clp",
        };
        var basePath = Path.Combine(_tempDir, "reporte_combinado");

        var (pdfOk, excelOk) = generator.GenerarAmbos(DatosDePrueba(), config, basePath);

        Assert.True(pdfOk);
        Assert.True(excelOk);
        Assert.True(File.Exists(basePath + ".pdf"));
        Assert.True(File.Exists(basePath + ".xlsx"));
    }
}

using ClosedXML.Excel;
using EscanerVC.Core.Services;

namespace EscanerVC.Core.Tests;

public class ReporteEditingServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly ReporteEditingService _service = new();

    public ReporteEditingServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "EscanerVC.Tests." + Guid.NewGuid());
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);

    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    private string CopiarFixtureAlTemp(string nombre)
    {
        var destino = Path.Combine(_tempDir, nombre);
        File.Copy(Fixture(nombre), destino);
        return destino;
    }

    [Fact]
    public void GuardarEdiciones_ActualizaTipoYCriterioDelItemCambiado()
    {
        var path = CopiarFixtureAlTemp("Archivos TIpos de Proceso CLP.xlsx");
        var ediciones = new Dictionary<string, (string, string)>
        {
            ["333642"] = ("CUMPLE", "REVISADO"),
        };

        var cambios = _service.GuardarEdiciones(path, ediciones);

        Assert.Equal(1, cambios);
        using var wb = new XLWorkbook(path);
        var ws = wb.Worksheets.First();
        var fila = ws.RowsUsed().Skip(1).First(r => r.Cell(1).GetString().Trim() == "333642");
        Assert.Equal("CUMPLE", fila.Cell(2).GetString());
        Assert.Equal("REVISADO", fila.Cell(4).GetString());
    }

    [Fact]
    public void GuardarEdiciones_ValoresIgualesALosActuales_NoCuentaCambios()
    {
        var path = CopiarFixtureAlTemp("Archivos TIpos de Proceso CLP.xlsx");

        // 333642 ya tiene tipo="SIN NORMA", criterio="SIN NORMA" en el fixture real.
        var ediciones = new Dictionary<string, (string, string)>
        {
            ["333642"] = ("SIN NORMA", "SIN NORMA"),
        };

        var cambios = _service.GuardarEdiciones(path, ediciones);

        Assert.Equal(0, cambios);
    }

    [Fact]
    public void GuardarEdiciones_ItemInexistente_NoCuentaNiFalla()
    {
        var path = CopiarFixtureAlTemp("Archivos TIpos de Proceso CLP.xlsx");
        var ediciones = new Dictionary<string, (string, string)> { ["NOEXISTE999"] = ("CUMPLE", "REVISADO") };

        var cambios = _service.GuardarEdiciones(path, ediciones);

        Assert.Equal(0, cambios);
    }

    [Fact]
    public void GuardarEdiciones_PreservaLasDemasHojasDelLibro()
    {
        var path = CopiarFixtureAlTemp("Archivos TIpos de Proceso CLP.xlsx");
        using (var wb = new XLWorkbook(path))
        {
            var extra = wb.Worksheets.Add("BaseDeEtiquetado");
            extra.Cell(1, 1).Value = "EAN";
            extra.Cell(2, 1).Value = "123456";
            wb.Save();
        }

        var cambios = _service.GuardarEdiciones(path, new Dictionary<string, (string, string)> { ["333642"] = ("CUMPLE", "REVISADO") });

        Assert.Equal(1, cambios);
        using var wbDespues = new XLWorkbook(path);
        Assert.True(wbDespues.Worksheets.Contains("BaseDeEtiquetado"));
        Assert.Equal("123456", wbDespues.Worksheet("BaseDeEtiquetado").Cell(2, 1).GetString());
    }

    [Fact]
    public void GuardarEdiciones_ItemDuplicado_SoloActualizaLaPrimeraFila()
    {
        var path = Path.Combine(_tempDir, "duplicados.xlsx");
        using (var wb = new XLWorkbook())
        {
            var ws = wb.Worksheets.Add("Sheet1");
            ws.Cell(1, 1).Value = "ITEM"; ws.Cell(1, 2).Value = "TIPO"; ws.Cell(1, 3).Value = "NORMA"; ws.Cell(1, 4).Value = "CRITERIO";
            ws.Cell(2, 1).Value = "111"; ws.Cell(2, 2).Value = "VIEJO1"; ws.Cell(2, 4).Value = "CRIT1";
            ws.Cell(3, 1).Value = "111"; ws.Cell(3, 2).Value = "VIEJO2"; ws.Cell(3, 4).Value = "CRIT2";
            wb.SaveAs(path);
        }

        var cambios = _service.GuardarEdiciones(path, new Dictionary<string, (string, string)> { ["111"] = ("NUEVO", "CRITNUEVO") });

        Assert.Equal(1, cambios);
        using var wbDespues = new XLWorkbook(path);
        var ws2 = wbDespues.Worksheets.First();
        Assert.Equal("NUEVO", ws2.Cell(2, 2).GetString());
        Assert.Equal("VIEJO2", ws2.Cell(3, 2).GetString()); // segunda fila no tocada
    }
}

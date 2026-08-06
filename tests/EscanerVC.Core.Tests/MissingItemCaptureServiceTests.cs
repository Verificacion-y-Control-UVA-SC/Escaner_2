using ClosedXML.Excel;
using EscanerVC.Core.Services;

namespace EscanerVC.Core.Tests;

public class MissingItemCaptureServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly MissingItemCaptureService _service = new();

    public MissingItemCaptureServiceTests()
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

    // ---- ConstruirItemCompleto ----

    [Fact]
    public void ConstruirItemCompleto_MapeaCamposCapturados()
    {
        var campos = new Dictionary<string, string>
        {
            ["MARCA"] = "ACME",
            ["CUIDADO"] = "Lavar a mano",
            ["PAIS ORIGEN"] = "CHINA",
        };

        var item = _service.ConstruirItemCompleto("333642", campos, "NOM-004-SE-2021", "SILLINES");

        Assert.Equal("ACME", item["MARCA"]!.GetValue<string>());
        Assert.Equal("Lavar a mano", item["CUIDADO"]!.GetValue<string>());
        Assert.Equal("CHINA", item["PAIS ORIGEN"]!.GetValue<string>());
        Assert.Equal("SILLINES", item["DESCRIPTION"]!.GetValue<string>());
        Assert.Equal(333642L, item["EAN"]!.GetValue<long>());
    }

    [Fact]
    public void ConstruirItemCompleto_ContenidoSiempreEsNull_IgualQueElOriginal()
    {
        // El original tiene "CONTENIDO" duplicado en el diccionario literal; la segunda
        // asignación (None) gana siempre, sin importar lo que el usuario haya capturado.
        var campos = new Dictionary<string, string> { ["CONTENIDO"] = "100% algodón" };

        var item = _service.ConstruirItemCompleto("333642", campos, "", "");

        Assert.Null(item["CONTENIDO"]);
    }

    [Fact]
    public void ConstruirItemCompleto_NormaUsaNomItemComoRespaldo()
    {
        var item = _service.ConstruirItemCompleto("333642", new Dictionary<string, string>(), "NOM-050-SCFI-2004", "");

        Assert.Equal("NOM-050-SCFI-2004", item["NORMA"]!.GetValue<string>());
    }

    [Fact]
    public void ConstruirItemCompleto_PaisDeProcedencia_ReplicaPaisOrigen()
    {
        var campos = new Dictionary<string, string> { ["PAIS ORIGEN"] = "VIETNAM" };

        var item = _service.ConstruirItemCompleto("333642", campos, "", "");

        Assert.Equal("VIETNAM", item["PAIS ORIGEN"]!.GetValue<string>());
        Assert.Equal("VIETNAM", item["PAIS DE PROCEDENCIA"]!.GetValue<string>());
    }

    [Fact]
    public void ConstruirItemCompleto_ItemNoNumerico_EanQuedaComoTexto()
    {
        var item = _service.ConstruirItemCompleto("ABC-123", new Dictionary<string, string>(), "", "");

        Assert.Equal("ABC-123", item["EAN"]!.GetValue<string>());
    }

    [Fact]
    public void ConstruirItemCompleto_CamposVaciosOEnBlanco_QuedanEnNull()
    {
        var campos = new Dictionary<string, string> { ["MARCA"] = "   " };

        var item = _service.ConstruirItemCompleto("333642", campos, "", "");

        Assert.Null(item["MARCA"]);
    }

    // ---- GuardarEnBaseDeEtiquetado ----

    [Fact]
    public void GuardarEnBaseDeEtiquetado_ItemNuevo_AgregaFilaConEncabezados()
    {
        var path = CopiarFixtureAlTemp("Tipos de proceso para SHU.xlsx");
        var campos = new Dictionary<string, string> { ["MARCA"] = "ACME", ["INSUMOS"] = "Poliéster" };

        _service.GuardarEnBaseDeEtiquetado(path, "999999", campos, "NOM-020-SCFI-1997", "Descripción de prueba");

        using var wb = new XLWorkbook(path);
        var ws = wb.Worksheet("BaseDeEtiquetado");
        Assert.Equal("EAN", ws.Cell(1, 1).GetString());

        var fila = ws.RowsUsed().Skip(1).First(r => r.Cell(1).GetString() == "999999");
        Assert.Equal("ACME", fila.Cell(6).GetString());   // MARCA
        Assert.Equal("Poliéster", fila.Cell(15).GetString()); // INSUMOS
        Assert.Equal("NOM-020-SCFI-1997", fila.Cell(23).GetString()); // NORMA
    }

    [Fact]
    public void GuardarEnBaseDeEtiquetado_ItemExistente_SoloActualizaCamposConValorNuevo()
    {
        var path = CopiarFixtureAlTemp("Tipos de proceso para SHU.xlsx");
        _service.GuardarEnBaseDeEtiquetado(path, "888888",
            new Dictionary<string, string> { ["MARCA"] = "MarcaOriginal", ["INSUMOS"] = "InsumoOriginal" },
            "NOM-020-SCFI-1997", "Desc original");

        // Recaptura: solo se manda MARCA con valor nuevo; INSUMOS vacío no debe borrar el existente.
        _service.GuardarEnBaseDeEtiquetado(path, "888888",
            new Dictionary<string, string> { ["MARCA"] = "MarcaActualizada" },
            "NOM-141", "Desc nueva (no debe aplicarse)");

        using var wb = new XLWorkbook(path);
        var ws = wb.Worksheet("BaseDeEtiquetado");
        var filas = ws.RowsUsed().Skip(1).Where(r => r.Cell(1).GetString() == "888888").ToList();

        Assert.Single(filas); // no duplicó la fila
        var fila = filas[0];
        Assert.Equal("MarcaActualizada", fila.Cell(6).GetString());  // MARCA sí se actualiza
        Assert.Equal("InsumoOriginal", fila.Cell(15).GetString());   // INSUMOS se preserva (valor nuevo vacío)
        Assert.Equal("NOM-020-SCFI-1997", fila.Cell(23).GetString()); // NORMA no está en el allowlist de update
    }

    [Fact]
    public void GuardarEnBaseDeEtiquetado_PreservaLasDemasHojasDelLibro()
    {
        var path = CopiarFixtureAlTemp("Tipos de proceso para SHU.xlsx");
        int hojasAntes, filasHojaOriginal;
        using (var wbAntes = new XLWorkbook(path))
        {
            hojasAntes = wbAntes.Worksheets.Count;
            filasHojaOriginal = wbAntes.Worksheets.First().RowsUsed().Count();
        }

        _service.GuardarEnBaseDeEtiquetado(path, "777777", new Dictionary<string, string> { ["MARCA"] = "X" }, "", "");

        using var wb = new XLWorkbook(path);
        Assert.Equal(hojasAntes + 1, wb.Worksheets.Count); // se agregó BaseDeEtiquetado, nada más
        Assert.Equal(filasHojaOriginal, wb.Worksheets.First().RowsUsed().Count());
    }
}

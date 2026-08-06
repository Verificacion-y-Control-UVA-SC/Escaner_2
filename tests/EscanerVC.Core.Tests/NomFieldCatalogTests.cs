using EscanerVC.Core.Services;

namespace EscanerVC.Core.Tests;

public class NomFieldCatalogTests
{
    [Theory]
    [InlineData("NOM-004-SE-2021", "INSUMOS")]
    [InlineData("nom-024-scfi-2013", "CARACTERISTICAS")]
    [InlineData("NOM-141-SSA1/SCFI-2012", "DENOMINACION")]
    public void ObtenerCamposPorNom_ExtraeLaNomYDevuelveSusCampos(string nomCompleta, string campoEsperado)
    {
        var campos = NomFieldCatalog.ObtenerCamposPorNom(nomCompleta);

        Assert.Contains(campoEsperado, campos.Keys);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("SIN NORMA")]
    [InlineData("NOM-999-INEXISTENTE")]
    public void ObtenerCamposPorNom_SinNomReconocida_DevuelveCamposPorDefecto(string? nom)
    {
        var campos = NomFieldCatalog.ObtenerCamposPorNom(nom);

        Assert.Equal(new[] { "MARCA", "MEDIDAS", "PAIS ORIGEN" }, campos.Keys.OrderBy(k => k));
    }

    [Fact]
    public void ObtenerCamposPorNom_Nom015_IncluyeCampoEdadConEspacioFinal()
    {
        var campos = NomFieldCatalog.ObtenerCamposPorNom("NOM-015-SCFI-2007");

        Assert.Contains("EDAD ", campos.Keys);
    }
}

using EscanerVC.Core.Services.Auth;

namespace EscanerVC.Core.Tests;

/// <summary>Prueba el parseo de la respuesta JSON de PostgREST, sin llamadas de red reales.</summary>
public class SupabaseAuthServiceTests
{
    [Fact]
    public void ParseResultado_CredencialesValidas()
    {
        var json = """[{"valido": true, "usuario_existe": true, "nombre_tecnico": "David García"}]""";

        var resultado = SupabaseAuthService.ParseResultado(json);

        Assert.True(resultado.CredencialesValidas);
        Assert.True(resultado.UsuarioExiste);
        Assert.Equal("David García", resultado.NombreTecnico);
    }

    [Fact]
    public void ParseResultado_UsuarioExisteConPasswordIncorrecto()
    {
        var json = """[{"valido": false, "usuario_existe": true, "nombre_tecnico": "David García"}]""";

        var resultado = SupabaseAuthService.ParseResultado(json);

        Assert.False(resultado.CredencialesValidas);
        Assert.True(resultado.UsuarioExiste);
        Assert.Equal("David García", resultado.NombreTecnico);
    }

    [Fact]
    public void ParseResultado_UsuarioNoExiste()
    {
        var json = """[{"valido": false, "usuario_existe": false, "nombre_tecnico": null}]""";

        var resultado = SupabaseAuthService.ParseResultado(json);

        Assert.False(resultado.CredencialesValidas);
        Assert.False(resultado.UsuarioExiste);
        Assert.Null(resultado.NombreTecnico);
    }

    [Fact]
    public void ParseResultado_ArrayVacio_DevuelveResultadoNegativo()
    {
        var resultado = SupabaseAuthService.ParseResultado("[]");

        Assert.False(resultado.CredencialesValidas);
        Assert.False(resultado.UsuarioExiste);
        Assert.Null(resultado.NombreTecnico);
    }
}

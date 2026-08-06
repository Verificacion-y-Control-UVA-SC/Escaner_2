using EscanerVC.Core.Services.Auth;

namespace EscanerVC.Core.Tests;

/// <summary>
/// Prueba BuscarCredenciales (la lógica pura de comparación, sin red) con filas
/// sintéticas que imitan lo que devolvería Google Sheets, replicando los casos de
/// login() en login.py.
/// </summary>
public class GoogleSheetsAuthServiceTests
{
    private static readonly List<IReadOnlyList<string>> FilasDePrueba = new()
    {
        new[] { "usuario", "password", "nombre" }, // encabezado; se trata igual que cualquier fila, como en el original
        new[] { "jperez", "clave123", "Juan Perez" },
        new[] { "agomez", "otraClave", "Ana Gomez" },
        new[] { "sinnombre", "clave456" }, // sin columna C
    };

    [Fact]
    public void BuscarCredenciales_UsuarioYPasswordCorrectos_EsValido()
    {
        var resultado = GoogleSheetsAuthService.BuscarCredenciales(FilasDePrueba, "jperez", "clave123");

        Assert.True(resultado.CredencialesValidas);
        Assert.True(resultado.UsuarioExiste);
        Assert.Equal("Juan Perez", resultado.NombreTecnico);
    }

    [Fact]
    public void BuscarCredenciales_UsuarioInsensibleAMayusculas()
    {
        var resultado = GoogleSheetsAuthService.BuscarCredenciales(FilasDePrueba, "JPEREZ", "clave123");

        Assert.True(resultado.CredencialesValidas);
    }

    [Fact]
    public void BuscarCredenciales_PasswordSensibleAMayusculas()
    {
        var resultado = GoogleSheetsAuthService.BuscarCredenciales(FilasDePrueba, "jperez", "CLAVE123");

        Assert.False(resultado.CredencialesValidas);
        Assert.True(resultado.UsuarioExiste); // el usuario sí existe, solo falló el password
    }

    [Fact]
    public void BuscarCredenciales_UsuarioExisteConPasswordIncorrecto_MarcaUsuarioExisteSinValidar()
    {
        var resultado = GoogleSheetsAuthService.BuscarCredenciales(FilasDePrueba, "agomez", "incorrecta");

        Assert.False(resultado.CredencialesValidas);
        Assert.True(resultado.UsuarioExiste);
        Assert.Equal("Ana Gomez", resultado.NombreTecnico);
    }

    [Fact]
    public void BuscarCredenciales_UsuarioNoExiste_NoValidaYNombreTecnicoEsNull()
    {
        var resultado = GoogleSheetsAuthService.BuscarCredenciales(FilasDePrueba, "fantasma", "loquesea");

        Assert.False(resultado.CredencialesValidas);
        Assert.False(resultado.UsuarioExiste);
        Assert.Null(resultado.NombreTecnico);
    }

    [Fact]
    public void BuscarCredenciales_FilaSinColumnaC_UsuarioExisteConNombreTecnicoNull()
    {
        var resultado = GoogleSheetsAuthService.BuscarCredenciales(FilasDePrueba, "sinnombre", "clave456");

        Assert.True(resultado.CredencialesValidas);
        Assert.Null(resultado.NombreTecnico);
    }

    [Fact]
    public void BuscarCredenciales_FilaConMenosDeDosColumnas_SeIgnora()
    {
        var filas = new List<IReadOnlyList<string>> { new[] { "soloUnaColumna" } };

        var resultado = GoogleSheetsAuthService.BuscarCredenciales(filas, "soloUnaColumna", "");

        Assert.False(resultado.CredencialesValidas);
        Assert.False(resultado.UsuarioExiste);
    }
}

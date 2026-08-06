using EscanerVC.Core.Services;
using EscanerVC.Core.Services.Auth;

namespace EscanerVC.Core.Tests;

public class AuthenticationServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly PersistenceService _persistence;

    public AuthenticationServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "EscanerVC.Tests." + Guid.NewGuid());
        _persistence = PersistenceService.ForDirectory(_tempDir);
    }

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);

    private sealed class FakeCredentialsSource : IUserCredentialsSource
    {
        private readonly LoginResult _resultado;
        public FakeCredentialsSource(LoginResult resultado) => _resultado = resultado;
        public LoginResult ValidarCredenciales(string username, string password) => _resultado;
    }

    [Fact]
    public void IniciarSesion_SinFuenteDeCredenciales_DevuelveNullSinRegistrarAcceso()
    {
        var service = new AuthenticationService(null, new LocalAccessLogService(_persistence), _persistence);

        var resultado = service.IniciarSesion("jperez", "clave");

        Assert.Null(resultado);
        Assert.Empty(_persistence.LoadAccesos());
    }

    [Fact]
    public void IniciarSesion_CredencialesValidas_GuardaUsuarioYTecnicoEnConfig()
    {
        var fake = new FakeCredentialsSource(new LoginResult(true, true, "Juan Perez"));
        var service = new AuthenticationService(fake, new LocalAccessLogService(_persistence), _persistence);

        var resultado = service.IniciarSesion("jperez", "clave123");

        Assert.NotNull(resultado);
        Assert.True(resultado!.CredencialesValidas);

        var config = _persistence.LoadConfig();
        Assert.Equal("jperez", config.Usuario);
        Assert.Equal("Juan Perez", config.NombreTecnico);

        var accesos = _persistence.LoadAccesos();
        Assert.Single(accesos);
        Assert.Equal("OK", accesos[0].Resultado);
    }

    [Fact]
    public void IniciarSesion_CredencialesInvalidas_NoTocaConfigPeroRegistraFallo()
    {
        var fake = new FakeCredentialsSource(new LoginResult(false, true, null));
        var service = new AuthenticationService(fake, new LocalAccessLogService(_persistence), _persistence);

        var resultado = service.IniciarSesion("jperez", "malaClave");

        Assert.False(resultado!.CredencialesValidas);
        Assert.Null(_persistence.LoadConfig().Usuario);

        var accesos = _persistence.LoadAccesos();
        Assert.Single(accesos);
        Assert.Equal("FAIL", accesos[0].Resultado);
    }

    [Fact]
    public void IniciarSesion_ConNombreTecnicoNull_NoSobrescribeElExistente()
    {
        var configInicial = _persistence.LoadConfig();
        configInicial.NombreTecnico = "Nombre Previo";
        _persistence.SaveConfig(configInicial);

        var fake = new FakeCredentialsSource(new LoginResult(true, true, null));
        var service = new AuthenticationService(fake, new LocalAccessLogService(_persistence), _persistence);

        service.IniciarSesion("jperez", "clave123");

        Assert.Equal("Nombre Previo", _persistence.LoadConfig().NombreTecnico);
    }
}

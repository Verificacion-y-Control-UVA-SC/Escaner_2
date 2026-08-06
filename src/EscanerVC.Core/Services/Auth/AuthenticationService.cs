namespace EscanerVC.Core.Services.Auth;

/// <summary>
/// Orquesta un intento de login: valida credenciales, registra el acceso localmente
/// (fallos consecutivos incluidos) y, si es exitoso, guarda usuario/técnico en
/// config.json. Port funcional de login() en login.py, sin la parte de UI.
/// </summary>
public sealed class AuthenticationService
{
    private readonly IUserCredentialsSource? _credentialsSource;
    private readonly LocalAccessLogService _accessLog;
    private readonly PersistenceService _persistence;

    public AuthenticationService(IUserCredentialsSource? credentialsSource, LocalAccessLogService accessLog, PersistenceService persistence)
    {
        _credentialsSource = credentialsSource;
        _accessLog = accessLog;
        _persistence = persistence;
    }

    /// <summary>
    /// Devuelve null si no hay conexión disponible (equivalente a "Verifique su conexión
    /// a internet." en el original), sin registrar ningún acceso.
    /// </summary>
    public LoginResult? IniciarSesion(string username, string password)
    {
        if (_credentialsSource is null)
        {
            return null;
        }

        var resultado = _credentialsSource.ValidarCredenciales(username, password);
        _accessLog.RegistrarAcceso(username, resultado.CredencialesValidas, resultado.UsuarioExiste);

        if (resultado.CredencialesValidas)
        {
            var config = _persistence.LoadConfig();
            config.Usuario = username;
            if (!string.IsNullOrEmpty(resultado.NombreTecnico))
            {
                config.NombreTecnico = resultado.NombreTecnico;
            }
            _persistence.SaveConfig(config);
        }

        return resultado;
    }
}

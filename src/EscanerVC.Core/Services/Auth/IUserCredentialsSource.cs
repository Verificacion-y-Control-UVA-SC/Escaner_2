namespace EscanerVC.Core.Services.Auth;

/// <summary>Resultado de validar usuario/contraseña.</summary>
public sealed record LoginResult(bool CredencialesValidas, bool UsuarioExiste, string? NombreTecnico);

/// <summary>
/// Fuente de validación de credenciales. Separado como interfaz para poder probar
/// <see cref="AuthenticationService"/> sin depender de una conexión real.
/// </summary>
public interface IUserCredentialsSource
{
    LoginResult ValidarCredenciales(string username, string password);
}

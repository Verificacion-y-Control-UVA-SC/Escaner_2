using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;

namespace EscanerVC.Core.Services.Auth;

/// <summary>Resultado de validar usuario/contraseña contra la hoja de cálculo de login.</summary>
public sealed record LoginResult(bool CredencialesValidas, bool UsuarioExiste, string? NombreTecnico);

/// <summary>
/// Fuente de validación de credenciales. Separado como interfaz para poder probar
/// <see cref="AuthenticationService"/> sin depender de una conexión real a Google Sheets.
/// </summary>
public interface IUserCredentialsSource
{
    LoginResult ValidarCredenciales(string username, string password);
}

/// <summary>
/// Valida credenciales contra un spreadsheet de Google Sheets (usuario en columna A,
/// contraseña en columna B, nombre del técnico en columna C). Port funcional de
/// setup_google_sheets()/login() en login.py.
///
/// Se omite _ensure_log_sheet (creación de la hoja "Accesos" y su encabezado): en el
/// original se crea pero nunca se le agrega una fila por acceso real — todo el registro
/// de accesos ocurre solo en el archivo local (ver <see cref="LocalAccessLogService"/>).
/// Es infraestructura huérfana, no una función terminada, así que no se porta.
///
/// La credencial de la service account ya NO se hardcodea en el código (a diferencia del
/// original, que la tenía en texto plano en un repo público): se carga desde un archivo
/// JSON externo cuya ruta se recibe en <see cref="Crear"/>, y ese archivo no debe
/// versionarse (ver .gitignore).
/// </summary>
public sealed class GoogleSheetsAuthService : IUserCredentialsSource
{
    private readonly SheetsService _sheetsService;
    private readonly string _spreadsheetId;

    private GoogleSheetsAuthService(SheetsService sheetsService, string spreadsheetId)
    {
        _sheetsService = sheetsService;
        _spreadsheetId = spreadsheetId;
    }

    /// <summary>
    /// Crea el servicio autenticándose con una service account. Devuelve null si la
    /// credencial no es válida o no se puede conectar (el original, en ese caso, deja
    /// self.worksheet = None y el login subsiguiente falla con "Verifique su conexión a
    /// internet.").
    /// </summary>
    public static GoogleSheetsAuthService? Crear(string credentialsJsonPath, string spreadsheetId)
    {
        try
        {
            // Solo lectura: a diferencia del scope de Drive+Sheets completo del original,
            // esta app nunca escribe en el spreadsheet (ver nota sobre _ensure_log_sheet).
            var credential = CredentialFactory.FromFile<ServiceAccountCredential>(credentialsJsonPath)
                .ToGoogleCredential()
                .CreateScoped(SheetsService.Scope.SpreadsheetsReadonly);

            var service = new SheetsService(new BaseClientService.Initializer
            {
                HttpClientInitializer = credential,
                ApplicationName = "EscanerVC",
            });

            return new GoogleSheetsAuthService(service, spreadsheetId);
        }
        catch
        {
            return null;
        }
    }

    public LoginResult ValidarCredenciales(string username, string password) =>
        BuscarCredenciales(ObtenerFilasUsuarios(), username, password);

    private List<IReadOnlyList<string>> ObtenerFilasUsuarios()
    {
        var metadata = _sheetsService.Spreadsheets.Get(_spreadsheetId).Execute();
        var primeraHoja = metadata.Sheets.First().Properties.Title;

        var response = _sheetsService.Spreadsheets.Values
            .Get(_spreadsheetId, $"'{primeraHoja}'!A:C")
            .Execute();

        return (response.Values ?? new List<IList<object>>())
            .Select(fila => (IReadOnlyList<string>)fila.Select(celda => celda?.ToString() ?? "").ToList())
            .ToList();
    }

    /// <summary>
    /// Búsqueda de credenciales, sin I/O: separada de <see cref="ValidarCredenciales"/>
    /// para poder probarla con datos sintéticos en vez de contra la hoja real. Port
    /// literal del bucle de login() en login.py, incluida su comparación insensible a
    /// mayúsculas solo para el usuario (la contraseña se compara tal cual).
    /// </summary>
    internal static LoginResult BuscarCredenciales(IEnumerable<IReadOnlyList<string>> filas, string username, string password)
    {
        var credencialesValidas = false;
        var usuarioExiste = false;
        string? nombreTecnico = null;

        foreach (var fila in filas)
        {
            if (fila.Count < 2)
            {
                continue;
            }

            var usuarioHoja = fila[0].Trim();
            var passwordHoja = fila[1].Trim();
            var esElUsuario = string.Equals(usuarioHoja, username, StringComparison.OrdinalIgnoreCase);

            if (esElUsuario)
            {
                usuarioExiste = true;
                if (fila.Count >= 3)
                {
                    nombreTecnico = fila[2].Trim();
                }
            }

            if (esElUsuario && passwordHoja == password)
            {
                credencialesValidas = true;
                break;
            }
        }

        return new LoginResult(credencialesValidas, usuarioExiste, nombreTecnico);
    }
}

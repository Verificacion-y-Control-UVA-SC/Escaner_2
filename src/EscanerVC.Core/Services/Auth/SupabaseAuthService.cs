using System.Text;
using System.Text.Json;

namespace EscanerVC.Core.Services.Auth;

/// <summary>
/// Valida credenciales llamando a la función Postgres verificar_credenciales(usuario,
/// password) vía la API REST de Supabase (PostgREST), usando la llave pública
/// ("publishable"/anon). Reemplaza a <see cref="GoogleSheetsAuthService"/> como fuente de
/// credenciales: la hoja de Google Sheets original guardaba las contraseñas en texto
/// plano y requería traer todas las filas y recorrerlas a mano; aquí la tabla vive en
/// Postgres con contraseñas hasheadas (bcrypt vía pgcrypto) y la comparación ocurre
/// dentro de la base — la app nunca ve ni la tabla ni los hashes, solo el resultado de
/// la función (ver db/schema.sql). La tabla tiene Row Level Security activado sin
/// políticas, así que ni siquiera con esta llave se puede leer directamente: lo único
/// que la llave pública puede hacer es invocar esa función.
/// </summary>
public sealed class SupabaseAuthService : IUserCredentialsSource, IDisposable
{
    private readonly HttpClient _httpClient;

    public SupabaseAuthService(string projectUrl, string publishableKey)
    {
        _httpClient = new HttpClient { BaseAddress = new Uri(projectUrl.TrimEnd('/') + "/") };
        _httpClient.DefaultRequestHeaders.Add("apikey", publishableKey);
        _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {publishableKey}");
    }

    public LoginResult ValidarCredenciales(string username, string password)
    {
        var payload = JsonSerializer.Serialize(new { p_usuario = username, p_password = password });
        using var content = new StringContent(payload, Encoding.UTF8, "application/json");

        using var response = _httpClient.PostAsync("rest/v1/rpc/verificar_credenciales", content).GetAwaiter().GetResult();
        response.EnsureSuccessStatusCode();
        var json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

        return ParseResultado(json);
    }

    internal static LoginResult ParseResultado(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array || doc.RootElement.GetArrayLength() == 0)
        {
            return new LoginResult(false, false, null);
        }

        var fila = doc.RootElement[0];
        var valido = fila.GetProperty("valido").GetBoolean();
        var usuarioExiste = fila.GetProperty("usuario_existe").GetBoolean();
        var nombreTecnico = fila.TryGetProperty("nombre_tecnico", out var nombreEl) && nombreEl.ValueKind == JsonValueKind.String
            ? nombreEl.GetString()
            : null;

        return new LoginResult(valido, usuarioExiste, nombreTecnico);
    }

    public void Dispose() => _httpClient.Dispose();
}

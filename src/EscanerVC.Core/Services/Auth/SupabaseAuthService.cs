using System.Text;
using System.Text.Json;

namespace EscanerVC.Core.Services.Auth;

/// <summary>
/// Valida credenciales llamando a la función de Postgres verificar_credenciales(usuario,
/// password) por la API REST de Supabase, con la llave pública (anon). El hasheo
/// (bcrypt/pgcrypto) y la comparación pasan dentro de la base — la app nunca toca la
/// tabla ni ve un hash, solo el resultado de la función (ver db/schema.sql). Y como la
/// tabla tiene RLS prendido sin políticas, ni con esta llave se puede leer directo; lo
/// único que se puede hacer con ella es invocar esa función.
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

using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using EscanerVC_Admin.Models;

namespace EscanerVC_Admin.Services;

public sealed class SupabaseAdminException(string message) : Exception(message);

public sealed class SupabaseAdminService : IDisposable
{
    private readonly HttpClient _httpClient;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public SupabaseAdminService(string projectUrl, string serviceRoleKey)
    {
        _httpClient = new HttpClient { BaseAddress = new Uri(projectUrl.TrimEnd('/') + "/") };
        _httpClient.DefaultRequestHeaders.Add("apikey", serviceRoleKey);
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", serviceRoleKey);
    }

    public async Task<List<Tecnico>> ListarTecnicosAsync()
    {
        using var response = await _httpClient.GetAsync(
            "rest/v1/tecnicos?select=id,usuario,nombre_tecnico,created_at&order=usuario.asc");
        await EnsureSuccessAsync(response);

        var json = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<List<Tecnico>>(json, JsonOptions) ?? [];
    }

    public async Task CrearTecnicoAsync(string usuario, string password, string? nombre)
    {
        var payload = JsonSerializer.Serialize(new { p_usuario = usuario, p_password = password, p_nombre = nombre });
        using var content = new StringContent(payload, Encoding.UTF8, "application/json");

        using var response = await _httpClient.PostAsync("rest/v1/rpc/admin_crear_tecnico", content);
        await EnsureSuccessAsync(response);
    }

    public async Task ActualizarTecnicoAsync(long id, string usuario, string? nombre)
    {
        var payload = JsonSerializer.Serialize(new { usuario, nombre_tecnico = nombre });
        using var content = new StringContent(payload, Encoding.UTF8, "application/json");

        using var request = new HttpRequestMessage(HttpMethod.Patch, $"rest/v1/tecnicos?id=eq.{id}") { Content = content };
        using var response = await _httpClient.SendAsync(request);
        await EnsureSuccessAsync(response);
    }

    public async Task RestablecerPasswordAsync(long id, string password)
    {
        var payload = JsonSerializer.Serialize(new { p_id = id, p_password = password });
        using var content = new StringContent(payload, Encoding.UTF8, "application/json");

        using var response = await _httpClient.PostAsync("rest/v1/rpc/admin_resetear_password", content);
        await EnsureSuccessAsync(response);
    }

    public async Task EliminarTecnicoAsync(long id)
    {
        using var response = await _httpClient.DeleteAsync($"rest/v1/tecnicos?id=eq.{id}");
        await EnsureSuccessAsync(response);
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var body = await response.Content.ReadAsStringAsync();
        string? mensaje = null;
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("message", out var mensajeProp))
            {
                mensaje = mensajeProp.GetString();
            }
        }
        catch (JsonException)
        {
            // El cuerpo de error no era JSON; se usa el mensaje genérico de abajo.
        }

        throw new SupabaseAdminException(mensaje ?? $"Error HTTP {(int)response.StatusCode} ({response.StatusCode}).");
    }

    public void Dispose() => _httpClient.Dispose();
}

using System.Text.Json;
using System.Text.Json.Serialization;

namespace EscanerVC_Admin.Services;

public sealed class AdminConfig
{
    [JsonPropertyName("SupabaseUrl")]
    public string SupabaseUrl { get; set; } = string.Empty;

    [JsonPropertyName("ServiceRoleKey")]
    public string ServiceRoleKey { get; set; } = string.Empty;

    public static AdminConfig? CargarDesdeArchivo(string rutaAppsettings)
    {
        if (!File.Exists(rutaAppsettings))
        {
            return null;
        }

        try
        {
            var json = File.ReadAllText(rutaAppsettings);
            var config = JsonSerializer.Deserialize<AdminConfig>(json);
            if (config is null
                || string.IsNullOrWhiteSpace(config.SupabaseUrl)
                || string.IsNullOrWhiteSpace(config.ServiceRoleKey)
                || config.ServiceRoleKey.StartsWith("PON_AQUI_", StringComparison.Ordinal))
            {
                return null;
            }

            return config;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

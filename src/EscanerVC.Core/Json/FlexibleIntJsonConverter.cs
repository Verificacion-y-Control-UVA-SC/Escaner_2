using System.Text.Json;
using System.Text.Json.Serialization;

namespace EscanerVC.Core.Json;

/// <summary>
/// "total_escaneos" quedó guardado unas veces como número y otras como string en
/// config.json (cosas de la app Python vieja). Aceptamos las dos al leer; al escribir
/// siempre es número.
/// </summary>
public sealed class FlexibleIntJsonConverter : JsonConverter<int>
{
    public override int Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number)
        {
            return reader.GetInt32();
        }

        if (reader.TokenType == JsonTokenType.String)
        {
            var raw = reader.GetString();
            return int.TryParse(raw, out var value) ? value : 0;
        }

        return 0;
    }

    public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options)
    {
        writer.WriteNumberValue(value);
    }
}

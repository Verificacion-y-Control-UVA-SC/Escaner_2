using System.Text.Json;
using System.Text.Json.Serialization;

namespace EscanerVC.Core.Json;

/// <summary>
/// "total_escaneos" en config.json fue escrito unas veces como número JSON y otras
/// como str(int) por la app Python original. Acepta ambas formas al leer; siempre
/// escribe un número JSON hacia adelante.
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

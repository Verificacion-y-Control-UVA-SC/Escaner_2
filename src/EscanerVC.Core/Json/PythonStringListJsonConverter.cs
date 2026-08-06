using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace EscanerVC.Core.Json;

/// <summary>
/// La app Python original a veces guardaba "items_escaneados" como un array JSON real
/// y a veces como str(list(...)) (ej. "['ITEM1', 'ITEM2']"), un texto con sintaxis de
/// Python en vez de JSON. Este conversor lee ambas formas para no romper config.json de
/// producción existentes; siempre escribe un array JSON real hacia adelante.
/// </summary>
public sealed class PythonStringListJsonConverter : JsonConverter<List<string>>
{
    private static readonly Regex QuotedItem = new(@"'((?:[^'\\]|\\.)*)'", RegexOptions.Compiled);

    public override List<string> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.StartArray)
        {
            var result = new List<string>();
            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                result.Add(reader.GetString() ?? "");
            }
            return result;
        }

        if (reader.TokenType == JsonTokenType.String)
        {
            var raw = reader.GetString() ?? "[]";
            return ParsePythonListRepr(raw);
        }

        if (reader.TokenType == JsonTokenType.Null)
        {
            return new List<string>();
        }

        throw new JsonException($"No se pudo interpretar 'items_escaneados' (token {reader.TokenType})");
    }

    private static List<string> ParsePythonListRepr(string raw)
    {
        var trimmed = raw.Trim();
        if (trimmed.Length == 0 || trimmed == "[]")
        {
            return new List<string>();
        }

        var matches = QuotedItem.Matches(trimmed);
        var result = new List<string>(matches.Count);
        foreach (Match m in matches)
        {
            result.Add(m.Groups[1].Value.Replace("\\'", "'").Replace("\\\\", "\\"));
        }
        return result;
    }

    public override void Write(Utf8JsonWriter writer, List<string> value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var item in value)
        {
            writer.WriteStringValue(item);
        }
        writer.WriteEndArray();
    }
}

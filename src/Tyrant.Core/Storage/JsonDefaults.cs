using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tyrant.Core.Storage;

public static class JsonDefaults
{
    /// <summary>Tolerant options for reading hand-edited plan and customer files.</summary>
    public static readonly JsonSerializerOptions Read = Create(indented: false);

    /// <summary>Options for writing history files.</summary>
    public static readonly JsonSerializerOptions Write = Create(indented: true);

    private static JsonSerializerOptions Create(bool indented)
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            WriteIndented = indented,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        return options;
    }
}

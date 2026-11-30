using System.Text.Encodings.Web;
using System.Text.Json;

namespace TrainingArchitect.Core.Services;

/// <summary>Serializer settings for JSON displayed to people or included in prompts, not HTML.</summary>
public static class HumanReadableJson
{
    /// <summary>Gets the shared indented JSON serializer settings.</summary>
    public static JsonSerializerOptions Options { get; } = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>Gets the same escaping settings for compact rewritten JSON.</summary>
    public static JsonSerializerOptions CompactOptions { get; } = new(Options) { WriteIndented = false };
}

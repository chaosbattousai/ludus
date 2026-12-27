using System.Text.Json;

namespace Ludus.Data.Steam;

internal static class StoreJson
{
    /// <summary>A body that is not the expected JSON counts as no answer.</summary>
    internal static T? Read<T>(byte[]? body, Func<JsonElement, T?> read) where T : class
    {
        if (body is null) return null;

        try
        {
            using var json = JsonDocument.Parse(body);
            return read(json.RootElement);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            return null;
        }
    }
}

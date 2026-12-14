using System.Text.Json;

namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>Reads text out of a service's or a file's JSON.</summary>
public static class JsonText
{
    /// <summary>The trimmed text, or null for anything that is not a string with something in it.</summary>
    public static string? Of(JsonElement? element)
    {
        if (element is not { ValueKind: JsonValueKind.String } value)
        {
            return null;
        }

        var text = value.GetString()?.Trim();
        return string.IsNullOrEmpty(text) ? null : text;
    }

    /// <summary>The same for a property of an object.</summary>
    public static string? Of(JsonElement element, string name) => element.TryGetProperty(name, out var value) ? Of(value) : null;
}

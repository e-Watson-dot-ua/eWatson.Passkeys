using System.Text.Json;

namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// JSON between the browser and the ceremonies of the core package, which take and give text.
/// </summary>
internal static class PasskeyJson
{
    // Raw: the device's answer as text. Missing: empty text, rejected by the ceremony as not valid.
    // Parse: options already JSON, sent as an object: the browser need not parse a string again.

    public static string Raw(JsonElement element) =>
        element.ValueKind == JsonValueKind.Undefined ? string.Empty : element.GetRawText();

    public static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}

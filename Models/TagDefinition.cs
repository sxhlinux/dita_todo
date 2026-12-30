using System.Text.Json.Serialization;

namespace TickTickLite.Models;

/// <summary>A tag in the user-manageable tag library, stored in app_meta as JSON.</summary>
public sealed class TagDefinition
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>True for the starter tags seeded on first run; they can still be deleted by the user.</summary>
    [JsonPropertyName("predefined")]
    public bool IsPredefined { get; set; }
}

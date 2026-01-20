using System.Text.Json.Serialization;

namespace PVApp.NET.Models;

public class BCItem
{
    [JsonPropertyName("number")]
    public string Number { get; set; } = string.Empty;

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = string.Empty;

    [JsonPropertyName("unitPrice")]
    public decimal UnitPrice { get; set; }
}

public class BCResponse
{
    [JsonPropertyName("value")]
    public List<BCItem> Value { get; set; } = new();
}

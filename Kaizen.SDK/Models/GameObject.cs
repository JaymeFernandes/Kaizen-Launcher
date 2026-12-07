namespace Kaizen.SDK.Models;

public class GameObject
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("name")]
    public string? Name { get; set; } = "";

    [JsonPropertyName("shop")]
    public string? Shop { get; set; } = "";

    [JsonPropertyName("links")]
    public ICollection<string>? Links { get; set; } = new List<string>();

    [JsonPropertyName("images")]
    public ICollection<string>? Images { get; set; } = new List<string>();

    [JsonPropertyName("Hero")]
    public string? Hero { get; set; } = "";

    [JsonPropertyName("logo")]
    public string? Logo { get; set; } = "";
    
    [JsonPropertyName("library_capsule")]
    public string? LibraryCapsule { get; set; } = "";

    [JsonPropertyName("description")]
    public string? Description { get; set; } = "";

    [JsonPropertyName("location")]
    public string? Location { get; set; } = "";

    [JsonPropertyName("score")]
    public double Score { get; set; } = 0;

    [JsonPropertyName("createdAt")]
    public DateTime CreateAt { get; set; }

    [JsonPropertyName("updatedAt")]
    public DateTime UpdatedAt { get; set; }

    [JsonPropertyName("publisher")]
    public ICollection<string>? Publisher { get; set; } = new List<string>();

    [JsonPropertyName("languages")]
    public ICollection<GameLanguage>? Languages { get; set; }

    [JsonPropertyName("dowloadsCount")]
    public int DowloadsCount { get; set; } = 0;
}

public class GameLanguage
{
    [JsonPropertyName("key")]
    public string? Key { get; set; }

    [JsonPropertyName("dub")]
    public bool Dub { get; set; }
    
    [JsonPropertyName("leg")]
    public bool Leg { get; set; }
}


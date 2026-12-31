using System.Text.Json.Serialization;

namespace AISupportBot.API.AI.Schema;

[JsonConverter(typeof(JsonStringEnumConverter<SupportSection>))]
public enum SupportSection
{
    [JsonStringEnumMemberName("paddle-boards")]
    PaddleBoards,

    [JsonStringEnumMemberName("shelving")]
    Shelving,

    [JsonStringEnumMemberName("returns-and-warranty")]
    ReturnsAndWarranty,

    [JsonStringEnumMemberName("shipping")]
    Shipping,

    [JsonStringEnumMemberName("other")]
    Other
}

using System.Text.Json.Serialization;

namespace AISupportBot.API.AI.Schema;

[JsonConverter(typeof(JsonStringEnumConverter<IssueProduct>))]
public enum IssueProduct
{
    [JsonStringEnumMemberName("paddle-board")]
    PaddleBoard,

    [JsonStringEnumMemberName("shelving")]
    Shelving
}

using System.Text.Json.Serialization;

namespace AISupportBot.API.AI.Schema;

[JsonConverter(typeof(JsonStringEnumConverter<AgentAction>))]
public enum AgentAction
{
    [JsonStringEnumMemberName("reply")]
    Reply,

    [JsonStringEnumMemberName("escalate")]
    Escalate
}

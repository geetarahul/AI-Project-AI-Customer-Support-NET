using System.Text.Json.Serialization;

namespace AISupportBot.API.AI.Schema;

[JsonConverter(typeof(JsonStringEnumConverter<IssueProblem>))]
public enum IssueProblem
{
    [JsonStringEnumMemberName("missing-accessory")]
    MissingAccessory,

    [JsonStringEnumMemberName("slow-leak")]
    SlowLeak,

    [JsonStringEnumMemberName("seam-split")]
    SeamSplit,

    [JsonStringEnumMemberName("missing-hardware")]
    MissingHardware,

    [JsonStringEnumMemberName("damaged-panels")]
    DamagedPanels,

    [JsonStringEnumMemberName("damaged-frame")]
    DamagedFrame,

    [JsonStringEnumMemberName("wrong-finish")]
    WrongFinish
}

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace LoadingTips.Core;

public sealed class TipPack
{
    public int SchemaVersion { get; set; }
    public string Language { get; set; } = "en";
    public List<Tip> Tips { get; set; } = [];
}

public sealed class Tip
{
    public string Id { get; set; } = "";
    public string Kind { get; set; } = "practical";
    public List<string> Roles { get; set; } = ["any"];
    public List<string> DpsTypes { get; set; } = [];
    public List<string> Duties { get; set; } = ["any"];
    public string? Expansion { get; set; }
    public List<string> Zones { get; set; } = [];
    public uint? RequiresQuest { get; set; }
    public string? LastChecked { get; set; }
    public string Text { get; set; } = "";

    /// <summary>0 = ARR … 5 = DT, or -1 when the tip has no expansion.</summary>
    [JsonIgnore]
    public int ExpansionIndex => Expansion switch
    {
        "arr" => 0,
        "hw" => 1,
        "sb" => 2,
        "shb" => 3,
        "ew" => 4,
        "dt" => 5,
        _ => -1,
    };
}

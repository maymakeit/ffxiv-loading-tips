using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace LoadingTips.Core;

public sealed class TipPack
{
    public int SchemaVersion { get; set; } = 1;
    /// <summary>"en" for the base pack, otherwise the language it translates. When a pack leaves it out, it comes from the file name.</summary>
    public string? Language { get; set; }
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

    /// <summary>Where the tip came from: "built-in", or the file name of the user pack that added or changed it.</summary>
    [JsonIgnore]
    public string Source { get; set; } = "built-in";

    [JsonIgnore]
    public bool IsBuiltIn => Source == "built-in";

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

    public Tip Clone() => new()
    {
        Id = Id,
        Kind = Kind,
        Roles = [.. Roles],
        DpsTypes = [.. DpsTypes],
        Duties = [.. Duties],
        Expansion = Expansion,
        Zones = [.. Zones],
        RequiresQuest = RequiresQuest,
        LastChecked = LastChecked,
        Text = Text,
        Source = Source,
    };
}

using System.Collections.Generic;
using System.Linq;

namespace LoadingTips.Core;

/// <summary>The same rules as tools/validate_tips.py, so the editor catches what CI would reject.</summary>
public static class TipValidator
{
    public const int MaxLength = 140;

    public static readonly string[] Kinds = ["practical", "lore", "humor"];
    public static readonly string[] Roles = ["any", "tank", "healer", "dps"];
    public static readonly string[] DpsTypes = ["melee", "ranged", "caster"];
    public static readonly string[] Duties = ["any", "overworld", "dungeon", "trial", "raid", "alliance", "pvp", "field", "treasure", "deep-dungeon"];
    public static readonly string?[] Expansions = [null, "arr", "hw", "sb", "shb", "ew", "dt"];

    /// <summary>What each duty tag covers, for the editor's tooltips.</summary>
    public static string DutyDescription(string duty) => duty switch
    {
        "any" => "Anywhere, including places with no duty tag (Gold Saucer, quest battles).",
        "overworld" => "Open zones, cities, housing and other places that aren't duties.",
        "dungeon" => "Dungeons, including variant and criterion dungeons.",
        "trial" => "Trials.",
        "raid" => "Raids of every kind: normal, savage, alliance, chaotic and ultimate.",
        "alliance" => "Alliance raids. The game data files them under raids, so these tips show in every raid.",
        "pvp" => "PvP: Frontline, Crystalline Conflict, Rival Wings.",
        "field" => "Field operations: Eureka, Bozja (Southern Front, Zadnor, Delubrum Reginae) and Occult Crescent.",
        "treasure" => "Treasure hunts: the map dungeons, like the Aquapolis, the Uznair canals and the Excitatron 6000. " +
                      "Digging up a map out in a zone counts as overworld.",
        "deep-dungeon" => "Deep dungeons: Palace of the Dead, Heaven-on-High, Eureka Orthos, Pilgrim's Traverse.",
        _ => duty,
    };

    /// <summary>Problems with a tip, empty when it is valid.</summary>
    public static List<string> Check(Tip tip)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(tip.Id))
            errors.Add("missing id");
        else if (tip.Id.Any(char.IsWhiteSpace))
            errors.Add("id can't contain spaces");
        if (!Kinds.Contains(tip.Kind))
            errors.Add($"unknown kind \"{tip.Kind}\"");
        if (tip.Roles.Count == 0)
            errors.Add("pick at least one role (or any)");
        foreach (var role in tip.Roles.Where(r => !Roles.Contains(r)))
            errors.Add($"unknown role \"{role}\"");
        foreach (var dpsType in tip.DpsTypes.Where(d => !DpsTypes.Contains(d)))
            errors.Add($"unknown dps type \"{dpsType}\"");
        if (tip.DpsTypes.Count > 0 && !tip.Roles.Contains("dps"))
            errors.Add("dps types need the dps role");
        if (tip.Duties.Count == 0)
            errors.Add("pick at least one duty (or any)");
        foreach (var duty in tip.Duties.Where(d => !Duties.Contains(d)))
            errors.Add($"unknown duty \"{duty}\"");
        if (!Expansions.Contains(tip.Expansion))
            errors.Add($"unknown expansion \"{tip.Expansion}\"");
        if (tip.Kind == "lore" && tip.Expansion == null)
            errors.Add("lore tips need an expansion for the spoiler gate");
        errors.AddRange(CheckText(tip.Text, "text"));
        return errors;
    }

    public static IEnumerable<string> CheckText(string text, string label)
    {
        if (string.IsNullOrWhiteSpace(text))
            yield return $"{label} is empty";
        else if (text.Length > MaxLength)
            yield return $"{label} is {text.Length} characters (max {MaxLength})";
    }
}

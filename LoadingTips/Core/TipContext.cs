using System.Collections.Generic;
using Dalamud.Game;
using Lumina.Excel.Sheets;

namespace LoadingTips.Core;

/// <summary>What we know about the player and the destination when picking a tip.</summary>
public sealed record TipContext
{
    /// <summary>"tank", "healer", "dps", or null when unknown (login screen, crafter, gatherer).</summary>
    public string? Role { get; init; }

    /// <summary>"melee", "ranged" or "caster" for DPS jobs.</summary>
    public string? DpsType { get; init; }

    /// <summary>Duty tag of the destination: "overworld", "dungeon", "trial", "raid", "pvp", "field", or null if unknown.</summary>
    public string? Duty { get; init; }

    public uint TerritoryId { get; init; }

    /// <summary>English place name of the destination, matched against tip zone tags.</summary>
    public string? PlaceName { get; init; }

    /// <summary>True when the player has loaded into this territory before.</summary>
    public bool VisitedBefore { get; init; }

    /// <summary>Highest expansion index the player has reached (0 = ARR).</summary>
    public int HighestExpansion { get; init; }
}

public static class TerritoryInfo
{
    // Caster and physical ranged jobs share the ranged DPS role in the ClassJob sheet.
    private static readonly HashSet<uint> CasterJobs = [7, 25, 26, 27, 35, 36, 42];

    public static (string? Role, string? DpsType) RoleFor(uint classJobId)
    {
        var sheet = Plugin.DataManager.GetExcelSheet<ClassJob>();
        if (!sheet.TryGetRow(classJobId, out var job))
            return (null, null);
        return job.Role switch
        {
            1 => ("tank", null),
            2 => ("dps", "melee"),
            3 => ("dps", CasterJobs.Contains(classJobId) ? "caster" : "ranged"),
            4 => ("healer", null),
            _ => (null, null),
        };
    }

    public static string? PlaceNameFor(uint territoryId)
    {
        var sheet = Plugin.DataManager.GetExcelSheet<TerritoryType>();
        if (!sheet.TryGetRow(territoryId, out var territory))
            return null;
        // Tip zone tags use English names, whatever the client language is.
        var places = Plugin.DataManager.GetExcelSheet<PlaceName>(ClientLanguage.English);
        if (!places.TryGetRow(territory.PlaceName.RowId, out var place))
            return null;
        var name = place.Name.ExtractText();
        return string.IsNullOrEmpty(name) ? null : name;
    }

    public static int ExpansionFor(uint territoryId)
    {
        var sheet = Plugin.DataManager.GetExcelSheet<TerritoryType>();
        return sheet.TryGetRow(territoryId, out var territory) ? (int)territory.ExVersion.RowId : 0;
    }

    public static string? DutyFor(uint territoryId)
    {
        var sheet = Plugin.DataManager.GetExcelSheet<TerritoryType>();
        if (!sheet.TryGetRow(territoryId, out var territory))
            return null;
        var cfc = territory.ContentFinderCondition;
        if (cfc.RowId == 0)
            return "overworld";
        return cfc.ValueNullable?.ContentType.RowId switch
        {
            2 => "dungeon",
            4 => "trial",
            5 => "raid",
            6 => "pvp",
            26 or 29 => "field",
            _ => null,
        };
    }
}

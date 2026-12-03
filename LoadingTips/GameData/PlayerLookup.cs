using System;
using System.Collections.Generic;
using System.Linq;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel.Sheets;

namespace LoadingTips.GameData;

/// <summary>Facts about the logged-in character: job role, story progress, attuned aetherytes.</summary>
public static class PlayerLookup
{
    // Caster and physical ranged jobs share the ranged DPS role in the ClassJob sheet.
    private static readonly HashSet<uint> CasterJobs = [7, 25, 26, 27, 35, 36, 42];

    /// <summary>Role of the current job, or nulls when not logged in or on a crafter/gatherer.</summary>
    public static (string? Role, string? DpsType) CurrentRole() => RoleFor(Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0);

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

    /// <summary>
    /// Highest expansion with at least one completed quest. Finishing any quest from an expansion
    /// (story or side) means its zones and story are unlocked for this character.
    /// </summary>
    public static int HighestExpansionFromQuests()
    {
        if (!Plugin.ClientState.IsLoggedIn)
            return 0;
        var best = 0;
        foreach (var quest in Plugin.DataManager.GetExcelSheet<Quest>())
        {
            var expansion = (int)quest.Expansion.RowId;
            if (expansion <= best || quest.RowId < 0x10000)
                continue;
            if (QuestManager.IsQuestComplete(quest.RowId))
                best = expansion;
        }
        return best;
    }

    /// <summary>True when the character has attuned to an aetheryte in this territory, so they've been there before.</summary>
    public static bool HasAttunedAetheryteIn(uint territoryId)
    {
        try
        {
            return Plugin.AetheryteList.Any(a => a.TerritoryId == territoryId);
        }
        catch (Exception e)
        {
            Plugin.Log.Warning(e, "Could not read the aetheryte list");
            return false;
        }
    }
}

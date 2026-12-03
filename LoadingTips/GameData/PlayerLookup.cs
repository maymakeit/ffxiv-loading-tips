using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Game;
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

    private static List<(uint Id, int Expansion)>? mainScenarioQuests;

    /// <summary>Number of main scenario quests found in the Quest sheet (shown in Debug; 0 means the lookup failed).</summary>
    public static int MainScenarioQuestCount => MainScenarioQuests().Count;

    /// <summary>
    /// Highest expansion with a completed main scenario quest. Only MSQ counts: seasonal event and
    /// other side quests are tagged with the current expansion and are open to early characters.
    /// </summary>
    public static int HighestExpansionFromQuests()
    {
        if (!Plugin.ClientState.IsLoggedIn)
            return 0;
        // Sorted newest expansion first, so the first completed quest decides.
        foreach (var (id, expansion) in MainScenarioQuests())
        {
            if (QuestManager.IsQuestComplete(id))
                return expansion;
        }
        return 0;
    }

    private static List<(uint Id, int Expansion)> MainScenarioQuests()
    {
        if (mainScenarioQuests != null)
            return mainScenarioQuests;

        // Section names are read in English so the check works with any client language.
        var sections = Plugin.DataManager.GetExcelSheet<JournalSection>(ClientLanguage.English);
        var genres = Plugin.DataManager.GetExcelSheet<JournalGenre>(ClientLanguage.English);
        var msqSections = sections
            .Where(s => s.Name.ExtractText().StartsWith("Main Scenario", StringComparison.OrdinalIgnoreCase))
            .Select(s => s.RowId)
            .ToHashSet();
        var msqGenres = genres
            .Where(g => g.JournalCategory.ValueNullable is { } category && msqSections.Contains(category.JournalSection.RowId))
            .Select(g => g.RowId)
            .ToHashSet();

        mainScenarioQuests = Plugin.DataManager.GetExcelSheet<Quest>()
            .Where(q => q.RowId >= 0x10000 && msqGenres.Contains(q.JournalGenre.RowId))
            .Select(q => (q.RowId, (int)q.Expansion.RowId))
            .OrderByDescending(q => q.Item2)
            .ToList();
        if (mainScenarioQuests.Count == 0)
            Plugin.Log.Warning("No main scenario quests found; the spoiler gate will treat every character as ARR.");
        return mainScenarioQuests;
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

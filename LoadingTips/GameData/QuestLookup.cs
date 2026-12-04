using System;
using System.Collections.Generic;
using System.Linq;
using Lumina.Excel.Sheets;

namespace LoadingTips.GameData;

/// <summary>Quest names for the editor's quest picker, in the client language.</summary>
public static class QuestLookup
{
    private static List<(uint Id, string Name)>? quests;

    public static string? NameFor(uint questId) =>
        Plugin.DataManager.GetExcelSheet<Quest>().TryGetRow(questId, out var quest) && !quest.Name.IsEmpty
            ? quest.Name.ExtractText()
            : null;

    /// <summary>Quests whose name contains the text (case ignored), up to <paramref name="limit"/>.</summary>
    public static IEnumerable<(uint Id, string Name)> Search(string text, int limit = 50)
    {
        quests ??= Plugin.DataManager.GetExcelSheet<Quest>()
            .Where(q => q.RowId >= 0x10000 && !q.Name.IsEmpty)
            .Select(q => (q.RowId, q.Name.ExtractText()))
            .Where(q => q.Item2.Length > 0)
            .OrderBy(q => q.Item2, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return quests.Where(q => q.Name.Contains(text, StringComparison.OrdinalIgnoreCase)).Take(limit);
    }
}

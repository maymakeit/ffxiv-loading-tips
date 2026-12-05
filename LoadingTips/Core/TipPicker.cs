using System;
using System.Collections.Generic;
using System.Linq;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace LoadingTips.Core;

/// <summary>
/// Filters tips for a context and draws them shuffle-bag style: no repeats until every eligible tip was seen.
/// Picking doesn't mark a tip seen; the caller does that with <see cref="MarkSeen"/> once it was on screen long enough to read.
/// </summary>
public sealed class TipPicker
{
    private readonly Random random = new();
    private readonly Configuration config;
    private string? lastPickedId;

    public TipPicker(Configuration config) => this.config = config;

    public int LastEligibleCount { get; private set; }
    public int LastUnseenCount { get; private set; }

    /// <param name="excludeId">The tip on screen now, so a rotation doesn't draw it again.</param>
    public Tip? Pick(IEnumerable<Tip> tips, TipContext context, string? excludeId = null)
    {
        var eligible = tips.Where(t => IsEligible(t, context)).ToList();
        LastEligibleCount = eligible.Count;
        if (eligible.Count == 0)
            return null;

        var unseen = eligible.Where(t => !config.SeenTipIds.Contains(t.Id)).ToList();
        if (unseen.Count == 0)
        {
            // Every eligible tip was shown once: start a new round for them.
            foreach (var t in eligible)
                config.SeenTipIds.Remove(t.Id);
            // Don't open the new round with the tip that closed the last one.
            unseen = eligible.Count > 1 ? eligible.Where(t => t.Id != lastPickedId).ToList() : eligible;
        }
        if (excludeId != null && unseen.Count > 1)
            unseen = unseen.Where(t => t.Id != excludeId).ToList();
        LastUnseenCount = unseen.Count;

        var tip = unseen[random.Next(unseen.Count)];
        lastPickedId = tip.Id;
        return tip;
    }

    public void MarkSeen(Tip tip)
    {
        if (config.SeenTipIds.Add(tip.Id))
            config.Save();
    }

    public static bool QuestDone(uint questId) =>
        Plugin.ClientState.IsLoggedIn && QuestManager.IsQuestComplete(questId);

    public bool IsEligible(Tip tip, TipContext context) => Reason(tip, context) == null;

    /// <summary>Why a tip is filtered out for this context, or null when it can be shown.</summary>
    public string? Reason(Tip tip, TipContext context)
    {
        switch (tip.Kind)
        {
            case "practical" when !config.ShowPractical:
            case "lore" when !config.ShowLore:
            case "humor" when !config.ShowHumor:
                return "kind disabled";
        }

        if (!tip.Roles.Contains("any"))
        {
            if (context.Role == null || !tip.Roles.Contains(context.Role))
                return "role";
            if (context.Role == "dps" && tip.DpsTypes.Count > 0 && (context.DpsType == null || !tip.DpsTypes.Contains(context.DpsType)))
                return "dps type";
        }

        if (!tip.Duties.Contains("any"))
        {
            if (context.Duty == null)
                return "duty unknown";
            var matches = tip.Duties.Contains(context.Duty) || (context.Duty == "raid" && tip.Duties.Contains("alliance"));
            if (!matches)
                return "duty";
        }

        // Spoiler gate: the character's MSQ progress decides which expansions are unlocked.
        if (tip.ExpansionIndex > context.HighestExpansion)
            return "expansion locked";

        if (tip.Zones.Count > 0)
        {
            if (context.PlaceName == null || !tip.Zones.Contains(context.PlaceName, StringComparer.OrdinalIgnoreCase))
                return "other zone";
            if (tip.Kind == "lore" && !context.VisitedBefore)
                return "first visit";
        }

        // Per-tip quest gate: hidden until this character has finished the quest (and on the title screen).
        if (tip.RequiresQuest is { } quest && !QuestDone(quest))
            return "quest not done";

        return null;
    }
}

namespace LoadingTips.Core;

/// <summary>What we know about the player and the destination when picking a tip.</summary>
public sealed record TipContext
{
    /// <summary>"tank", "healer", "dps", or null when unknown (login screen, crafter, gatherer).</summary>
    public string? Role { get; init; }

    /// <summary>"melee", "ranged" or "caster" for DPS jobs.</summary>
    public string? DpsType { get; init; }

    /// <summary>Duty tag of the destination: "overworld", "dungeon", "trial", "raid", "pvp", "field", "treasure", "deep-dungeon", or null if unknown.</summary>
    public string? Duty { get; init; }

    public uint TerritoryId { get; init; }

    /// <summary>English place name of the destination, matched against tip zone tags.</summary>
    public string? PlaceName { get; init; }

    /// <summary>True when the player has loaded into this territory before.</summary>
    public bool VisitedBefore { get; init; }

    /// <summary>Highest expansion index the player has reached (0 = ARR).</summary>
    public int HighestExpansion { get; init; }
}

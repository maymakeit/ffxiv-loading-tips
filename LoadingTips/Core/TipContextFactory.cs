using LoadingTips.GameData;

namespace LoadingTips.Core;

/// <summary>Combines player and destination lookups into the <see cref="TipContext"/> the picker filters on.</summary>
public static class TipContextFactory
{
    /// <summary>Context with only player facts: login queue, or a load whose destination isn't known yet.</summary>
    public static TipContext ForPlayer(int highestExpansion)
    {
        var (role, dpsType) = PlayerLookup.CurrentRole();
        return new TipContext { Role = role, DpsType = dpsType, HighestExpansion = highestExpansion };
    }

    /// <summary>Context for loading into a known territory.</summary>
    public static TipContext ForDestination(uint territoryId, bool visitedBefore, int highestExpansion) =>
        ForPlayer(highestExpansion) with
        {
            TerritoryId = territoryId,
            PlaceName = TerritoryLookup.PlaceNameFor(territoryId),
            Duty = TerritoryLookup.DutyFor(territoryId),
            VisitedBefore = visitedBefore,
        };
}

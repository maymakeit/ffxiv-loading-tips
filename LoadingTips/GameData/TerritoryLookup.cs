using Dalamud.Game;
using Lumina.Excel.Sheets;

namespace LoadingTips.GameData;

/// <summary>Facts about a territory, read from the game's sheets.</summary>
public static class TerritoryLookup
{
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

    public static string? DutyFor(uint territoryId)
    {
        var sheet = Plugin.DataManager.GetExcelSheet<TerritoryType>();
        if (!sheet.TryGetRow(territoryId, out var territory))
            return null;
        // Heaven-on-High floors have no ContentFinderCondition, but every deep dungeon floor has intended use 31.
        if (territory.TerritoryIntendedUse.RowId == 31)
            return "deep-dungeon";
        var cfc = territory.ContentFinderCondition;
        if (cfc.RowId == 0)
            return "overworld";
        // ContentType sheet ids, checked against the game data.
        return cfc.ValueNullable?.ContentType.RowId switch
        {
            2 => "dungeon",
            30 => "dungeon",  // V&C Dungeon Finder: variant and criterion dungeons
            4 => "trial",
            5 => "raid",      // normal, alliance and savage raids
            28 => "raid",     // Ultimate raids
            37 => "raid",     // Chaotic Alliance Raid
            6 => "pvp",
            9 => "treasure",  // Treasure Hunt: map dungeons like the Aquapolis, Uznair canals, Excitatron 6000
            21 => "deep-dungeon", // Palace of the Dead, Heaven-on-High, Eureka Orthos, Pilgrim's Traverse
            26 => "field",    // Eureka
            29 => "field",    // Save the Queen: Bozjan Southern Front, Zadnor, Delubrum Reginae
            38 => "field",    // Occult Crescent
            _ => null,        // e.g. quest battles, Gold Saucer: only "any" tips show there
        };
    }
}

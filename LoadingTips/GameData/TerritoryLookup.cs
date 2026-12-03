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
        var cfc = territory.ContentFinderCondition;
        if (cfc.RowId == 0)
            return "overworld";
        return cfc.ValueNullable?.ContentType.RowId switch
        {
            2 => "dungeon",
            4 => "trial",
            5 => "raid",
            6 => "pvp",
            28 => "raid", // Ultimate raids
            26 or 29 => "field",
            _ => null,
        };
    }
}

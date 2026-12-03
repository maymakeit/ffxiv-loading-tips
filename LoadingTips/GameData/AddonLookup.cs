namespace LoadingTips.GameData;

/// <summary>Checks native game windows (addons).</summary>
public static class AddonLookup
{
    public static bool IsVisible(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;
        var addon = Plugin.GameGui.GetAddonByName(name);
        return !addon.IsNull && addon.IsVisible;
    }
}

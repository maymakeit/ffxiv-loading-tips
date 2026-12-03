using System.Collections.Generic;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace LoadingTips.GameData;

/// <summary>Reads the visible state and text of a native game window (addon).</summary>
public static class AddonText
{
    public static bool IsVisible(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;
        var addon = Plugin.GameGui.GetAddonByName(name);
        return !addon.IsNull && addon.IsVisible;
    }

    /// <summary>All text in the addon's text nodes joined with spaces, or "" when it isn't visible.</summary>
    public static unsafe string Read(string name)
    {
        if (!IsVisible(name))
            return "";
        var unit = (AtkUnitBase*)Plugin.GameGui.GetAddonByName(name).Address;
        if (unit == null)
            return "";

        var parts = new List<string>();
        var nodes = unit->UldManager;
        for (var i = 0; i < nodes.NodeListCount; i++)
        {
            var node = nodes.NodeList[i];
            if (node == null || node->Type != NodeType.Text)
                continue;
            var text = ((AtkTextNode*)node)->NodeText.ToString();
            if (!string.IsNullOrWhiteSpace(text))
                parts.Add(text);
        }
        return string.Join(" ", parts);
    }
}

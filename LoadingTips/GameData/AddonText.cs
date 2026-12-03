using System.Collections.Generic;
using FFXIVClientStructs.FFXIV.Client.UI;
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

    /// <summary>The addon's message text (the prompt for SelectOk, otherwise every text node joined), or "" when it isn't visible.</summary>
    public static unsafe string Read(string name)
    {
        if (!IsVisible(name))
            return "";
        var unit = (AtkUnitBase*)Plugin.GameGui.GetAddonByName(name).Address;
        if (unit == null)
            return "";

        // SelectOk (the login queue dialog) has a typed prompt node, so read just the message.
        if (name == "SelectOk")
        {
            var prompt = ((AddonSelectOk*)unit)->PromptText;
            if (prompt != null)
                return prompt->NodeText.ToString();
        }

        // Any other addon: join every text node.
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

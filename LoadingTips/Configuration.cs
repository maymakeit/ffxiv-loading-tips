using System;
using System.Collections.Generic;
using Dalamud.Configuration;

namespace LoadingTips;

public enum TipLanguage
{
    /// <summary>Follow the game client language, falling back to English.</summary>
    Auto,
    English,
    Hungarian,
}

[Serializable]
public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    public bool Enabled { get; set; } = true;
    public TipLanguage Language { get; set; } = TipLanguage.Auto;

    public bool ShowPractical { get; set; } = true;
    public bool ShowLore { get; set; } = true;
    public bool ShowHumor { get; set; } = true;

    /// <summary>Also show tips while waiting in the login queue ("The server is currently congested").</summary>
    public bool ShowDuringLoginQueue { get; set; } = false;

    /// <summary>Seconds before the login-queue tip rotates to the next one.</summary>
    public int LoginQueueRotateSeconds { get; set; } = 20;

    /// <summary>Seconds before a tip on a long loading screen rotates to the next one.</summary>
    public int LoadingRotateSeconds { get; set; } = 12;

    /// <summary>
    /// Keep the settings window up during loading screens, cutscenes, GPose and with the game UI hidden.
    /// Only the tip box needs that; this is for testing, set from the Debug tab.
    /// </summary>
    public bool KeepSettingsWindowVisible { get; set; } = false;

    // State, not settings.
    public HashSet<string> SeenTipIds { get; set; } = [];

    /// <summary>Territories each character has loaded into, keyed by content id, so alts don't share a main's history.</summary>
    public Dictionary<ulong, HashSet<uint>> VisitedTerritoriesByCharacter { get; set; } = [];

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}

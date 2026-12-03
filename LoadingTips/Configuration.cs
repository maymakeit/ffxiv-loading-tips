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

    /// <summary>Addon that shows the login-queue message. Adjustable from the Debug tab while we confirm it.</summary>
    public string LoginQueueAddon { get; set; } = "SelectOk";

    /// <summary>
    /// Comma-separated phrases; the queue dialog only counts when its text contains one of them.
    /// The addon is a generic OK dialog, so without this any title-screen notice would show tips.
    /// </summary>
    public string LoginQueueText { get; set; } = "congested";

    /// <summary>Seconds the tip stays up after a loading screen ends, while the game fades in from black.</summary>
    public float LingerSeconds { get; set; } = 1.5f;

    // State, not settings.
    public HashSet<string> SeenTipIds { get; set; } = [];

    /// <summary>Territories each character has loaded into, keyed by content id, so alts don't share a main's history.</summary>
    public Dictionary<ulong, HashSet<uint>> VisitedTerritoriesByCharacter { get; set; } = [];

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}

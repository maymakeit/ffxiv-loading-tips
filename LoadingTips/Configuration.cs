using Dalamud.Configuration;
using System;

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

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}

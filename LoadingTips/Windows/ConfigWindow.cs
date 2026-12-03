using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;

namespace LoadingTips.Windows;

public sealed class ConfigWindow : Window, IDisposable
{
    private readonly Plugin plugin;
    private Configuration Config => plugin.Configuration;

    public ConfigWindow(Plugin plugin) : base("Loading Tips###LoadingTipsConfig")
    {
        this.plugin = plugin;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(420, 300),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public void Dispose() { }

    public override void Draw()
    {
        using var tabs = ImRaii.TabBar("LoadingTipsTabs");
        if (!tabs) return;

        DrawTab("General", DrawGeneralTab);
        DrawTab("Debug", DrawDebugTab);
        DrawTab("Tip editor", DrawEditorTab);
    }

    private static void DrawTab(string label, Action draw)
    {
        using var tab = ImRaii.TabItem(label);
        if (tab) draw();
    }

    private void DrawGeneralTab()
    {
        var enabled = Config.Enabled;
        if (ImGui.Checkbox("Show tips on loading screens", ref enabled))
        {
            Config.Enabled = enabled;
            Config.Save();
        }

        using (var combo = ImRaii.Combo("Language", LanguageLabel(Config.Language)))
        {
            if (combo)
            {
                foreach (var option in Enum.GetValues<TipLanguage>())
                {
                    if (ImGui.Selectable(LanguageLabel(option), option == Config.Language))
                    {
                        Config.Language = option;
                        Config.Save();
                    }
                }
            }
        }

        ImGui.Spacing();
        ImGui.TextUnformatted("Tip kinds");

        var practical = Config.ShowPractical;
        if (ImGui.Checkbox("Practical (roles, duties, quality of life)", ref practical))
        {
            Config.ShowPractical = practical;
            Config.Save();
        }

        var lore = Config.ShowLore;
        if (ImGui.Checkbox("Lore (spoiler-gated)", ref lore))
        {
            Config.ShowLore = lore;
            Config.Save();
        }

        var humor = Config.ShowHumor;
        if (ImGui.Checkbox("Humor", ref humor))
        {
            Config.ShowHumor = humor;
            Config.Save();
        }
    }

    private static string LanguageLabel(TipLanguage language) => language switch
    {
        TipLanguage.Auto => "Auto (follow game client)",
        TipLanguage.English => "English",
        TipLanguage.Hungarian => "Magyar",
        _ => language.ToString(),
    };

    private void DrawDebugTab()
    {
        ImGui.TextUnformatted($"Territory: {Plugin.ClientState.TerritoryType}");
        ImGui.TextUnformatted($"Client language: {Plugin.ClientState.ClientLanguage}");
        ImGui.TextUnformatted($"Tip language setting: {Config.Language}");

        ImGui.Spacing();
        ImGui.TextDisabled("Force-show, spoiler gate state and shuffle-bag view arrive in step 2.");
    }

    private void DrawEditorTab()
    {
        ImGui.TextDisabled("The tip editor (EN/HU text, tags, expansion and quest picker, export) arrives in step 3.");
    }
}

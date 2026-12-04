using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using LoadingTips.Core;
using LoadingTips.GameData;

namespace LoadingTips.Windows;

public sealed class ConfigWindow : Window, IDisposable
{
    private readonly Plugin plugin;
    private Configuration Config => plugin.Configuration;
    private readonly TipEditor tipEditor;

    public ConfigWindow(Plugin plugin) : base("Loading Tips###LoadingTipsConfig")
    {
        this.plugin = plugin;
        tipEditor = new TipEditor(plugin);
        // Roomy enough for the tip editor on first open; remembered after that.
        Size = new Vector2(780, 600);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(420, 300),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public void Dispose() { }

    public override void Draw()
    {
        using var font = Plugin.TipFont.Push();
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

        var loadingSeconds = Config.LoadingRotateSeconds;
        ImGui.SetNextItemWidth(120);
        if (ImGui.InputInt("Seconds per tip on long loading screens", ref loadingSeconds))
        {
            Config.LoadingRotateSeconds = Math.Clamp(loadingSeconds, 5, 120);
            Config.Save();
        }
        ImGui.TextDisabled("A tip only counts as seen once it was up long enough to read; shorter ones come back later.");

        ImGui.Spacing();
        ImGui.TextUnformatted("Extra places");

        var queue = Config.ShowDuringLoginQueue;
        if (ImGui.Checkbox("Show tips in the login queue (\"The server is currently congested.\")", ref queue))
        {
            Config.ShowDuringLoginQueue = queue;
            Config.Save();
        }
        if (Config.ShowDuringLoginQueue)
        {
            var seconds = Config.LoginQueueRotateSeconds;
            ImGui.SetNextItemWidth(120);
            if (ImGui.InputInt("Seconds per tip in the queue", ref seconds))
            {
                Config.LoginQueueRotateSeconds = Math.Clamp(seconds, 5, 300);
                Config.Save();
            }
        }
    }

    private static string LanguageLabel(TipLanguage language) => language switch
    {
        TipLanguage.Auto => "Auto (follow game client)",
        TipLanguage.English => "English",
        TipLanguage.Hungarian => "Magyar",
        _ => language.ToString(),
    };

    /// <summary>
    /// The plugin turns off Dalamud's automatic UI hiding so the tip box can draw on loading screens.
    /// Hide this window ourselves in the same situations, unless the Debug option keeps it up.
    /// </summary>
    public override bool DrawConditions()
    {
        if (Config.KeepSettingsWindowVisible)
            return true;
        var condition = Plugin.Condition;
        return !(Plugin.GameGui.GameUiHidden
                 || Plugin.ClientState.IsGPosing
                 || condition[ConditionFlag.OccupiedInCutSceneEvent]
                 || condition[ConditionFlag.WatchingCutscene78]
                 || condition[ConditionFlag.BetweenAreas]
                 || condition[ConditionFlag.BetweenAreas51]);
    }

    private void DrawDebugTab()
    {
        var service = plugin.TipService;
        var context = service.BuildContext();

        var keepVisible = Config.KeepSettingsWindowVisible;
        if (ImGui.Checkbox("Keep this window up during loading screens, cutscenes and GPose", ref keepVisible))
        {
            Config.KeepSettingsWindowVisible = keepVisible;
            Config.Save();
        }
        ImGui.Separator();

        uint territory = Plugin.ClientState.IsLoggedIn ? Plugin.ClientState.TerritoryType : 0u;
        ImGui.TextUnformatted(territory == 0
            ? "Territory: none (not logged in)"
            : $"Territory: {territory} ({TerritoryLookup.PlaceNameFor(territory) ?? "unknown"})");
        ImGui.TextUnformatted($"Duty type: {context.Duty ?? "unknown"}");
        ImGui.TextUnformatted($"Role: {context.Role ?? "unknown"}{(context.DpsType != null ? $" ({context.DpsType})" : "")}");
        ImGui.TextUnformatted($"Visited before: {(context.VisitedBefore ? "yes" : "no (first visit, zone lore hidden)")}");
        ImGui.TextUnformatted($"Highest expansion reached: {ExpansionName(service.HighestExpansion)}");
        ImGui.SameLine();
        if (ImGui.SmallButton("Re-check from quests"))
        {
            service.RecheckExpansion();
        }
        ImGui.TextUnformatted($"Main scenario quests indexed: {PlayerLookup.MainScenarioQuestCount} (0 means the MSQ lookup failed)");
        if (territory != 0)
            ImGui.TextUnformatted($"Aetheryte attuned in this zone: {(PlayerLookup.HasAttunedAetheryteIn(territory) ? "yes" : "no")}");
        ImGui.TextUnformatted($"Client language: {Plugin.ClientState.ClientLanguage}, tip language: {TipRepository.ResolveLanguage(Config.Language)}");
        ImGui.TextWrapped($"Font: {Plugin.TipFont.Describe()}; last tip text used the {Plugin.TipFont.LastChoice}");

        ImGui.Separator();
        var eligible = 0;
        foreach (var tip in plugin.Repository.Tips)
            if (service.Picker.IsEligible(tip, context))
                eligible++;
        ImGui.TextUnformatted($"Tips loaded: {plugin.Repository.Tips.Count}, eligible here: {eligible}, seen this round: {Config.SeenTipIds.Count}");

        if (ImGui.Button("Force-show a tip (8 s)"))
            service.ForceShow(TimeSpan.FromSeconds(8));
        ImGui.SameLine();
        if (ImGui.Button("Reset seen tips"))
        {
            Config.SeenTipIds.Clear();
            Config.Save();
        }

        ImGui.TextWrapped($"Tip box showing: {(service.IsShowing ? "yes" : "no")}, last attempt: {service.LastShowResult}");
        if (service.IsShowing)
            ImGui.TextUnformatted($"On screen for {service.CurrentShownSeconds:0.0} s, counts as seen after {service.CurrentReadSeconds:0.0} s");
        ImGui.TextWrapped($"Last tip taken down: {service.LastRetireResult}");
        ImGui.TextUnformatted($"Game fade window visible: {(service.FadeAddonVisible ? "yes" : "no")}, tip opacity: {service.Alpha:0.00}");

        ImGui.Separator();
        ImGui.TextUnformatted("Login queue detection");
        ImGui.TextUnformatted($"Logged in: {Plugin.ClientState.IsLoggedIn}, lobby stage: {LobbyLookup.UpdateStage()} (31 = login queue, then 1 -> 16 -> 1 while logging in)");
        ImGui.TextUnformatted($"In login queue: {(service.QueueDialogVisible ? "yes" : "no")}");
        ImGui.TextUnformatted($"\"Show tips in the login queue\" option: {(Config.ShowDuringLoginQueue ? "on" : "off (turn it on in General)")}");
    }

    private static string ExpansionName(int index) => index switch
    {
        0 => "A Realm Reborn",
        1 => "Heavensward",
        2 => "Stormblood",
        3 => "Shadowbringers",
        4 => "Endwalker",
        5 => "Dawntrail",
        _ => $"expansion {index}",
    };

    private void DrawEditorTab() => tipEditor.Draw();
}

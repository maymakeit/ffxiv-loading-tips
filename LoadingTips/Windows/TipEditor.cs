using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Utility;
using LoadingTips.Core;
using LoadingTips.GameData;

namespace LoadingTips.Windows;

/// <summary>
/// The Tip editor tab: browse and filter tips, edit text and tags, save to the user's own pack
/// (my-tips.json in the packs folder) and copy JSON for a pull request.
/// </summary>
public sealed class TipEditor
{
    private const string NewTipSource = "new";
    private static readonly Vector4 ErrorColor = new(1f, 0.45f, 0.45f, 1f);
    private static readonly Vector4 OkColor = new(0.55f, 0.85f, 0.55f, 1f);
    private static readonly Vector4 UnsavedColor = new(0.95f, 0.8f, 0.4f, 1f);

    private readonly Plugin plugin;

    private string filter = "";
    private string kindFilter = "all";
    private bool onlyMine;

    private string? selectedId;
    private Tip? draft;
    private readonly Dictionary<string, string> draftTranslations = [];
    private string zonesText = "";
    private string questSearch = "";
    private string status = "";
    private bool statusIsError;
    // The draft as it was loaded or last saved, to tell whether there are unsaved changes.
    private string snapshot = "";
    // What to open once the user confirms discarding unsaved changes: a tip, or null for a new tip.
    private Tip? pendingTip;
    private bool pendingNewTip;
    private bool openDiscardPopup;

    public TipEditor(Plugin plugin) => this.plugin = plugin;

    private TipRepository Repository => plugin.Repository;

    // Hungarian is always offered; any other language a pack brings along is editable too.
    private IEnumerable<string> Languages => new[] { "hu" }.Union(Repository.TranslationLanguages);

    public void Draw()
    {
        DrawDiscardPopup();
        DrawPacksBar();
        ImGui.Separator();

        var scale = ImGuiHelpers.GlobalScale;
        using (var list = ImRaii.Child("TipList", new Vector2(240 * scale, 0), true))
        {
            if (list)
                DrawList();
        }
        ImGui.SameLine();
        using (var form = ImRaii.Child("TipForm", Vector2.Zero, false))
        {
            if (form)
                DrawForm();
        }
    }

    private void DrawPacksBar()
    {
        ImGui.TextUnformatted($"Your packs folder ({Repository.UserPackCount} packs loaded):");
        ImGui.TextWrapped(Repository.PacksDirectory);
        if (ImGui.Button("Reload packs"))
        {
            // Unsaved edits (a new tip or changes to an existing one) survive the reload; otherwise show the fresh copy.
            Repository.Load();
            if (draft?.Source != NewTipSource && !IsDirty)
                Reselect();
            SetStatus($"Reloaded: {Repository.Tips.Count} tips.");
        }
        ImGui.SameLine();
        if (ImGui.Button("Copy folder path"))
            ImGui.SetClipboardText(Repository.PacksDirectory);
        ImGui.SameLine();
        if (ImGui.Button("Open folder"))
            Util.OpenLink(Repository.PacksDirectory);
        var wine = Util.IsWine();
        if (wine && ImGui.IsItemClicked(ImGuiMouseButton.Right))
            OpenInDesktopFileManager(Repository.PacksDirectory);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Drop *.json packs here (same format as en.json). English packs add or replace tips by id;\npacks in another language add translations. Press Reload after changing files." +
                             (wine ? "\n\nRight-click: open in your desktop's file manager instead of Wine's." : ""));

        foreach (var message in Repository.LoadMessages)
        {
            using var color = ImRaii.PushColor(ImGuiCol.Text, ErrorColor);
            ImGui.TextWrapped(message);
        }
    }

    private void DrawList()
    {
        if (ImGui.Button("New tip", new Vector2(-1, 0)))
            RequestOpen(null);

        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##filter", "Search id or text", ref filter, 100);

        ImGui.SetNextItemWidth(110 * ImGuiHelpers.GlobalScale);
        using (var combo = ImRaii.Combo("##kind", kindFilter == "all" ? "All kinds" : kindFilter))
        {
            if (combo)
            {
                foreach (var kind in new[] { "all" }.Concat(TipValidator.Kinds))
                {
                    if (ImGui.Selectable(kind == "all" ? "All kinds" : kind, kind == kindFilter))
                        kindFilter = kind;
                }
            }
        }
        ImGui.SameLine();
        ImGui.Checkbox("Mine", ref onlyMine);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Only tips you added or changed (marked with *).");

        var tips = Repository.Tips
            .Where(Matches)
            .OrderBy(t => t.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();
        ImGui.TextDisabled($"{tips.Count} tips");
        ImGui.Separator();

        foreach (var tip in tips)
        {
            var mine = !tip.IsBuiltIn || Repository.InEditorPack(tip.Id);
            using (ImRaii.PushColor(ImGuiCol.Text, TipOverlay.AccentFor(tip.Kind)))
            {
                if (ImGui.Selectable($"{tip.Id}{(mine ? " *" : "")}##{tip.Id}", tip.Id == selectedId && draft?.Source != NewTipSource))
                    RequestOpen(tip);
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip(tip.Text);
        }
    }

    private bool Matches(Tip tip)
    {
        if (kindFilter != "all" && tip.Kind != kindFilter)
            return false;
        if (onlyMine && tip.IsBuiltIn && !Repository.InEditorPack(tip.Id))
            return false;
        if (filter.Length == 0)
            return true;
        return tip.Id.Contains(filter, StringComparison.OrdinalIgnoreCase)
               || tip.Text.Contains(filter, StringComparison.OrdinalIgnoreCase)
               || Languages.Any(l => Repository.TranslationFor(tip.Id, l)?.Contains(filter, StringComparison.OrdinalIgnoreCase) == true);
    }

    private bool IsDirty => draft != null && Snapshot() != snapshot;

    private string Snapshot() =>
        draft == null ? "" : TipRepository.ToJson(draft) + "\n" + string.Join("\n", draftTranslations.OrderBy(p => p.Key).Select(p => $"{p.Key}={p.Value}"));

    /// <summary>Opens a tip (or a new tip when null), asking first if the current one has unsaved changes.</summary>
    private void RequestOpen(Tip? tip)
    {
        if (tip != null && tip.Id == selectedId && draft?.Source != NewTipSource)
            return;
        if (IsDirty)
        {
            pendingTip = tip;
            pendingNewTip = tip == null;
            openDiscardPopup = true;
            return;
        }
        Open(tip);
    }

    private void Open(Tip? tip)
    {
        if (tip == null)
            StartNewTip();
        else
            Select(tip);
    }

    private void DrawDiscardPopup()
    {
        if (openDiscardPopup)
        {
            ImGui.OpenPopup("Discard changes?");
            openDiscardPopup = false;
        }
        // Dalamud pushes the window's own opacity (set from its title bar menu) as the style alpha, and a popup
        // inherits it, so the question came out faded. Draw it fully opaque.
        using var opaque = ImRaii.PushStyle(ImGuiStyleVar.Alpha, 1f);
        using var popup = ImRaii.PopupModal("Discard changes?", ImGuiWindowFlags.AlwaysAutoResize);
        if (!popup)
            return;
        ImGui.TextUnformatted($"{draft?.Id} has unsaved changes.");
        if (ImGui.Button("Discard and continue"))
        {
            Open(pendingNewTip ? null : pendingTip);
            pendingTip = null;
            ImGui.CloseCurrentPopup();
        }
        ImGui.SameLine();
        if (ImGui.Button("Keep editing"))
        {
            pendingTip = null;
            ImGui.CloseCurrentPopup();
        }
    }

    private void Select(Tip tip)
    {
        selectedId = tip.Id;
        draft = tip.Clone();
        draftTranslations.Clear();
        foreach (var language in Languages)
            draftTranslations[language] = Repository.TranslationFor(tip.Id, language) ?? "";
        zonesText = string.Join(", ", draft.Zones);
        questSearch = "";
        status = "";
        snapshot = Snapshot();
    }

    private void StartNewTip()
    {
        selectedId = null;
        draft = new Tip { Id = "my.new-tip", Source = NewTipSource };
        draftTranslations.Clear();
        foreach (var language in Languages)
            draftTranslations[language] = "";
        zonesText = "";
        questSearch = "";
        status = "";
        snapshot = Snapshot();
    }

    /// <summary>After a reload or save, point the form at the fresh copy of the selected tip.</summary>
    private void Reselect()
    {
        var tip = selectedId == null ? null : Repository.Tips.FirstOrDefault(t => t.Id == selectedId);
        if (tip != null)
        {
            Select(tip);
        }
        else
        {
            selectedId = null;
            draft = null;
        }
    }

    private void DrawForm()
    {
        if (draft == null)
        {
            ImGui.TextWrapped("Pick a tip on the left to edit it, or press New tip.");
            ImGui.Spacing();
            ImGui.TextWrapped("Your changes are saved to my-tips.json in your packs folder and override the built-in tips. " +
                              "To share a tip, copy its JSON and add it to the repository in a pull request.");
            return;
        }

        var isNew = draft.Source == NewTipSource;
        var inEditorPack = !isNew && Repository.InEditorPack(draft.Id);
        DrawSourceLine(isNew, inEditorPack);
        if (IsDirty && !isNew)
        {
            ImGui.SameLine();
            using var color = ImRaii.PushColor(ImGuiCol.Text, UnsavedColor);
            ImGui.TextUnformatted("Unsaved changes");
        }

        // Id
        var id = draft.Id;
        ImGui.SetNextItemWidth(260 * ImGuiHelpers.GlobalScale);
        using (ImRaii.Disabled(!isNew))
        {
            if (ImGui.InputText("Id", ref id, 80))
                draft.Id = id.Trim();
        }
        if (isNew)
            ImGui.TextDisabled("Use kind.short-name, e.g. healer.esuna-first. The id can't change after saving.");

        DrawKindAndExpansion();
        DrawMultiChoice("Roles", TipValidator.Roles, draft.Roles);
        using (ImRaii.Disabled(!draft.Roles.Contains("dps")))
            DrawMultiChoice("DPS types", TipValidator.DpsTypes, draft.DpsTypes, exclusiveAny: false);
        if (!draft.Roles.Contains("dps"))
            draft.DpsTypes.Clear();
        DrawMultiChoice("Duties", TipValidator.Duties, draft.Duties, describe: TipValidator.DutyDescription);
        DrawZones();
        DrawQuest();

        ImGui.Separator();
        DrawTextField("English", draft.Text, text => draft.Text = text);
        foreach (var language in Languages.ToList())
        {
            var current = draftTranslations.GetValueOrDefault(language, "");
            DrawTextField(LanguageName(language), current, text => draftTranslations[language] = text);
        }

        ImGui.Separator();
        var errors = Errors(isNew);
        foreach (var error in errors)
        {
            using var color = ImRaii.PushColor(ImGuiCol.Text, ErrorColor);
            ImGui.TextWrapped(error);
        }

        DrawActions(isNew, inEditorPack, errors.Count == 0);

        if (status.Length > 0)
        {
            using var color = ImRaii.PushColor(ImGuiCol.Text, statusIsError ? ErrorColor : OkColor);
            ImGui.TextWrapped(status);
        }
    }

    private void DrawSourceLine(bool isNew, bool inEditorPack)
    {
        if (isNew)
            ImGui.TextDisabled("New tip, not saved yet.");
        else if (draft!.IsBuiltIn && !inEditorPack)
            ImGui.TextDisabled("Built-in tip. Saving keeps your version in my-tips.json.");
        else if (inEditorPack)
            ImGui.TextDisabled(Repository.BuiltInTip(draft.Id) != null ? "Built-in tip, changed by you (my-tips)." : "Your tip (my-tips).");
        else
            ImGui.TextDisabled($"From your pack {draft.Source}. Saving puts the edit in my-tips.json, which wins.");
    }

    private void DrawKindAndExpansion()
    {
        ImGui.SetNextItemWidth(130 * ImGuiHelpers.GlobalScale);
        using (var combo = ImRaii.Combo("Kind", draft!.Kind))
        {
            if (combo)
            {
                foreach (var kind in TipValidator.Kinds)
                {
                    if (ImGui.Selectable(kind, kind == draft.Kind))
                        draft.Kind = kind;
                }
            }
        }
        ImGui.SameLine();
        ImGui.SetNextItemWidth(170 * ImGuiHelpers.GlobalScale);
        using (var combo = ImRaii.Combo("Expansion", ExpansionLabel(draft.Expansion)))
        {
            if (combo)
            {
                foreach (var expansion in TipValidator.Expansions)
                {
                    if (ImGui.Selectable(ExpansionLabel(expansion), expansion == draft.Expansion))
                        draft.Expansion = expansion;
                }
            }
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Spoiler gate: the tip only shows once the character has reached this expansion in the MSQ.");
    }

    /// <summary>Checkboxes for a tag list. With exclusiveAny, "any" and the specific values rule each other out.</summary>
    private static void DrawMultiChoice(string label, string[] options, List<string> values, bool exclusiveAny = true, Func<string, string>? describe = null)
    {
        ImGui.TextUnformatted($"{label}:");
        var style = ImGui.GetStyle();
        // Right edge of the form, measured at the start of the next line.
        var right = ImGui.GetCursorScreenPos().X + ImGui.GetContentRegionAvail().X;
        foreach (var option in options)
        {
            // Stay on the same line while the checkbox fits, otherwise wrap.
            var width = ImGui.GetFrameHeight() + style.ItemInnerSpacing.X + ImGui.CalcTextSize(option).X;
            if (ImGui.GetItemRectMax().X + style.ItemSpacing.X + width <= right)
                ImGui.SameLine();
            var on = values.Contains(option);
            var changed = ImGui.Checkbox($"{option}##{label}", ref on);
            if (describe != null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                ImGui.SetTooltip(describe(option));
            if (!changed)
                continue;
            if (on)
            {
                if (exclusiveAny)
                {
                    if (option == "any")
                        values.Clear();
                    else
                        values.Remove("any");
                }
                values.Add(option);
                // Keep the order of the options list, like the bundled packs.
                var ordered = options.Where(values.Contains).ToList();
                values.Clear();
                values.AddRange(ordered);
            }
            else
            {
                values.Remove(option);
            }
        }
    }

    private void DrawZones()
    {
        ImGui.SetNextItemWidth(320 * ImGuiHelpers.GlobalScale);
        if (ImGui.InputTextWithHint("Zones", "English place names, comma separated", ref zonesText, 300))
            ApplyZones();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Leave empty to show the tip anywhere. Lore tips with zones only show on a return visit.");

        uint territory = Plugin.ClientState.IsLoggedIn ? Plugin.ClientState.TerritoryType : 0u;
        var here = territory == 0 ? null : TerritoryLookup.PlaceNameFor(territory);
        if (here != null)
        {
            ImGui.SameLine();
            if (ImGui.SmallButton($"Add {here}") && !draft!.Zones.Contains(here, StringComparer.OrdinalIgnoreCase))
            {
                zonesText = string.Join(", ", draft.Zones.Append(here));
                ApplyZones();
            }
        }
    }

    private void ApplyZones() =>
        draft!.Zones = zonesText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private void DrawQuest()
    {
        var quest = draft!.RequiresQuest;
        ImGui.TextUnformatted(quest == null
            ? "Required quest: none"
            : $"Required quest: {QuestLookup.NameFor(quest.Value) ?? "unknown"} ({quest.Value})");
        ImGui.SameLine();
        if (ImGui.SmallButton("Pick..."))
        {
            questSearch = "";
            ImGui.OpenPopup("QuestPicker");
        }
        if (quest != null)
        {
            ImGui.SameLine();
            if (ImGui.SmallButton("Clear"))
                draft.RequiresQuest = null;
            ImGui.TextDisabled(!Plugin.ClientState.IsLoggedIn
                ? "The tip shows once the character has finished this quest."
                : TipPicker.QuestDone(quest.Value)
                    ? "This character has finished it, so the tip can show."
                    : "This character hasn't finished it yet, so the tip stays hidden.");
        }

        using var popup = ImRaii.Popup("QuestPicker");
        if (!popup)
            return;
        ImGui.SetNextItemWidth(300 * ImGuiHelpers.GlobalScale);
        if (ImGui.IsWindowAppearing())
            ImGui.SetKeyboardFocusHere();
        ImGui.InputTextWithHint("##questSearch", "Quest name (3+ letters)", ref questSearch, 100);
        if (questSearch.Trim().Length < 3)
            return;
        using var results = ImRaii.Child("QuestResults", new Vector2(300 * ImGuiHelpers.GlobalScale, 240 * ImGuiHelpers.GlobalScale), true);
        if (!results)
            return;
        foreach (var (id, name) in QuestLookup.Search(questSearch.Trim()))
        {
            if (ImGui.Selectable($"{name}##{id}"))
            {
                draft.RequiresQuest = id;
                ImGui.CloseCurrentPopup();
            }
        }
    }

    private static void DrawTextField(string label, string value, Action<string> set)
    {
        var text = value;
        var over = text.Length > TipValidator.MaxLength;
        ImGui.TextUnformatted(label);
        ImGui.SameLine();
        using (ImRaii.PushColor(ImGuiCol.Text, over ? ErrorColor : ImGui.GetStyle().Colors[(int)ImGuiCol.TextDisabled]))
            ImGui.TextUnformatted($"{text.Length}/{TipValidator.MaxLength}");
        var size = new Vector2(-1, ImGui.GetTextLineHeight() * 3.2f + ImGui.GetStyle().FramePadding.Y * 2);
        using var font = Plugin.TipFont.PushFor(text);
        if (ImGui.InputTextMultiline($"##{label}", ref text, 1000, size))
            set(text.Replace("\r", "").Replace("\n", " "));
    }

    private List<string> Errors(bool isNew)
    {
        var errors = TipValidator.Check(draft!);
        if (isNew && Repository.Tips.Any(t => t.Id == draft!.Id))
            errors.Add("a tip with this id already exists");
        foreach (var (language, text) in draftTranslations)
        {
            if (text.Length > TipValidator.MaxLength)
                errors.Add($"{LanguageName(language)} text is {text.Length} characters (max {TipValidator.MaxLength})");
        }
        return errors;
    }

    private void DrawActions(bool isNew, bool inEditorPack, bool valid)
    {
        using (ImRaii.Disabled(!valid))
        {
            if (ImGui.Button("Save to my tips"))
                Save();
        }

        if (inEditorPack)
        {
            ImGui.SameLine();
            var builtIn = Repository.BuiltInTip(draft!.Id) != null;
            var ctrl = ImGui.GetIO().KeyCtrl;
            using (ImRaii.Disabled(!ctrl))
            {
                if (ImGui.Button(builtIn ? "Revert to built-in" : "Delete my tip"))
                {
                    var tipId = draft.Id;
                    try
                    {
                        Repository.RemoveFromEditorPack(tipId);
                        Reselect();
                        SetStatus(builtIn ? $"{tipId} is back to the built-in version." : $"Deleted {tipId}.");
                    }
                    catch (Exception e)
                    {
                        Plugin.Log.Error(e, "Could not remove the tip");
                        SetStatus($"Could not remove: {e.Message}", error: true);
                    }
                }
            }
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                ImGui.SetTooltip("Hold Ctrl and click.");
        }

        ImGui.SameLine();
        using (ImRaii.Disabled(string.IsNullOrWhiteSpace(draft!.Text)))
        {
            if (ImGui.Button("Preview"))
                Preview();
        }
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip("Show this tip in the tip box for 8 seconds, as it is in the form (saved or not),\nin the tip language set in General.");

        ImGui.SameLine();
        if (ImGui.Button("Discard changes"))
        {
            if (isNew)
                draft = null;
            else
                Reselect();
            status = "";
        }

        ImGui.Spacing();
        ImGui.TextUnformatted("Copy JSON for a pull request:");
        ImGui.SameLine();
        using (ImRaii.Disabled(!valid))
        {
            if (ImGui.SmallButton("Tip (en.json)"))
                Copy(TipRepository.ToJson(draft!), "the tip's JSON for en.json");
        }
        foreach (var language in Languages)
        {
            var text = draftTranslations.GetValueOrDefault(language, "");
            if (string.IsNullOrWhiteSpace(text))
                continue;
            ImGui.SameLine();
            if (ImGui.SmallButton($"{LanguageName(language)} ({language}.json)"))
                Copy(TipRepository.TranslationJson(draft!.Id, text.Trim()), $"the {LanguageName(language)} entry for {language}.json");
        }
        var packJson = Repository.EditorPackJson();
        if (packJson != null)
        {
            ImGui.SameLine();
            if (ImGui.SmallButton("All my tips"))
                Copy(packJson, "my-tips.json");
        }
    }

    private void Save()
    {
        try
        {
            ApplyZones();
            var tipId = draft!.Id;
            Repository.SaveToEditorPack(draft, draftTranslations);
            selectedId = tipId;
            Reselect();
            SetStatus($"Saved {tipId} to my-tips.json.");
        }
        catch (Exception e)
        {
            Plugin.Log.Error(e, "Could not save the tip");
            SetStatus($"Could not save: {e.Message}", error: true);
        }
    }

    /// <summary>
    /// Under Wine, hand the folder to the host desktop through winebrowser, which converts the path
    /// and opens it with the desktop's default app (xdg-open on Linux, Finder on macOS).
    /// </summary>
    private void OpenInDesktopFileManager(string path)
    {
        try
        {
            var start = new ProcessStartInfo("winebrowser.exe") { UseShellExecute = false };
            start.ArgumentList.Add(path);
            Process.Start(start);
        }
        catch (Exception e)
        {
            Plugin.Log.Warning(e, "Could not open the packs folder with winebrowser");
            SetStatus($"Could not open the folder in your desktop's file manager: {e.Message}", error: true);
        }
    }

    private void Preview()
    {
        var language = TipRepository.ResolveLanguage(plugin.Configuration.Language);
        var text = language == "en" ? draft!.Text : draftTranslations.GetValueOrDefault(language, "");
        if (string.IsNullOrWhiteSpace(text))
            text = draft!.Text;
        plugin.TipService.Preview(draft!.Clone(), text.Trim(), TimeSpan.FromSeconds(8));
    }

    private void Copy(string json, string what)
    {
        ImGui.SetClipboardText(json);
        SetStatus($"Copied {what} to the clipboard.");
    }

    private void SetStatus(string message, bool error = false)
    {
        status = message;
        statusIsError = error;
    }

    private static string LanguageName(string code) => code switch
    {
        "hu" => "Hungarian",
        "en" => "English",
        _ => code,
    };

    private static string ExpansionLabel(string? expansion) => expansion switch
    {
        null => "none",
        "arr" => "A Realm Reborn",
        "hw" => "Heavensward",
        "sb" => "Stormblood",
        "shb" => "Shadowbringers",
        "ew" => "Endwalker",
        "dt" => "Dawntrail",
        _ => expansion,
    };
}

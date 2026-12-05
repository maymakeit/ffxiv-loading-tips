using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using LoadingTips.Core;

namespace LoadingTips.Windows;

/// <summary>
/// The tip box near the bottom of the screen. Styled like a dialogue window: dark panel, rounded frame,
/// and an accent colour plus icon per tip kind instead of a text label.
/// </summary>
public sealed class TipOverlay : Window
{
    private static readonly Vector4 PanelColor = new(0.07f, 0.08f, 0.11f, 0.90f);
    private static readonly Vector4 TextColor = new(0.96f, 0.94f, 0.89f, 1f);

    private readonly TipService service;
    private int pushedColors;
    private int pushedVars;

    public TipOverlay(TipService service) : base(
        "Loading Tip###LoadingTipsOverlay",
        ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoInputs | ImGuiWindowFlags.NoNav |
        ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.AlwaysAutoResize)
    {
        this.service = service;
        IsOpen = true;
        RespectCloseHotkey = false;
        ShowCloseButton = false;
    }

    public override bool DrawConditions() => service.IsShowing && service.CurrentText != null;

    public override void PreDraw()
    {
        var viewport = ImGui.GetMainViewport();
        var scale = ImGuiHelpers.GlobalScale;
        var width = float.Min(720f * scale, viewport.WorkSize.X * 0.6f);
        ImGui.SetNextWindowPos(
            viewport.WorkPos + new Vector2(viewport.WorkSize.X / 2f, viewport.WorkSize.Y * BottomFor(service)),
            ImGuiCond.Always,
            new Vector2(0.5f, 1f));
        ImGui.SetNextWindowSizeConstraints(new Vector2(width, 0), new Vector2(width, float.MaxValue));

        var accent = AccentFor(service.CurrentTip?.Kind);
        ImGui.PushStyleColor(ImGuiCol.WindowBg, PanelColor);
        ImGui.PushStyleColor(ImGuiCol.Border, accent with { W = 0.85f });
        ImGui.PushStyleColor(ImGuiCol.Text, TextColor);
        pushedColors = 3;
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 10f * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 1.5f * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(22f, 14f) * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.Alpha, service.Alpha);
        pushedVars = 4;
    }

    public override void PostDraw()
    {
        ImGui.PopStyleVar(pushedVars);
        ImGui.PopStyleColor(pushedColors);
        pushedVars = 0;
        pushedColors = 0;
    }

    public override void Draw()
    {
        using var font = Plugin.TipFont.Push();
        var kind = service.CurrentTip?.Kind;
        var accent = AccentFor(kind);

        // Accent bar along the left edge, like a speaker marker on a dialogue box.
        var drawList = ImGui.GetWindowDrawList();
        var pos = ImGui.GetWindowPos();
        var size = ImGui.GetWindowSize();
        var inset = 8f * ImGuiHelpers.GlobalScale;
        drawList.AddRectFilled(
            pos + new Vector2(inset, inset * 1.5f),
            pos + new Vector2(inset + 3f, size.Y - inset * 1.5f),
            ImGui.GetColorU32(accent),
            2f);

        using (Plugin.PluginInterface.UiBuilder.IconFontHandle.Push())
        {
            ImGui.PushStyleColor(ImGuiCol.Text, accent);
            ImGui.TextUnformatted(IconFor(kind).ToIconString());
            ImGui.PopStyleColor();
        }
        ImGui.SameLine();
        using (Plugin.TipFont.PushFor(service.CurrentText))
            ImGui.TextWrapped(service.CurrentText ?? "");
    }

    // In the login queue, sit lower so the box clears the queue dialog and anything drawn under it.
    // The queue position also holds for the first loading screen after the queue, so the box doesn't jump.
    private static float BottomFor(TipService service) =>
        service.ShowReason == "login queue" || service.FirstLoadAfterQueue ? 0.95f : 0.82f;

    internal static Vector4 AccentFor(string? kind) => kind switch
    {
        "lore" => new Vector4(0.86f, 0.71f, 0.39f, 1f),  // parchment gold
        "humor" => new Vector4(0.93f, 0.55f, 0.72f, 1f), // soft pink
        _ => new Vector4(0.45f, 0.74f, 0.93f, 1f),       // sky blue for practical tips
    };

    private static FontAwesomeIcon IconFor(string? kind) => kind switch
    {
        "lore" => FontAwesomeIcon.BookOpen,
        "humor" => FontAwesomeIcon.Smile,
        _ => FontAwesomeIcon.Lightbulb,
    };
}

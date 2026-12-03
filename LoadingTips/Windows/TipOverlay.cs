using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using LoadingTips.Core;

namespace LoadingTips.Windows;

/// <summary>The tip box drawn near the bottom of the screen while a tip is showing.</summary>
public sealed class TipOverlay : Window
{
    private readonly TipService service;

    public TipOverlay(TipService service) : base(
        "Loading Tip###LoadingTipsOverlay",
        ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoInputs | ImGuiWindowFlags.NoNav |
        ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.AlwaysAutoResize)
    {
        this.service = service;
        IsOpen = true;
        RespectCloseHotkey = false;
        ShowCloseButton = false;
        BgAlpha = 0.75f;
    }

    public override bool DrawConditions() => service.IsShowing && service.CurrentText != null;

    public override void PreDraw()
    {
        var viewport = ImGui.GetMainViewport();
        var width = float.Min(720f * ImGui.GetIO().FontGlobalScale, viewport.WorkSize.X * 0.6f);
        ImGui.SetNextWindowPos(
            viewport.WorkPos + new Vector2(viewport.WorkSize.X / 2f, viewport.WorkSize.Y * 0.82f),
            ImGuiCond.Always,
            new Vector2(0.5f, 1f));
        ImGui.SetNextWindowSizeConstraints(new Vector2(width, 0), new Vector2(width, float.MaxValue));
    }

    public override void Draw()
    {
        var kind = service.CurrentTip?.Kind switch
        {
            "lore" => "Lore",
            "humor" => "Fun",
            _ => "Tip",
        };
        ImGui.TextDisabled(kind);
        ImGui.TextWrapped(service.CurrentText ?? "");
    }
}

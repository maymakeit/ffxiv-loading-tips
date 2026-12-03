using System;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;

namespace LoadingTips.Core;

/// <summary>Decides when a tip is on screen: loading screens, the login queue, or a forced preview.</summary>
public sealed class TipService : IDisposable
{
    private static readonly TimeSpan DestinationWait = TimeSpan.FromMilliseconds(400);

    private readonly Configuration config;
    private readonly TipRepository repository;

    private bool wasLoading;
    private bool pendingPick;
    private DateTime loadingStarted;
    private uint lastTerritory;
    private bool lastTerritoryVisitedBefore;
    private bool destinationChanged;
    private DateTime queueTipShownAt;
    private DateTime forcedUntil;

    public TipService(Configuration config, TipRepository repository)
    {
        this.config = config;
        this.repository = repository;
        Picker = new TipPicker(config);
        Plugin.Framework.Update += OnUpdate;
    }

    public TipPicker Picker { get; }
    public Tip? CurrentTip { get; private set; }
    public string? CurrentText { get; private set; }
    public bool IsShowing { get; private set; }
    public bool QueueDialogVisible { get; private set; }
    public string ShowReason { get; private set; } = "";

    public void Dispose() => Plugin.Framework.Update -= OnUpdate;

    public TipContext BuildContext(bool includeDestination = true)
    {
        var (role, dpsType) = TerritoryInfo.RoleFor(Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0);
        if (!includeDestination || lastTerritory == 0)
        {
            return new TipContext { Role = role, DpsType = dpsType, HighestExpansion = config.HighestExpansion };
        }
        return new TipContext
        {
            Role = role,
            DpsType = dpsType,
            TerritoryId = lastTerritory,
            PlaceName = TerritoryInfo.PlaceNameFor(lastTerritory),
            Duty = TerritoryInfo.DutyFor(lastTerritory),
            VisitedBefore = lastTerritoryVisitedBefore,
            HighestExpansion = config.HighestExpansion,
        };
    }

    /// <summary>Shows a tip for a few seconds outside a loading screen, for testing.</summary>
    public void ForceShow(TimeSpan duration)
    {
        if (Show(BuildContext(), "forced"))
            forcedUntil = DateTime.UtcNow + duration;
    }

    private void OnUpdate(IFramework framework)
    {
        TrackTerritory();
        var now = DateTime.UtcNow;

        if (!config.Enabled)
        {
            Hide();
            return;
        }

        if (now < forcedUntil)
            return;

        var loading = Plugin.Condition[ConditionFlag.BetweenAreas] || Plugin.Condition[ConditionFlag.BetweenAreas51];
        if (loading && !wasLoading)
        {
            pendingPick = true;
            destinationChanged = false;
            loadingStarted = now;
        }
        wasLoading = loading;

        if (loading)
        {
            // Wait briefly for the destination territory, so zone lore and duty tips can match it.
            if (pendingPick && (destinationChanged || now - loadingStarted > DestinationWait))
            {
                pendingPick = false;
                Show(BuildContext(destinationChanged), "loading screen");
            }
            return;
        }

        QueueDialogVisible = !Plugin.ClientState.IsLoggedIn && IsAddonVisible(config.LoginQueueAddon);
        if (config.ShowDuringLoginQueue && QueueDialogVisible)
        {
            if (!IsShowing || now - queueTipShownAt > TimeSpan.FromSeconds(Math.Max(5, config.LoginQueueRotateSeconds)))
            {
                Show(BuildContext(includeDestination: false), "login queue");
                queueTipShownAt = now;
            }
            return;
        }

        Hide();
    }

    private void TrackTerritory()
    {
        uint territory = Plugin.ClientState.TerritoryType;
        if (territory == 0 || territory == lastTerritory)
            return;

        lastTerritory = territory;
        destinationChanged = true;
        // Visited before: our own history, or an attuned aetheryte in that zone (covers zones visited before installing).
        lastTerritoryVisitedBefore = config.VisitedTerritories.Contains(territory) || TerritoryInfo.HasAttunedAetheryteIn(territory);

        var changed = config.VisitedTerritories.Add(territory);
        var expansion = Math.Max(TerritoryInfo.ExpansionFor(territory), TerritoryInfo.HighestExpansionFromQuests());
        if (expansion > config.HighestExpansion)
        {
            config.HighestExpansion = expansion;
            changed = true;
        }
        if (changed)
            config.Save();
    }

    private bool Show(TipContext context, string reason)
    {
        var tip = Picker.Pick(repository.Tips, context);
        if (tip == null)
            return false;
        CurrentTip = tip;
        CurrentText = repository.TextFor(tip, config.Language);
        ShowReason = reason;
        IsShowing = true;
        return true;
    }

    private void Hide()
    {
        IsShowing = false;
        pendingPick = false;
    }

    private static bool IsAddonVisible(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;
        var addon = Plugin.GameGui.GetAddonByName(name);
        return !addon.IsNull && addon.IsVisible;
    }
}

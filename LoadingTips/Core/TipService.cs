using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;
using LoadingTips.GameData;

namespace LoadingTips.Core;

/// <summary>Decides when a tip is on screen: loading screens, the login queue, or a forced preview.</summary>
public sealed class TipService : IDisposable
{
    private static readonly TimeSpan DestinationWait = TimeSpan.FromMilliseconds(400);
    private const double FadeOutSeconds = 0.5;
    private const double MaxLingerSeconds = 5;
    // Native windows the game may use for its fade from black; while one is up, the tip keeps lingering.
    private static readonly string[] FadeAddons = ["FadeMiddle", "FadeBack"];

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
    private int highestExpansion;
    private bool lingering;
    private DateTime loadingEnded;
    private double lingerEnd;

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

    /// <summary>Opacity for the overlay: 1 normally, dropping to 0 as the tip fades out after a loading screen.</summary>
    public float Alpha { get; private set; } = 1f;

    /// <summary>Text of the queue addon when it's visible on the title screen (for Debug).</summary>
    public string QueueDialogText { get; private set; } = "";

    /// <summary>True while one of the game's fade windows is visible (for Debug).</summary>
    public bool FadeAddonVisible { get; private set; }

    /// <summary>Highest expansion this character has reached (0 = ARR). Recomputed per login, never shared across characters.</summary>
    public int HighestExpansion => highestExpansion;

    public void RecheckExpansion() => highestExpansion = Math.Max(highestExpansion, PlayerLookup.HighestExpansionFromQuests());

    public void Dispose() => Plugin.Framework.Update -= OnUpdate;

    public TipContext BuildContext(bool includeDestination = true) =>
        includeDestination && lastTerritory != 0
            ? TipContextFactory.ForDestination(lastTerritory, lastTerritoryVisitedBefore, highestExpansion)
            : TipContextFactory.ForPlayer(highestExpansion);

    /// <summary>Shows a tip for a few seconds outside a loading screen, for testing.</summary>
    public void ForceShow(TimeSpan duration)
    {
        if (Show(BuildContext(), "forced"))
            forcedUntil = DateTime.UtcNow + duration;
    }

    private void OnUpdate(IFramework framework)
    {
        var now = DateTime.UtcNow;
        var loading = Plugin.Condition[ConditionFlag.BetweenAreas] || Plugin.Condition[ConditionFlag.BetweenAreas51];
        if (loading && !wasLoading)
        {
            pendingPick = true;
            destinationChanged = false;
            loadingStarted = now;
            lingering = false;
            Alpha = 1f;
        }
        else if (!loading && wasLoading && IsShowing && ShowReason == "loading screen")
        {
            // The game fades in from black after the loading screen; keep the tip up through it.
            lingering = true;
            loadingEnded = now;
            lingerEnd = Math.Clamp(config.LingerSeconds, 0f, (float)MaxLingerSeconds);
        }
        wasLoading = loading;
        FadeAddonVisible = FadeAddons.Any(AddonText.IsVisible);

        // After the edge check, so a zone change in the same frame as the load start still counts as the destination.
        TrackTerritory();

        if (!config.Enabled)
        {
            Hide();
            return;
        }

        if (now < forcedUntil)
            return;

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

        if (lingering)
        {
            var elapsed = (now - loadingEnded).TotalSeconds;
            if (FadeAddonVisible)
                lingerEnd = Math.Min(MaxLingerSeconds, Math.Max(lingerEnd, elapsed + FadeOutSeconds));
            if (elapsed < lingerEnd)
            {
                Alpha = (float)Math.Clamp((lingerEnd - elapsed) / FadeOutSeconds, 0, 1);
                return;
            }
        }

        QueueDialogText = Plugin.ClientState.IsLoggedIn ? "" : AddonText.Read(config.LoginQueueAddon);
        QueueDialogVisible = QueueDialogText.Length > 0 && MatchesQueueText(QueueDialogText);
        if (config.ShowDuringLoginQueue && QueueDialogVisible)
        {
            // Rotate a shown tip on the configured timer; after a failed pick, retry every few seconds, not every frame.
            var wait = IsShowing ? TimeSpan.FromSeconds(Math.Max(5, config.LoginQueueRotateSeconds)) : TimeSpan.FromSeconds(5);
            if (now - queueTipShownAt > wait)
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
        if (!Plugin.ClientState.IsLoggedIn)
        {
            // Title screen or character select: forget the last character's zone and progress.
            lastTerritory = 0;
            lastTerritoryVisitedBefore = false;
            highestExpansion = 0;
            return;
        }

        uint territory = Plugin.ClientState.TerritoryType;
        var contentId = Plugin.PlayerState.ContentId;
        // Right after login the character id can still be 0; wait for it so history isn't saved under a shared key.
        if (territory == 0 || territory == lastTerritory || contentId == 0)
            return;

        lastTerritory = territory;
        destinationChanged = true;

        var visited = VisitedFor(contentId);
        // Visited before: our own history, or an attuned aetheryte in that zone (covers zones visited before installing).
        lastTerritoryVisitedBefore = visited.Contains(territory) || PlayerLookup.HasAttunedAetheryteIn(territory);
        if (visited.Add(territory))
            config.Save();

        // Story progress comes from MSQ only: zones like PvP maps or Island Sanctuary are tagged with
        // later expansions but are open to early characters, so the zone's own expansion doesn't count.
        highestExpansion = Math.Max(highestExpansion, PlayerLookup.HighestExpansionFromQuests());
    }

    private HashSet<uint> VisitedFor(ulong contentId)
    {
        if (!config.VisitedTerritoriesByCharacter.TryGetValue(contentId, out var set))
        {
            set = [];
            config.VisitedTerritoriesByCharacter[contentId] = set;
        }
        return set;
    }

    public string LastShowResult { get; private set; } = "none yet";

    private bool Show(TipContext context, string reason)
    {
        var tip = Picker.Pick(repository.Tips, context);
        if (tip == null)
        {
            LastShowResult = $"{reason}: no eligible tip";
            return false;
        }
        LastShowResult = $"{reason}: {tip.Id}";
        CurrentTip = tip;
        Alpha = 1f;
        CurrentText = repository.TextFor(tip, config.Language);
        ShowReason = reason;
        IsShowing = true;
        return true;
    }

    private void Hide()
    {
        IsShowing = false;
        pendingPick = false;
        lingering = false;
        Alpha = 1f;
    }

    private bool MatchesQueueText(string text)
    {
        // An empty phrase list means "any dialog from that addon counts".
        var phrases = config.LoginQueueText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return phrases.Length == 0 || phrases.Any(p => text.Contains(p, StringComparison.OrdinalIgnoreCase));
    }
}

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
    // Upper bound for keeping the queue tip up between leaving the queue and the first loading screen.
    private static readonly TimeSpan MaxQueueHandoff = TimeSpan.FromSeconds(60);
    // Before reaching the logging-in stage, stage 1 may also mean the queue was cancelled, so only hold it briefly.
    private static readonly TimeSpan MaxIdleBeforeLogin = TimeSpan.FromSeconds(5);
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
    // Last time a tip was picked (or a pick failed); drives rotation and retries.
    private DateTime lastPickAttempt;
    private DateTime tipShownAt;
    private bool loadingIncludesDestination;
    private DateTime forcedUntil;
    private int highestExpansion;
    private bool lingering;
    private DateTime loadingEnded;
    private double lingerEnd;
    private DateTime queueLeft;
    private bool sawLoggingIn;
    // Tips taken down before they could be read, with how often; the second short showing counts as seen,
    // so long tips don't pile up in the bag on fast teleports. Per session, not saved.
    private readonly Dictionary<string, int> shortShowings = [];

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

    /// <summary>True from the first loading screen after the login queue until it fades out; the box keeps the queue position.</summary>
    public bool FirstLoadAfterQueue { get; private set; }

    public double CurrentShownSeconds => IsShowing ? (DateTime.UtcNow - tipShownAt).TotalSeconds : 0;
    public double CurrentReadSeconds => ReadSeconds(CurrentText);
    public string LastRetireResult { get; private set; } = "none yet";

    /// <summary>Opacity for the overlay: 1 normally, dropping to 0 as the tip fades out after a loading screen.</summary>
    public float Alpha { get; private set; } = 1f;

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

    /// <summary>Shows one given tip and text for a few seconds, for the editor's preview. Doesn't count it as seen.</summary>
    public void Preview(Tip tip, string text, TimeSpan duration)
    {
        var now = DateTime.UtcNow;
        Retire(now);
        CurrentTip = tip;
        CurrentText = text;
        ShowReason = "forced";
        Alpha = 1f;
        IsShowing = true;
        lingering = false;
        tipShownAt = now;
        forcedUntil = now + duration;
        LastShowResult = $"preview: {tip.Id}";
    }

    private void OnUpdate(IFramework framework)
    {
        var now = DateTime.UtcNow;
        var loading = Plugin.Condition[ConditionFlag.BetweenAreas] || Plugin.Condition[ConditionFlag.BetweenAreas51];
        if (loading && !wasLoading && IsShowing && ShowReason == "login queue")
        {
            // First load after the login queue: keep the queue tip instead of swapping text mid-transition,
            // and treat it as a loading-screen tip so it fades out with the load.
            pendingPick = false;
            ShowReason = "loading screen";
            FirstLoadAfterQueue = true;
            // Restart the rotation timer, or an old queue tip would be swapped right as the load begins.
            lastPickAttempt = now;
            destinationChanged = false;
            loadingIncludesDestination = false;
            loadingStarted = now;
            lingering = false;
            Alpha = 1f;
        }
        else if (loading && !wasLoading)
        {
            // A tip still fading out from the previous load goes away now, not back to full opacity until the new pick.
            Hide();
            pendingPick = true;
            FirstLoadAfterQueue = false;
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
            lingerEnd = FadeOutSeconds;
        }
        wasLoading = loading;
        FadeAddonVisible = FadeAddons.Any(AddonLookup.IsVisible);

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
                loadingIncludesDestination = destinationChanged;
                Show(BuildContext(loadingIncludesDestination), "loading screen");
            }
            else if (!pendingPick && now - lastPickAttempt > RotateWait(config.LoadingRotateSeconds))
            {
                // Long loading screen (treasure hunts, the first load after login): move on to the next tip.
                loadingIncludesDestination |= destinationChanged;
                Show(BuildContext(loadingIncludesDestination), "loading screen");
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

        var wasInQueue = QueueDialogVisible;
        QueueDialogVisible = !Plugin.ClientState.IsLoggedIn && LobbyLookup.InLoginQueue();
        if (wasInQueue && !QueueDialogVisible)
        {
            queueLeft = now;
            sawLoggingIn = false;
        }
        if (LobbyLookup.LoggingIn())
            sawLoggingIn = true;

        // After the queue the lobby goes 31 -> 1 -> 16 -> 1 before the first loading screen starts;
        // keep the queue tip up across that gap. Logged-in isn't checked: it can flip before the load begins.
        if (IsShowing && ShowReason == "login queue" && !QueueDialogVisible
            && now - queueLeft < MaxQueueHandoff
            && (LobbyLookup.LoggingIn() || (LobbyLookup.Idle() && (sawLoggingIn || now - queueLeft < MaxIdleBeforeLogin))))
            return;

        if (config.ShowDuringLoginQueue && QueueDialogVisible)
        {
            if (now - lastPickAttempt > RotateWait(config.LoginQueueRotateSeconds))
                Show(BuildContext(includeDestination: false), "login queue");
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
        var now = DateTime.UtcNow;
        lastPickAttempt = now;
        Retire(now);

        var tip = Picker.Pick(repository.Tips, context, IsShowing ? CurrentTip?.Id : null);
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
        tipShownAt = now;
        return true;
    }

    /// <summary>
    /// Called when the tip on screen is replaced or hidden. It only counts as seen if it was up long enough to read;
    /// otherwise it stays in the shuffle bag and comes back later.
    /// </summary>
    private void Retire(DateTime now)
    {
        if (!IsShowing || CurrentTip == null || ShowReason == "forced")
            return;
        var shown = (now - tipShownAt).TotalSeconds;
        var needed = ReadSeconds(CurrentText);
        if (shown >= needed)
        {
            Picker.MarkSeen(CurrentTip);
            shortShowings.Remove(CurrentTip.Id);
            LastRetireResult = $"{CurrentTip.Id}: seen ({shown:0.0} s)";
            return;
        }

        var count = shortShowings.GetValueOrDefault(CurrentTip.Id) + 1;
        if (count >= 2)
        {
            Picker.MarkSeen(CurrentTip);
            shortShowings.Remove(CurrentTip.Id);
            LastRetireResult = $"{CurrentTip.Id}: only {shown:0.0} s of {needed:0.0} s, but the second short showing, so seen";
        }
        else
        {
            shortShowings[CurrentTip.Id] = count;
            LastRetireResult = $"{CurrentTip.Id}: only {shown:0.0} s of {needed:0.0} s, kept for later";
        }
    }

    /// <summary>Time to read a tip: about four words a second, between 2 and 6 seconds.</summary>
    private static double ReadSeconds(string? text)
    {
        var words = string.IsNullOrEmpty(text) ? 0 : text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
        return Math.Clamp(words / 4.0, 2.0, 6.0);
    }

    /// <summary>
    /// Rotate a shown tip on the configured timer, but never before it had time to be read;
    /// after a failed pick, retry every few seconds, not every frame.
    /// </summary>
    private TimeSpan RotateWait(int configuredSeconds) =>
        IsShowing
            ? TimeSpan.FromSeconds(Math.Max(Math.Max(5, configuredSeconds), ReadSeconds(CurrentText)))
            : TimeSpan.FromSeconds(5);

    private void Hide()
    {
        Retire(DateTime.UtcNow);
        FirstLoadAfterQueue = false;
        IsShowing = false;
        pendingPick = false;
        lingering = false;
        Alpha = 1f;
    }
}

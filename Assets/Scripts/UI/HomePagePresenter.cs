using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using MyriadOfDragons.UI;
using MyriadOfDragons.Data;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.Story;
using MyriadOfDragons.Empire;

/// <summary>Where Home's top banner gets its ONLY content: an active Event or Season name and the SERVER time it ends, with the display-only server
/// clock that projects that time. Owner decision 2026-10-06 item 6. No authoritative source of either exists on Home today (see
/// <see cref="NoActiveHomeBannerSource"/>), so the banner stays hidden; nothing here may be fabricated or read from the device clock.</summary>
public interface IHomeBannerSource
{
    bool TryGetActive(out string name, out long endsServerUtcMs, out MyriadOfDragons.Frontier.Cc10ServerClock serverClock);
}

/// <summary>The only source Home has: none. There is no Event/Season name or server end timestamp in the Season code (BattlePassOpenValues holds the
/// locked 28-day season LENGTH only), no event record in the profile, and Home has no server-time sample (Cc10ServerClock is fed only by the gated
/// Frontier client). So the banner is hidden until a real source is supplied through <see cref="HomePagePresenter.SetHomeBannerSource"/>.</summary>
public sealed class NoActiveHomeBannerSource : IHomeBannerSource
{
    public bool TryGetActive(out string name, out long endsServerUtcMs, out MyriadOfDragons.Frontier.Cc10ServerClock serverClock)
    {
        name = null; endsServerUtcMs = 0; serverClock = null;
        return false;
    }
}

public partial class HomePagePresenter : MonoBehaviour
{
    /// <summary>Home's player-facing strings, verbatim from docs/HOME_COPY_DECK_2026-10-07.md (ST). Nothing here is reworded or invented.</summary>
    public static class HomeCopy
    {
        public static string ActivitiesTitle => StringTable.T("homepagepresenter.vanguard", "VANGUARD"); // D79: renamed from FIELD OPERATIONS (route ids unchanged)
        public static string QuestsEventsTitle => StringTable.T("homepagepresenter.quests_events", "Quests & Events");
        public static string CommandCircuitSubtitle => StringTable.T("homepagepresenter.three_daily_trials", "Three daily trials.");
        public static string MemoryExpeditionSubtitle => StringTable.T("homepagepresenter.match_the_hidden_tiles", "Match the hidden tiles.");
        public static string EmpireExpeditionSubtitle => StringTable.T("homepagepresenter.view_empire_expeditions", "View Empire expeditions.");
        public static string GuildExpeditionSubtitle => StringTable.T("homepagepresenter.objectives_and_milestones", "Objectives and milestones.");
        public static string WarRoomSubtitle => StringTable.T("homepagepresenter.review_tactical_records", "Review tactical records.");
        public static string ActivityUnavailable => StringTable.T("homepagepresenter.this_activity_is_not_available_yet", "Check back later.");
        public static string ChatTabGlobal => StringTable.T("homepagepresenter.global", "GLOBAL");
        public static string ChatTabGuild => StringTable.T("homepagepresenter.guild", "GUILD");
        public static string ChatTabFriends => StringTable.T("homepagepresenter.friends", "FRIENDS");
        public static string ChatTabPm => StringTable.T("homepagepresenter.soon", "SOON"); // N-22: the PM tab stays visible (D61), disabled, labelled SOON
        public static string PmDisabled => StringTable.T("homepagepresenter.private_messages_are_unavailable", "Private messages open later.");
        public static string ChatEmpty => StringTable.T("homepagepresenter.no_messages_yet", "No messages yet.");
        public static string ChatOffline => StringTable.T("homepagepresenter.chat_is_offline", "Chat is offline.");
        public const string BannerCountdownFormat = "Ends in {0}";
        public static string WorldMapUnavailable => StringTable.T("homepagepresenter.world_map_features_are_not_available", "Check back later.");
    }

    /// <summary>HomeV3 feature-panel Soft invite — must point new players at Start Tutorial.</summary>
    public static string HomeFeatureTutorialInviteCopy =>
        StringTable.T("homepagepresenter.new_here_build_your_deck_then_clear", "New here? Build your deck, then win Stage 1-1.");

    public static string CampaignOnboardingDeckCopy =>
        StringTable.T("homepagepresenter.build_and_confirm_the_starter_deck_t", "Build and confirm the starter deck, then launch Stage 1-1.");
    public static string CampaignOnboardingOrderCopy =>
        StringTable.T("homepagepresenter.campaign_victories_unlock_the_next_s", "Win stages in order: 1-1 → 1-2 → 1-3 → 1-4.");
    public static string CampaignOnboardingGateCopy =>
        StringTable.T("homepagepresenter.empire_gate_enables_chapter_2_access", "Empire Gate enables Chapter 2 access; victories still unlock its stages in order.");

    private GameObject homeCanvasObj;
    private BattleController _battleController;
    private GameBootstrap _boundGameBootstrap;
    private CampaignMapPresenter _storyCampaign;
    private CampaignChapterHubPresenter _campaignChapterHub;
    private bool _returnToCampaignAfterBattle;

    // HUD Text References
    private Text goldHudText;
    private Text gemsHudText;
    private Text energyHudText;
    private Text materialsHudText;
    private Text avatarIdentityText;

    // Current Active Stage Track
    private CampaignStageData currentActiveStage;
    private bool campaignOnboardingActive;
    private string lastCompletedCampaignStageId;
    private static readonly HashSet<string> FirstClearRewardLogStageIds = new HashSet<string>();

    private RetentionTelemetryOutbox _telemetryOutbox;

    /// <summary>Exposed for tests: inject a fake-gateway outbox so Home feature_entry / Campaign
    /// win-loss emits are observable without Unity Cloud Code.</summary>
    public RetentionTelemetryOutbox TelemetryOutboxForTests => _telemetryOutbox;

    public void BindTelemetryOutboxForTests(RetentionTelemetryOutbox outbox) =>
        _telemetryOutbox = outbox;

    private bool _autoStartTutorialWhenReady;

    /// <summary>Startup Continue calls this right after adding Home: a player whose onboarding is incomplete goes straight
    /// to the tutorial Story once Home has built, instead of having to find the WELCOME card. Returning players (any match
    /// played) are unaffected and simply land on Home.</summary>
    public void RequestTutorialAutoStartIfOnboardingIncomplete() => _autoStartTutorialWhenReady = true;

    /// <summary>Same proxy the WELCOME / START TUTORIAL card already uses: no match played yet.</summary>
    private static bool IsOnboardingIncomplete()
    {
        PlayerProfile profile = SaveManager.SaveData;
        if (profile == null) return true;
        // A resumed/reconnected profile that already claimed a stage reward has played the opening even if its match counter
        // has not synced: it must bypass the one-shot opening presentation. No new Save field - existing progress only.
        if (profile.claimedStageRewardIds != null && profile.claimedStageRewardIds.Count > 0) return false;
        // MS-45 N-15: a finished (or skipped) opening Story is recorded in the existing seenChapters list, so STORY stops replaying the tutorial.
        if (profile.seenChapters != null && profile.seenChapters.Contains(TutorialOpeningStoryId)) return false;
        return profile.totalMatches == 0;
    }

#if MOD_DEMO_DATA
    private IHomeBannerSource _bannerSource = new DemoHomeBannerSource(); // DEMO DATA: owner-review builds only
#else
    private IHomeBannerSource _bannerSource = new NoActiveHomeBannerSource();
#endif
    private GameObject _bannerObj;
    private Text _bannerName;
    private Text _bannerCountdown;
    private float _bannerNextRefresh;
    private Text _eventsTimerText;
    private readonly Text[] _railBadges = new Text[1]; // QUESTS count badge (hidden at 0)

    /// <summary>Quests badge = real, locally-derived claimables only: today's Daily Login claim not yet taken, plus Daily Quests (slots 1-2) complete but unclaimed.
    /// No other rail item has a real count source on Home (chat and mail unread counts are server-reported and not loaded here), so none gets a badge.</summary>
    private void RefreshRailBadges() { SetRailBadge(0, QuestsBadgeCount(SaveManager.SaveData)); RefreshChatDot(); }

    // ---- MT-61: the CHAT rail item and its unread dot
    private GameObject _railChatDot;
    private bool _chatUnreadInFlight;

    /// <summary>CHAT is drawn only where Chat can open: the Chat gate is on and the player may use social features (an under-13 player has none).</summary>
    private static bool ChatRailVisible => MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Chat) && MyriadOfDragons.UI.AgeGate.SocialAllowed;

    private static System.Collections.Generic.IEnumerable<string> ChatChannelIds()
    {
        foreach (string label in ChatSocialOpenValues.ChannelLabels) if (label != "DM") yield return ChatSocialPresenter.ChannelIdFor(label);
    }

    /// <summary>The dot shows while any chat channel has an unseen message (from the session's last-seen markers); hidden at zero.</summary>
    private void RefreshChatDot()
    {
        if (_railChatDot == null) return;
        _railChatDot.SetActive(ChatUnreadTracker.UnreadCount(ChatChannelIds()) > 0);
        if (Application.isPlaying) _ = RefreshChatUnreadAsync();
    }

    /// <summary>Reads each channel's newest message once (8 s limit; an unreadable channel adds nothing) and updates the dot.</summary>
    public async System.Threading.Tasks.Task RefreshChatUnreadAsync()
    {
        if (_chatUnreadInFlight || _railChatDot == null) return;
        IChatSocialGateway gateway = _homeChatGateway ?? (Application.isPlaying ? (_homeChatGateway = NewHomeChatGateway()) : null);
        if (gateway == null) return;
        _chatUnreadInFlight = true;
        try
        {
            foreach (string id in ChatChannelIds())
            {
                try
                {
                    FetchChatHistoryGatewayResult r = await MyriadOfDragons.Realm.NetworkTimeout.Run(gateway.FetchChannelHistoryAsync(id, 1, System.Threading.CancellationToken.None));
                    if (r == null || !r.success || r.messages == null) continue;
                    long newest = 0;
                    foreach (ChatMessageDto m in r.messages) if (m != null && m.sentUtcMs > newest) newest = m.sentUtcMs;
                    if (newest > 0) ChatUnreadTracker.Observe(id, newest);
                }
                catch (System.Exception) { }
            }
        }
        finally { _chatUnreadInFlight = false; }
        if (this != null && _railChatDot != null) _railChatDot.SetActive(ChatUnreadTracker.UnreadCount(ChatChannelIds()) > 0);
    }

    /// <summary>P2686: the Empire home rail's CHAT entry opens the Social drawer on its Chat tab (the same entry the retired 2D rail used).</summary>
    public void OpenChat() => OpenSocialDrawer(SocialDrawerTab.Chat);

    /// <summary>P2686: channels with an unseen message (the Empire home rail draws its own unread dot from this).</summary>
    public static int ChatUnreadCount() => ChatUnreadTracker.UnreadCount(ChatChannelIds());

    public bool ChatUnreadDotVisibleForTests => _railChatDot != null && _railChatDot.activeSelf;

    /// <summary>CR-209: the Quests count, readable by the Empire HUD's rail (the same real, locally derived number the hidden Home badge uses).</summary>
    public static int QuestsBadgeCount(PlayerProfile p)
    {
        int quests = 0;
        if (p != null)
        {
            System.DateTime now = MyriadOfDragons.Season.ServerClock.UtcNow;      // MT-38: the server's day once known
            if (MyriadOfDragons.Season.DailyLoginQuestsOpenValues.LoginClaimAvailable
                && !MyriadOfDragons.Season.DailyLoginQuestsService.IsLoginClaimedToday(p, now)) quests++; // N-25: an unclaimable login never counts
            for (int slot = 0; slot < MyriadOfDragons.Season.DailyLoginQuestsService.QuestSlotCount; slot++) // N-55: all three quest slots
            {
                var q = MyriadOfDragons.Season.DailyLoginQuestsService.GetQuest(p, slot, now);
                if (MyriadOfDragons.Season.DailyLoginQuestsOpenValues.QuestClaimAvailable && q.IsComplete && !q.IsClaimed) quests++;
            }
        }
        return quests;
    }

    private void SetRailBadge(int index, int count)
    {
        Text t = _railBadges[index];
        if (t == null) return;
        t.text = count.ToString();
        t.transform.parent.gameObject.SetActive(count > 0);
    }

    /// <summary>Supplies the top banner's event/season name and server end time (null restores the no-source default, which keeps it hidden).</summary>
    public void SetHomeBannerSource(IHomeBannerSource source)
    {
        _bannerSource = source ?? new NoActiveHomeBannerSource();
        RefreshHomeBanner();
    }

    public GameObject HomeBannerObjectForTests => _bannerObj;

    // N1: a hub card destroys its hub and opens a leaf; when that leaf's own Back re-shows Home, the hub it came from is re-opened instead.
    private string _currentHubName;
    private string _hubReturnName;
    private bool _hubReturnArmed;

    private void ReturnToHubIfLeafClosed()
    {
        if (_hubReturnName == null || homeCanvasObj == null) return;
        if (!homeCanvasObj.activeSelf) { _hubReturnArmed = true; return; } // the leaf is on screen (Home hidden)
        if (!_hubReturnArmed) return;
        string hub = _hubReturnName;
        _hubReturnName = null;
        _hubReturnArmed = false;
        switch (hub)
        {
            case "ActivitiesHub": OpenActivitiesHub(); break;
        }
    }

    // MS-35 (NAV BLUEPRINT V2 BACK-1..4, 7..10): ONE opener stack. A screen that opens another screen pushes a "reopen me" action first; the
    // opened screen's Back pops and runs it (after destroying itself), and falls through to Home when the stack is empty. Showing Home clears it.
    private readonly Stack<System.Action> _openers = new Stack<System.Action>();

    /// <summary>Pushes the action that re-opens the CURRENT screen; call it right before opening the next one. Public so the Frontier host
    /// (BACK-10: Guild Hall -> Frontier tab) can push on open and pop on its own Back.</summary>
    public void PushOpener(System.Action reopen)
    {
        if (reopen != null) _openers.Push(reopen);
    }

    /// <summary>Pops and runs the most recent opener. False (nothing run) when the stack is empty, so the caller returns Home itself.</summary>
    public bool PopOpener()
    {
        if (_openers.Count == 0) return false;
        System.Action reopen = _openers.Pop();
        reopen();
        return true;
    }

    public int OpenerDepth => _openers.Count;

    private void ShowHomeFromScreen()
    {
        _openers.Clear();
        ShowHomeCanvas();
    }

    /// <summary>MT-80: the pair for every screen that covers Home. <see cref="HideHomeForScreen"/> hides the Home hub and clears stale screen canvases (which includes the EmpireCanvas, destroyed outright); <see cref="ShowHomeCanvas"/> shows the hub again and drops an Empire presenter whose canvas that cleanup destroyed,
    /// so the redirect rebuilds the Empire at once instead of leaving a Home with no scene until the reconciler notices.</summary>
    private void HideHomeForScreen()
    {
        if (homeCanvasObj != null) homeCanvasObj.SetActive(false);
        CampaignMapPresenter.CleanupStaleMetagameCanvases();
        DropUnbuiltEmpire();
    }

    private void ShowHomeCanvas()
    {
        DropUnbuiltEmpire();
        if (homeCanvasObj != null)
        {
            homeCanvasObj.SetActive(true);
            // CR-595: with the Empire as Home the old hub canvas is only the route host: it is switched on (the redirect needs it) but never drawn or tappable over the Empire
            if (Application.isPlaying && EmpireHomeFlag.Active())
            {
                CanvasGroup g = homeCanvasObj.GetComponent<CanvasGroup>() ?? homeCanvasObj.AddComponent<CanvasGroup>();
                g.alpha = 0f; g.blocksRaycasts = false; g.interactable = false;
            }
        }
        // WH P2109: a newly fetched kill-switch document applies here (Home, never in a battle)
        if (GameBootstrap.Instance == null || !GameBootstrap.Instance.IsBattleOnScreen) MyriadOfDragons.Metagame.ReleaseFlags.RefreshRemoteOverlay();
        RefreshTopHUD();
    }

    private void DropUnbuiltEmpire()
    {
        EmpirePresenter e = GetComponent<EmpirePresenter>();
        if (e != null && !e.IsBuilt) DestroyPresenterNow(e);
    }

    /// <summary>Back from a leaf screen: re-open whichever screen opened it, else Home.</summary>
    private void LeaveToOpenerOrHome()
    {
        Debug.Log("[CR-596] close " + (string.IsNullOrEmpty(_lastScreen) ? "screen" : _lastScreen) + " -> " + (_openers.Count > 0 ? "opener" : "Home"));
        if (!PopOpener()) ShowHomeFromScreen();
    }

    /// <summary>CR-165: the old four-tile Home hub is not a reachable screen any more - Home IS the Empire (its chrome carries Story / Cards / Vanguard / Build and the left rail).
    /// Whenever the hub canvas would be on screen (it is only active while no leaf screen is open), it is drawn invisible and non-raycast and the Empire opens instead. The hub objects stay
    /// alive only as the route host that EmpireHomeRoutes invokes (Pillar_*, HomeRail_*).</summary>
    public void RedirectHomeHubForTests() => RedirectHomeHubToEmpire(true);

    private void RedirectHomeHubToEmpire(bool editMode = false)
    {
        if (homeCanvasObj == null || !homeCanvasObj.activeSelf || (!Application.isPlaying && !editMode)) return;
        if (AnyLeafOpen()) return;
        CanvasGroup g = homeCanvasObj.GetComponent<CanvasGroup>();
        if (g == null) g = homeCanvasObj.AddComponent<CanvasGroup>();
        g.alpha = 0f; g.blocksRaycasts = false; g.interactable = false;
        // A stale presenter can survive after its canvas was cleaned up by the navigation
        // spine.  Treat the pair as live only when the canvas is present and active; otherwise
        // rebuild it instead of returning with Home hidden and no drawn Empire surface.
        EmpirePresenter existingEmpire = gameObject.GetComponent<EmpirePresenter>();
        // CR-596: a built Empire that carries its chrome is the screen (the old test also needed GameObject.Find("EmpireCanvas") active and destroyed a healthy Empire whenever that lookup failed)
        if (existingEmpire != null && existingEmpire.IsBuilt && existingEmpire.HasHomeChrome) return;
        if (AnyBuiltEmpire()) return;      // CR-598: an Empire built on another object is still the Home
        if (EmpireEntryPolicy.AutoOpenInProgress || _openingEmpire) return;
        Debug.Log("[CR-596] hub redirect rebuilds the Empire (presenter=" + (existingEmpire == null ? "none" : existingEmpire.IsBuilt ? "built without chrome" : "canvas gone") + ")");
        if (existingEmpire != null) DestroyPresenterNow(existingEmpire);
        OpenEmpire();
    }

    // ---- MT-68: Home is shown whenever no screen is open (one deterministic rule instead of every Back remembering to do it)
    private float _nextReconcile, _hiddenSince = -1f, _nextHubRedirect;
    private static readonly string[] LeafCanvasNames =
    {
        "CampaignMapCanvas", "ShopCanvas", "DeckBuilderCanvas", "CollectionCanvas", "AvatarCanvas", "EmpireExpeditionCanvas", "BattlePassCanvas", "DailyLoginQuestsCanvas", "EventsCanvas",
        "EmpireBuildingDetailCanvas", "BazaarCanvas", "GuildHallEntryCanvas", "GuildSocialActionsCanvas", "GuildExpeditionCanvas", "ChatSocialCanvas", "MemoryExpeditionCanvas", "MailInboxCanvas", "FriendsCanvas",
        "VipSubscriptionCanvas", "PermitWeekKeyCanvas", "SpellLoadoutPickerCanvas", "TacticalPuzzleCanvas", "SoloCircuitCanvas", "SettingsCanvas", "Cc10FrontierCanvas", "SocialDrawer", "ActivitiesHub",
        "GuildHallManagementCanvas", "StoryCanvas",      // CR-554: open screens the Home did not know (the gate's list has them): with them missing the reconcile / redirect treated the Home as free under them
    };

    /// <summary>True while any leaf screen (or a battle, or the startup landing) is on screen.</summary>
    private bool AnyLeafOpen() => OpenLeafName() != null;

    /// <summary>CR-592: the name of the first leaf screen found open (null when none), so a log can say which one keeps the Home from being restored.</summary>
    private string OpenLeafName()
    {
        if (StartupSoftLandingPresenter.IsUp) return "StartupSoftLanding";
        if (_tabHubObj != null && _tabHubObj.activeInHierarchy) return "TabHub";
        if (_socialDrawerObj != null && _socialDrawerObj.activeInHierarchy) return "SocialDrawer";
        foreach (string n in LeafCanvasNames) { GameObject g = GameObject.Find(n); if (g != null && g.activeInHierarchy) return n; }
        // CR-594: the BattleController GameObject is created at startup and never deactivated, so "the component is active" was true for the whole session and AnyLeafOpen never went false (it silenced ReconcileHome,
        // the hub redirect and the chrome watchdog). A battle is on screen only while the battle canvas is shown (GameBootstrap.SetBattleCanvasVisible), which BattleCanvasVisibleForTests reports.
        GameBootstrap boot = GameBootstrap.Instance;
        return boot != null && boot.BattleCanvasVisibleForTests ? "BattleCanvas" : null;
    }

    /// <summary>MT-68: with no screen open the Home hub canvas must be active, and the Empire scene must exist: a Back that forgot to restore Home (or a screen that was closed by another route) can no longer leave a blank page.
    /// A hidden hub with nothing open for 1.5 s is restored; an Empire presenter whose canvas is gone is dropped so the redirect rebuilds it.</summary>
    private void ReconcileHome()
    {
        if (!Application.isPlaying || homeCanvasObj == null || Time.unscaledTime < _nextReconcile) return;
        _nextReconcile = Time.unscaledTime + 0.5f;
        bool leaf = AnyLeafOpen();
        if (homeCanvasObj.activeSelf)
        {
            _hiddenSince = -1f;
            EmpirePresenter e = GetComponent<EmpirePresenter>();
            if (e != null && !e.IsBuilt && !leaf) { Debug.Log("[HomeNav] the Empire presenter has no canvas and no screen is open: rebuilding it"); SafeDestroy(e); }
            return;
        }
        if (leaf) { _hiddenSince = -1f; return; }
        if (_hiddenSince < 0f) { _hiddenSince = Time.unscaledTime; return; }
        if (Time.unscaledTime - _hiddenSince < 1.5f) return;
        _hiddenSince = -1f;
        Debug.Log("[HomeNav] Home was hidden with no screen open for 1.5 s: restoring it");
        ShowHomeFromScreen();
    }

    // ---- CR-598: ONE HomePagePresenter runs the Home logic (watchdog, reconcile, redirect). The build can carry two (the start scene's own object and the one the startup landing adds): each one's GetComponent<EmpirePresenter>()
    // then saw "none" while the other held the Empire, rebuilt it, and the two destroyed each other's EmpireCanvas for ever. The owner is the first that has a Home canvas.
    private static HomePagePresenter s_primary;
    private bool _loggedSecond;

    /// <summary>CR-598: the presenter that owns the Home logic (the first with a built Home canvas); other instances are left to their own screens.</summary>
    public static HomePagePresenter Primary => s_primary != null ? s_primary : Object.FindAnyObjectByType<HomePagePresenter>(FindObjectsInactive.Include);

    private bool OwnsHomeLogic()
    {
        if (s_primary == null && homeCanvasObj != null) { s_primary = this; Debug.Log("[CR-598] Home logic owner: " + gameObject.name); }
        if (s_primary == null || s_primary == this) return true;
        if (!_loggedSecond) { _loggedSecond = true; Debug.Log("[CR-598] a second HomePagePresenter (" + gameObject.name + ") is ignored by the Home watchdog / reconcile / redirect; owner is " + s_primary.gameObject.name); }
        return false;
    }

    private static bool AnyBuiltEmpire()
    {
        foreach (EmpirePresenter p in Object.FindObjectsByType<EmpirePresenter>(FindObjectsSortMode.None)) if (p != null && p.IsBuilt) return true;
        return false;
    }

    private float _nextRebuildLog;
    private void LogRebuildCount()
    {
        if (Time.unscaledTime < _nextRebuildLog) return;
        _nextRebuildLog = Time.unscaledTime + 10f;
        if (EmpirePresenter.BuildCount > 1) Debug.Log("[CR-598] rebuild count " + (EmpirePresenter.BuildCount - 1) + " (Empire canvases built this session: " + EmpirePresenter.BuildCount + ")");
    }

    // ---- CR-591: ONE watchdog for the Home chrome, whatever screen the player came back from.
    // Cause: every screen hides Home its own way (HideHomeForScreen, a bare homeCanvasObj.SetActive(false), OpenEmpire, a popup that keeps Home active but whose cleanup destroys EmpireCanvas) and every Back
    // restores it its own way; one that forgets leaves the 3D island (a separate world, not on EmpireCanvas) drawn with no rail, top bar or bottom row, and "[EmpireHome] still waiting: Home canvas hidden".
    // The rule here does not depend on which screen it was: with no screen open, the Empire must exist, carry its chrome and have the Home canvas on; if not for 0.6 s it is rebuilt.
    private string _lastScreen = string.Empty;
    private float _chromeBadSince = -1f;
    private int _chromeRepairs;

    private float _nextChromeCheck;
    private readonly Dictionary<string, float> _chromeLogAt = new Dictionary<string, float>();

    /// <summary>CR-592: one log line per reason per 5 s, so the next run shows which early return the watchdog took.</summary>
    private void ChromeWhy(string reason)
    {
        float now = Time.unscaledTime;
        if (_chromeLogAt.TryGetValue(reason, out float at) && now - at < 5f) return;
        _chromeLogAt[reason] = now;
        Debug.Log("[CR-592] home chrome watchdog: " + reason);
    }

    private void EnsureHomeChrome()
    {
        if (!Application.isPlaying) return;
        if (Time.unscaledTime < _nextChromeCheck) return;
        _nextChromeCheck = Time.unscaledTime + 0.25f;
        if (StartupSoftLandingPresenter.IsUp) { ChromeWhy("skipped: the startup landing is up"); return; }
        if (EmpirePresenter.ForceClassicMapForTests) { ChromeWhy("skipped: ForceClassicMapForTests"); return; }
        string leafName = OpenLeafName();
        if (leafName != null) { _chromeBadSince = -1f; ChromeWhy("skipped: a screen counts as open (" + leafName + ")"); return; }
        if (!EmpireHomeFlag.Active()) { _chromeBadSince = -1f; ChromeWhy("skipped: EmpireHomeFlag.Active() is false"); return; }
        if (!EmpireLivingSceneView.Available()) { _chromeBadSince = -1f; ChromeWhy("skipped: EmpireLivingSceneView.Available() is false"); return; }
        EmpirePresenter e = GetComponent<EmpirePresenter>();
        // the Home canvas: the field, or the child the boot looks at when the field is not set
        GameObject hc = homeCanvasObj;
        if (hc == null) { Transform t = transform.Find("HomePageCanvas"); if (t != null) hc = t.gameObject; }
        bool chromeOk = e != null && e.IsBuilt && e.HasHomeChrome && e.CanvasObjectForTests.activeInHierarchy;
        // CR-595: with the Empire as Home the old hub canvas is OFF by design (OpenEmpire hides it), so it is not part of "healthy": healthy = the Empire is built, carries its chrome and its canvas is active
        bool homeOk = true;
        if (chromeOk) { _chromeBadSince = -1f; return; }
        ChromeWhy("needs repair: empire=" + (e == null ? "none" : e.IsBuilt ? (e.HasHomeChrome ? "built" : "built without chrome") : "canvas gone") + ", homeCanvas=" + (hc == null ? "missing" : hc.activeSelf ? "on" : "off") + ", repairs so far " + _chromeRepairs);
        if (_chromeBadSince < 0f) { _chromeBadSince = Time.unscaledTime; return; }
        if (Time.unscaledTime - _chromeBadSince < 3f) return;      // CR-596: 3 s of continuous breakage
        _chromeBadSince = -1f;
        if (_chromeRepairs >= 2) { ChromeWhy("gave up: already repaired twice this session"); return; }      // CR-596: never more than twice per session
        _chromeRepairs++;
        Debug.Log("[CR-591] Home chrome restored by " + (string.IsNullOrEmpty(_lastScreen) ? "unknown screen" : _lastScreen) + " (empire=" + (e == null ? "none" : e.IsBuilt ? (e.HasHomeChrome ? "built" : "built without chrome") : "canvas gone") + ", homeCanvas=" + (homeOk ? "on" : "off") + ")");
        if (EmpireEntryPolicy.AutoOpenInProgress) return;      // the boot is opening the Empire right now
        Debug.Log("[CR-596] watchdog tears down the Empire presenter (" + (e == null ? "none" : e.IsBuilt ? "built without chrome" : "canvas gone") + ") repair " + _chromeRepairs + " of 2");
        if (e != null) DestroyPresenterNow(e);      // only reached when the Empire is missing, has no canvas or no chrome: a healthy one is never touched
        OpenEmpire();
        ShowHomeCanvas();
    }

    /// <summary>MT-68: the smoke route's recovery: closes every leaf screen and shows Home.</summary>
    public void ForceHomeForSmoke()
    {
        CampaignMapPresenter.CleanupStaleMetagameCanvases();
        if (_tabHubObj != null) SafeDestroy(_tabHubObj);
        if (_socialDrawerObj != null) SafeDestroy(_socialDrawerObj);
        EmpirePresenter e = GetComponent<EmpirePresenter>();
        if (e != null) SafeDestroy(e);
        ShowHomeFromScreen();
    }

    private void Update()
    {
        bool owner = OwnsHomeLogic();
        if (owner) EnsureHomeChrome();      // CR-592: its own throttle, not behind ReconcileHome's guards
        ReturnToHubIfLeafClosed();
        if (owner) ReconcileHome();
        if (owner && Application.isPlaying) LogRebuildCount();
        if (owner && Application.isPlaying && Time.unscaledTime >= _nextHubRedirect) { _nextHubRedirect = Time.unscaledTime + 0.2f; RedirectHomeHubToEmpire(); }      // CR-554: WH-310 removed the only production call of this redirect (it ran every frame); without it Back from every screen left the invisible hub with no Empire behind it. Throttled to 5 per second (it scans for open screens); it does nothing while a screen is open.
        if (_bannerObj == null || Time.unscaledTime < _bannerNextRefresh) return;
        _bannerNextRefresh = Time.unscaledTime + 1f;
        RefreshHomeBanner();
    }

    /// <summary>Top banner (owner decision 2026-10-06 item 6), between the player block and the currency strip (x 484-860, y 16-76; it starts at
    /// 484 rather than 430 so it clears the identity hit region, which ends at about x 473). Shows ONLY an active Event or Season name with a server
    /// countdown and is hidden otherwise; tapping it opens the Quests/Events hub. Placeholder plate until UI/UX delivers the empty banner shell. No
    /// purchase offer, no price, no invented text.</summary>
    private void BuildHomeBanner(Transform parent)
    {
        _bannerObj = new GameObject("HomeBanner", typeof(RectTransform), typeof(Image), typeof(Button), typeof(RectMask2D));
        _bannerObj.transform.SetParent(parent, false);
        PlaceCanvasPx(_bannerObj.GetComponent<RectTransform>(), 484f, 16f, 376f, 60f);
        Image img = _bannerObj.GetComponent<Image>();
        // Events-pill style: dark navy plate with a thin gold outline (edge lines, not the Outline effect, which tinted the whole fill brown).
        img.color = new Color(0.03f, 0.05f, 0.10f, 0.88f);
        img.raycastTarget = true;
        // MS-46: the approved kit frame ring over the dark plate (was two flat gold edge lines), Cinzel text below.
        GameObject bannerRing = new GameObject("BannerRing", typeof(RectTransform), typeof(Image));
        bannerRing.transform.SetParent(_bannerObj.transform, false);
        UISharedFoundation.StretchFull((RectTransform)bannerRing.transform);
        Image bannerRingImg = bannerRing.GetComponent<Image>();
        bannerRingImg.raycastTarget = false;
        DeckShellKit.SkinPanel(bannerRingImg, "C_DescriptionPanel_FrameRing");
        Button btn = _bannerObj.GetComponent<Button>();
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() => OpenQuestsEventsHub(1));

        _bannerName = UISharedFoundation.CreateText(_bannerObj.transform, "BannerName", string.Empty, UITextRole.Body, TextAnchor.MiddleLeft,
            HexColor("#F2E5C9"), true, new Vector2(240f, 40f));
        _bannerName.fontSize = 22;
        _bannerName.font = HomeArtBoundLayout.CinzelBold(); // MS-46
        _bannerName.fontStyle = FontStyle.Bold;
        _bannerName.horizontalOverflow = HorizontalWrapMode.Overflow;
        _bannerName.raycastTarget = false;
        RectTransform nr = _bannerName.rectTransform;
        // Two stacked lines (a 23-character name and "Ends in {time}" do not fit side by side in 376 px at the 22 px floor): name above, countdown below.
        nr.anchorMin = new Vector2(0f, 0.5f); nr.anchorMax = new Vector2(1f, 1f);
        nr.offsetMin = new Vector2(12f, 0f); nr.offsetMax = new Vector2(-12f, -2f);

        _bannerCountdown = UISharedFoundation.CreateText(_bannerObj.transform, "BannerCountdown", string.Empty, UITextRole.Body, TextAnchor.MiddleLeft,
            HexColor("#CFC3A8"), true, new Vector2(130f, 40f));
        _bannerCountdown.fontSize = 22;
        _bannerCountdown.font = HomeArtBoundLayout.CinzelRegular(); // MS-46
        _bannerCountdown.horizontalOverflow = HorizontalWrapMode.Overflow;
        _bannerCountdown.raycastTarget = false;
        RectTransform cr = _bannerCountdown.rectTransform;
        cr.anchorMin = new Vector2(0f, 0f); cr.anchorMax = new Vector2(1f, 0.5f);
        cr.offsetMin = new Vector2(12f, 2f); cr.offsetMax = new Vector2(-12f, 0f);

        _bannerObj.SetActive(false); // hidden until a real source reports an active event/season
        RefreshHomeBanner();
    }

    private void RefreshHomeBanner()
    {
        if (_bannerObj == null) return;
        string name; long endsUtcMs; MyriadOfDragons.Frontier.Cc10ServerClock clock;
        bool active = _bannerSource != null
            && _bannerSource.TryGetActive(out name, out endsUtcMs, out clock)
            && !string.IsNullOrWhiteSpace(name)
            && clock != null && clock.HasSample              // server time only: never the device clock
            && clock.RemainingMs(endsUtcMs) > 0;
        if (!active)
        {
            if (_bannerObj.activeSelf) _bannerObj.SetActive(false);
            if (_eventsTimerText != null) _eventsTimerText.text = string.Empty; // no real/demo event: the Events pill shows no digits
            return;
        }

        _bannerSource.TryGetActive(out name, out endsUtcMs, out clock);
        if (_eventsTimerText != null) _eventsTimerText.text = MyriadOfDragons.Frontier.Cc10ServerClock.FormatRemaining(clock.RemainingMs(endsUtcMs));
        _bannerName.text = name;
        _bannerCountdown.text = string.Format(HomeCopy.BannerCountdownFormat, MyriadOfDragons.Frontier.Cc10ServerClock.FormatRemaining(clock.RemainingMs(endsUtcMs)));
        if (!_bannerObj.activeSelf) _bannerObj.SetActive(true);
    }

    void Start()
    {
        SaveManager.Load();
        MyriadOfDragons.Metagame.FunnelTelemetryServices.Record(MyriadOfDragons.Metagame.FunnelSteps.SessionStart); MyriadOfDragons.Metagame.FunnelTelemetryServices.Record(MyriadOfDragons.Metagame.FunnelSteps.HomeOpen);      // MT-36 funnel: Home is up

        // MS-CC11-043: Start() previously always rebuilt, even when BuildHomePageUIForTests() had
        // already built the real UI earlier in the same frame (AddComponent() runs Awake()
        // synchronously but defers Start() to Unity's own next Update pass - a test that calls
        // BuildHomePageUIForTests() immediately after AddComponent, then yields one frame, used to
        // race Start()'s own automatic rebuild). BuildHomePageUI() is now idempotent (tears down any
        // existing homeCanvasObj first), but skipping the redundant auto-rebuild here avoids
        // destroying a canvas reference a caller may have already captured in that same frame.
        if (homeCanvasObj == null) BuildHomePageUI();

        // Home is the phase-1 proof surface and should own first render. Keep battle canvas
        // hidden until the explicit TO BATTLE action is invoked.
        GameBootstrap.Instance?.SetBattleCanvasVisible(false);

        // Narrative onboarding (ShowTutorialDialogue) is deferred pending Narrative-owned
        // approved content and a working dialogue panel - it must not block Home startup.

        // Subscribe to Claude's Battle Outcome Event
        BindBattleControllerForTests(FindAnyObjectByType<BattleController>());

        // Battle/metagame return handoff: restores Home once GameBootstrap's "Return to City"
        // has hidden the battle canvas - see BindGameBootstrapForTests' own comment.
        BindGameBootstrapForTests(GameBootstrap.Instance);

        RollDailyQuestDayBeforePlay();

        if (_autoStartTutorialWhenReady)
        {
            _autoStartTutorialWhenReady = false;
            if (IsOnboardingIncomplete()) OnStartTutorialClicked();
            else TryAutoOpenDailyLogin();   // returning player: Home, with the Daily Login popup first when a claim is available
        }
    }

    /// <summary>On login (Startup Continue) a returning player with an unclaimed Daily Login is taken to it; its Back returns to Home.
    /// Nothing opens when today's claim is already taken, so it never reappears that day. One claim per UTC day and the
    /// saved lastLoginClaimUtcDate are enforced by DailyLoginQuestsService.</summary>
    private bool TryAutoOpenDailyLogin()
    {
        PlayerProfile profile = SaveManager.SaveData;
        if (profile == null) return false;
        if (!MyriadOfDragons.Season.DailyLoginQuestsOpenValues.LoginClaimAvailable) return false; // MS-45 N-25: nothing to claim in a real build, so never auto-open Quests
        if (MyriadOfDragons.Season.DailyLoginQuestsService.IsLoginClaimedToday(profile, MyriadOfDragons.Season.ServerClock.UtcNow)) return false;      // MT-38
        OpenDailyLoginQuests();
        return true;
    }

    /// <summary>Daily "Win/Play" objectives count matches against a counter snapshot taken when the UTC quest day rolls. That roll
    /// used to happen only when Daily Login was first opened, so a battle won before it that day was baked into the snapshot and the
    /// objective read 0/1. Rolling the day here - on Home start and again at battle launch, both before any match result is recorded -
    /// makes the win count from the first match of the day. Persisted only when the day actually rolled.</summary>
    private static void RollDailyQuestDayBeforePlay()
    {
        PlayerProfile profile = SaveManager.SaveData;
        if (profile == null) return;
        string before = profile.dailyQuestUtcDate;
        MyriadOfDragons.Season.DailyLoginQuestsService.EnsureQuestDay(profile, System.DateTime.UtcNow);
        if (profile.dailyQuestUtcDate != before) SaveManager.Save();
    }

    /// <summary>Exposed for tests: the pre-play quest-day roll.</summary>
    public static void RollDailyQuestDayBeforePlayForTests() => RollDailyQuestDayBeforePlay();

    /// <summary>Exposed for tests: the login Daily Login prompt decision (Start() never fires in EditMode).</summary>
    public bool TryAutoOpenDailyLoginForTests() => TryAutoOpenDailyLogin();

    /// <summary>Exposed for tests: Start() never fires in EditMode (no Play Mode lifecycle),
    /// so this is the only way a test can subscribe HandleMatchCompleted to a real
    /// BattleController and exercise the real reward-handler path - the same two lines
    /// Start() itself runs, and nothing else (no save load, no UI build, no dialogue).
    /// HandleMatchCompleted itself stays private; only this subscription step is exposed.</summary>
    public void BindBattleControllerForTests(BattleController controller)
    {
        _battleController = controller;
        if (_battleController != null)
        {
            _battleController.OnMatchCompleted += HandleMatchCompleted;
        }
    }

    /// <summary>Exposed for tests: BuildHomePageUI() is private and only ever called from
    /// Start(), which never fires in EditMode - this is the only way a test can build Home's
    /// UI and inspect the result without Play Mode.</summary>
    public void BuildHomePageUIForTests() => BuildHomePageUI();

    /// <summary>Exposed for tests: invokes the exact private handler the real "To Battle" tile's
    /// Button.onClick calls (see CreateHeroTile's own wiring) - the saved-deck gate, the
    /// starter-entitlement call, and the Deck-Builder-vs-Battle branch all live in
    /// OnToBattleClicked itself and are not reimplemented here.</summary>
    public void OnToBattleClickedForTests() => OnToBattleClicked();

    /// <summary>Exposed for tests: read-only access to the canvas BuildHomePageUIForTests()
    /// just built, so a test can inspect it without a broader production accessor.</summary>
    public GameObject HomeCanvasObjectForTests => homeCanvasObj;

    /// <summary>Exposed for tests: drives the real HandleMatchCompleted reward/telemetry path
    /// without a full BattleController resolution (same pattern as SetActiveStageForTests).</summary>
    public void NotifyMatchCompletedForTests(MatchResult result) => HandleMatchCompleted(result);

    /// <summary>Exposed for tests: sets currentActiveStage exactly as OpenStoryCampaign's own
    /// onLaunchBattle callback does when a real Story stage tile is tapped - the only way an
    /// EditMode test can put HandleMatchCompleted into its stage-scoped reward/unlock path
    /// without building and clicking through the full CampaignMapPresenter UI (which does not
    /// run in EditMode). currentActiveStage itself stays private.</summary>
    public void SetActiveStageForTests(CampaignStageData stage) => currentActiveStage = stage;

    /// <summary>Exposed for tests: the currently-active campaign stage, or null - so a test can
    /// confirm HandleReturnToCityRequested's own reset without a broader accessor.</summary>
    public CampaignStageData ActiveStageForTests => currentActiveStage;

    /// <summary>Exposed for tests: Start() never fires in EditMode, so this is the only way a
    /// test can subscribe HandleReturnToCityRequested to a real GameBootstrap and exercise the
    /// real return-to-city handoff (GameBootstrap.ReturnToCityForTests() -&gt;
    /// OnReturnToCityRequested -&gt; this). HandleReturnToCityRequested itself stays private;
    /// only this subscription step is exposed - same pattern as BindBattleControllerForTests.
    /// Stores the bound instance (rather than always reading the static GameBootstrap.Instance
    /// in OnDestroy) so unsubscription always targets the exact instance subscribed to, even if
    /// a later test run left a different GameBootstrap as the current Instance.</summary>
    public void BindGameBootstrapForTests(GameBootstrap bootstrap)
    {
        _boundGameBootstrap = bootstrap;
        if (_boundGameBootstrap != null)
        {
            _boundGameBootstrap.OnReturnToCityRequested += HandleReturnToCityRequested;
            _boundGameBootstrap.OnNextStageRequested += HandleNextStageRequested;
        }
    }

    /// <summary>The other half of the battle/metagame handoff: restores Home once
    /// GameBootstrap's "Return to City" has hidden the battle canvas. Visibility/HUD refresh
    /// only - reward and progression are already fully resolved by the time this ever fires
    /// (both guards run at match resolution, well before the player reaches this button), so
    /// this must never call ShowTutorialDialogue, touch profile data, or start a match.
    ///
    /// currentActiveStage is cleared here too - a local UI field, not profile data, so clearing
    /// it does not conflict with the rule above. Safe specifically because HandleMatchCompleted
    /// has already fully resolved and saved the just-finished match's reward/unlock by the time
    /// this fires; clearing it now only prevents a LATER, different battle entered without going
    /// back through Story from being mis-attributed to whichever stage was played previously.</summary>
    /// <summary>The result screen's Next Stage (GameBootstrap.OnNextStageRequested, payload = the stage just won): launches the following stage through
    /// TryLaunchNextCampaignStage. When that returns false (no next stage, locked, gated, no deck, no Stamina...) the Campaign map is restored through
    /// the very same path as Return to City, whose won-stage flags are still set here.</summary>
    private void HandleNextStageRequested(string stageId)
    {
        if (!TryLaunchNextCampaignStage(stageId))
            HandleReturnToCityRequested();
    }

    private void HandleReturnToCityRequested()
    {
        bool returnToCampaign = _returnToCampaignAfterBattle || currentActiveStage != null;
        string playedStageId = currentActiveStage != null ? currentActiveStage.stageId : CampaignMapPresenter.ReturnStageId;      // CR-568: the stage just played (read before the reset below)
        _returnToCampaignAfterBattle = false;
        currentActiveStage = null;
        CampaignMapPresenter.CleanupStaleMetagameCanvases();
        if (_returnToCircuitAfterBattle && !returnToCampaign)      // UX76: a finished Command Circuit battle returns to the Circuit, not Home
        {
            _returnToCircuitAfterBattle = false;
            ShowHomeFromScreen();
            OpenSoloCircuit();
            return;
        }
        _returnToCircuitAfterBattle = false;
        if (returnToCampaign)
        {
            _openers.Clear();
            if (homeCanvasObj != null) homeCanvasObj.SetActive(false);
            // CR-568 (locked by BS): after a battle the player returns to the stage just played, not to the chapter hub: its chapter map opens with that stage's popup (its cleared state, best stars and PLAY)
            if (!campaignOnboardingActive && !string.IsNullOrEmpty(playedStageId)) { OpenStoryCampaignMap(null, playedStageId); return; }
            OpenStoryCampaign();
            return;
        }
        ShowHomeFromScreen();      // CR-369: the MT-80 pair - Home active AND the Empire rebuilt (the cleanup above destroyed EmpireCanvas)

        // The first lesson ends at the real Stage 1-1 victory. Rewards, unlocks, Gate levels,
        // resources, and persistence remain owned by the normal Campaign handlers.
        if (campaignOnboardingActive && lastCompletedCampaignStageId == "1-1")
            campaignOnboardingActive = false;
    }

    private void OnDestroy()
    {
        if (EmpireBuildingDetailPresenter.FeatureRoute != null && EmpireBuildingDetailPresenter.FeatureRoute.Target == this)
            EmpireBuildingDetailPresenter.FeatureRoute = null;
        _tutorialHomeScope?.Dispose(); _tutorialCampaignScope?.Dispose();      // CR-515
        // Unsubscribe to prevent memory leaks
        if (_battleController != null)
        {
            DisarmCircuitBattle();      // CR-552: the Circuit handler was never unsubscribed here
            _battleController.OnMatchCompleted -= HandleMatchCompleted;
            _battleController = null;
        }

        if (_boundGameBootstrap != null)
        {
            _boundGameBootstrap.OnReturnToCityRequested -= HandleReturnToCityRequested;
            _boundGameBootstrap.OnNextStageRequested -= HandleNextStageRequested;
            _boundGameBootstrap = null;
        }
    }

    /// <summary>Chapter finale stage ids that grant one Ascension Permit on first clear (milestone, not weekly).</summary>
    public static readonly string[] ChapterFinalePermitStageIds =
    {
        "1-3", "2-21", "3-30", "4-30", "5-30", "6-30", "7-30", "8-30", "9-30", "10-30", "11-30", "12-30", "13-30", "14-30", "15-30", "16-30", "17-30", "18-30",
    };

    /// <summary>Chapter 1 finale — kept for existing call sites / tests.</summary>
    public const string FirstCampaignChapterClearStageId = "1-3";

    public static bool IsChapterFinalePermitStage(string stageId)
    {
        if (string.IsNullOrEmpty(stageId)) return false;
        for (int i = 0; i < ChapterFinalePermitStageIds.Length; i++)
        {
            if (ChapterFinalePermitStageIds[i] == stageId) return true;
        }

        return false;
    }

    /// <summary>
    /// Milestone permit on first clear of a chapter finale. Hoard-capped; never touches weekly ledger.
    /// When hoard is full, returns 0 with no queue (CC-locked silent loss — player still clears the stage).
    /// </summary>
    public static int TryGrantChapterFinalePermit(PlayerProfile profile, string stageId)
    {
        if (profile == null || !IsChapterFinalePermitStage(stageId)) return 0;
        return CollectionAscensionPermits.TryGrantMilestone(profile, 1);
    }

    /// <summary>Alias for <see cref="TryGrantChapterFinalePermit"/> (Ch1 1-3 and later finales).</summary>
    public static int TryGrantFirstChapterClearPermit(PlayerProfile profile, string stageId) =>
        TryGrantChapterFinalePermit(profile, stageId);

    /// <summary>
    /// Option C stopgap: claim this CC week’s Ascension Permits via ManualTrustedWeekKey.
    /// Idempotent for the same week key. Does not use device clock or DevTrustedWeekKeyPlaceholder.
    /// </summary>
    /// <returns>Permits granted (0 if already claimed / hoard full).</returns>
    public static int TryClaimManualWeeklyPermits(PlayerProfile profile, out string statusMessage)
    {
        statusMessage = StringTable.T("homepagepresenter.no_profile", "No profile.");
        if (profile == null) return 0;

        CollectionSchemaMigration.NormalizeCollectionFields(profile);

        string weekKey = null;
#if MOD_DEMO_DATA
        // MS-52 (D94): DEMO only: a local weekly claim keyed by the local ISO week (DEMO DATA; never an authority in a real build).
        weekKey = "demo-week-" + System.Globalization.ISOWeek.GetYear(System.DateTime.UtcNow) + "-"
            + System.Globalization.ISOWeek.GetWeekOfYear(System.DateTime.UtcNow).ToString("00");
#endif
        // MS-52 (D94, D2, D3): a REAL build has no local weekly grant. The server PermitWeekKey claim (EXPEDITION PERMIT screen) is the only source; until it is deployed
        // nothing is granted, and the device clock is never an authority. The retired ManualTrustedWeekKey is not used.
        if (weekKey == null)
        {
            statusMessage = StringTable.T("homepagepresenter.weekly_permits_are_not_available_yet", "Check back later.");
            return 0;
        }

        int granted = CollectionAscensionPermits.TryGrantWeekly(
            profile,
            CollectionSchemaRules.AscensionPermitsPerTrustedWeek,
            weekKey);

        if (granted > 0)
        {
            statusMessage =
                $"Granted {granted} Evolution Permit(s) this week " +
                $"(weekly rate {CollectionSchemaRules.AscensionPermitsPerTrustedWeek}). " +
                $"Balance {profile.ascensionPermitBalance}/{CollectionSchemaRules.AscensionPermitHoardCap}.";
            return granted;
        }

        if (profile.ascensionPermitBalance >= CollectionSchemaRules.AscensionPermitHoardCap)
        {
            statusMessage =
                $"Hoard full ({profile.ascensionPermitBalance}/{CollectionSchemaRules.AscensionPermitHoardCap}).";
            return 0;
        }

        statusMessage =
            $"Already claimed this week. Balance {profile.ascensionPermitBalance}/{CollectionSchemaRules.AscensionPermitHoardCap} " +
            $"(weekly rate {CollectionSchemaRules.AscensionPermitsPerTrustedWeek}).";
        return 0;
    }

    /// <summary>Exposed for EditMode: runs the Home weekly-claim helper and optional save.</summary>
    public static int ClaimManualWeeklyPermitsForTests(PlayerProfile profile, bool save, out string statusMessage)
    {
        int granted = TryClaimManualWeeklyPermits(profile, out statusMessage);
        if (granted > 0 && save)
            SaveManager.Save();
        return granted;
    }

    /// <summary>
    /// Chapter 1 progression contract (release feature): a stage victory grants that stage's
    /// configured reward exactly once, unlocks the immediately next stage (per
    /// CampaignMapPresenter.GetNextStageId - the sole order authority), and persists
    /// immediately. Replaying an already-cleared stage (Play Again, Reset Lineup, or simply
    /// re-launching it from Story) must never grant a second reward - enforced by
    /// claimedStageRewardIds, a per-stage-id set that grants that stage's gold/gems exactly once.
    /// The next-stage unlock is a separate, idempotent check that runs on every victory of this
    /// stage regardless of claim status (progression-repair fix, 2026-08-21): a save whose claim
    /// already happened through some earlier path without also recording the next unlock must
    /// still self-heal the next time the player wins this same stage, rather than staying stuck
    /// forever because the reward-grant branch below it never runs again.
    ///
    /// currentActiveStage == null (a battle entered without going through Story at all) grants
    /// no economy reward (0 Gold / 0 Gems). This keeps Campaign as the sole current Gold/Gems
    /// faucet (first clear only) while preserving the existing non-economy progression flow for
    /// ordinary normal matches (e.g. totalMatches/totalWins via GameBootstrap).
    /// </summary>
    private void HandleMatchCompleted(MatchResult result)
    {
        Debug.Log($"[Metagame] Match Ended. Victory: {result.IsVictory} | Ticks: {result.TicksTaken}");

        // The legacy offline tutorial battle must never grant rewards, unlock stages, or write a
        // save. The CR-1988 route is the sole flag-gated exception: it carries a route stage id
        // and intentionally enters the shared campaign first-clear path below.
        bool tutorialRouteMatch = false;
        if (GameBootstrap.Instance != null && GameBootstrap.Instance.IsTutorialMatch)
        {
            string routeStageId = GameBootstrap.Instance.TutorialRouteStageId;
            tutorialRouteMatch = ReleaseFlags.TutorialEncountersV2Enabled
                && MyriadOfDragons.Battle.TutorialRoute.IsRouteStage(routeStageId);
            if (!tutorialRouteMatch)
            {
                return;
            }

            // A route encounter bypasses the normal campaign launch, so adopt its real
            // CampaignStageData before the shared first-clear path below runs. This keeps
            // rewards, unlocks and result-stage attribution identical to a map-launched stage.
            currentActiveStage = CampaignMapPresenter.GetStageForTests(routeStageId);
        }

        PlayerProfile profile = SaveManager.SaveData;

        // Retention telemetry: Campaign win/loss (and first-clear reward claim) — emit before the
        // defeat early-return so losses are visible; normal (non-campaign) matches skip.
        if (currentActiveStage != null)
        {
            bool firstClear = result.IsVictory
                && profile != null
                && profile.claimedStageRewardIds != null
                && !profile.claimedStageRewardIds.Contains(currentActiveStage.stageId);
            EnsureTelemetryOutbox();
            CampaignMapPresenter.EmitCampaignMatchTelemetry(
                _telemetryOutbox, currentActiveStage.stageId, result.IsVictory, firstClear);
        }

        // Stage defeat grants and unlocks nothing (Chapter 1 progression contract #3) - already
        // true by construction below (only the IsVictory branch ever mutates the profile), made
        // explicit here so a reader does not have to infer it from an absent else-branch.
        if (!result.IsVictory) return;

        if (profile == null) return;

        if (currentActiveStage == null)
        {
            // No active campaign stage - this path intentionally mints no economy rewards.
            SaveManager.Save();
            RefreshTopHUD();
            Debug.Log("[Metagame] No economy reward for Victory (no active campaign stage).");
            return;
        }

        string stageId = currentActiveStage.stageId;
        if (campaignOnboardingActive)
            lastCompletedCampaignStageId = stageId;

        // Campaign match-context lifecycle contract, requirement 3: a Campaign victory clears
        // the active battle-CONFIGURATION context (GameBootstrap._pendingCampaignStage) as soon
        // as it resolves - fresh clear or already-claimed replay alike, since either way this
        // campaign-match session is now finished. A later "Play Again" from this same result
        // screen therefore falls through to the ordinary random-enemy path instead of refighting
        // this stage's boss again - retrying the identical configured deck (requirement 2) is a
        // DEFEAT-only behavior; StartNewMatch never reaches this method on a loss (see the
        // !result.IsVictory guard above), so this line never fires there. Deliberately does NOT
        // touch currentActiveStage itself - that field is reward-attribution state, still owned
        // exclusively by HandleReturnToCityRequested's own clear (see its comment), and clearing
        // it here would break the existing claimedStageRewardIds replay-dedup check just below.
        GameBootstrap.Instance?.SetPendingCampaignStageForNextMatch(null);

        // Progression-repair fix, 2026-08-21 (owner report: won 1-2, returned to City, Story
        // still showed 1-3 locked): the next-stage unlock must run on EVERY campaign victory of
        // this stage, not only a first clear. It used to live only below the claimedStageRewardIds
        // check, inside the never-replayed first-clear branch - so a save whose claim already
        // happened (an earlier session, before unlockedStageIds' "1-1"-only default landed, or any
        // other path that set claimedStageRewardIds without also recording the next unlock) could
        // win this same stage forever afterward and never repair the missing next-stage unlock, since
        // every later victory took the early-return branch below and skipped it entirely. Computing
        // and applying it here, before that branch, makes it idempotent and unconditional: it runs
        // whether this is a first clear or a replay, and is a no-op once the next stage is already
        // present - never a second reward, never a duplicate list entry.
        string nextStageId = CampaignMapPresenter.GetNextStageId(stageId);
        bool nextStageNewlyUnlocked = nextStageId != null && !profile.unlockedStageIds.Contains(nextStageId);
        if (nextStageNewlyUnlocked)
        {
            profile.unlockedStageIds.Add(nextStageId);
            AudioService.PlayStageClear();
        }

        if (profile.claimedStageRewardIds.Contains(stageId))
        {
            // Already claimed on an earlier clear - no duplicate reward or currency, but the
            // next-stage repair above must still be saved if it just changed anything.
            if (nextStageNewlyUnlocked)
            {
                // Stage-gated spells key off unlockedStageIds - a repair that just added the
                // next stage must grant newly-eligible ownership the same way a first-clear does.
                SpellOwnershipSync.SynchronizeEligibleSpellOwnership(profile);
                SaveManager.Save();
                Debug.Log($"[Metagame] Stage {stageId} already cleared - repaired missing unlock of Stage {nextStageId}.");
            }
            else
            {
                Debug.Log($"[Metagame] Stage {stageId} already cleared - no duplicate reward.");
            }
            RefreshTopHUD();
            return;
        }

        int permitsGranted = ApplyFirstClearRewards(profile, currentActiveStage);

        RefreshTopHUD();
        if (FirstClearRewardLogStageIds.Add(stageId))
            Debug.Log($"[Metagame] Awarded {currentActiveStage.goldReward} Gold & {currentActiveStage.gemReward} Gems " +
                      $"for first clear of Stage {stageId}!" +
                      (permitsGranted > 0 ? $" Granted {permitsGranted} Evolution Permit." : string.Empty) +
                      (nextStageId != null ? " " + StringTable.F("homepagepresenter.unlocked_stage", "Unlocked Stage {0}.", nextStageId) : " " + StringTable.T("homepagepresenter.chapter_1_complete", "Chapter 1 complete.")));

        // Chapter 1 post-victory story bridge: first clear only (replays already returned above).
        // Rewards/unlocks are already persisted - story is presentation on top of that contract,
        // never a gate. Missing sequence is a silent no-op so stages without copy still clear.
        TryPlayCampaignPostVictoryStory(stageId);
    }

    /// <summary>The real first-clear reward mutation sequence - extracted from
    /// HandleMatchCompleted (CC 2026-08-27, after SpellBookProductionReachabilityTests.cs caught
    /// a hand-mirrored test copy silently drifting from production and staying green while the
    /// real call site was dead) so this is the ONE place either production or a test can drive it
    /// from. HandleMatchCompleted cannot be called directly from EditMode (private, needs live
    /// UI - see its own MonoBehaviour-only concerns), but this method has none of that: plain
    /// PlayerProfile mutation, no scene/canvas dependency, callable and assertable directly. A
    /// test asserting against this method is asserting against what production actually runs, not
    /// a copy of it - CLAUDE.md's "real logic in plain testable methods" rule applied to reward
    /// grants, not just battle math. Returns permits granted, for the caller's own log line.</summary>
    public static int ApplyFirstClearRewards(PlayerProfile profile, CampaignStageData stage)
    {
        string stageId = stage.stageId;
        profile.gold += stage.goldReward;
        profile.gems += stage.gemReward;
        // Approved early-Campaign Construction Materials income (0 for every stage that does not
        // set it - see CampaignStageData.materialsReward's own comment); same Math.Max(0, ...) guard
        // every other Materials source in this codebase already uses (ShopLoyaltyService,
        // DailyLoginQuestsService).
        if (stage.materialsReward > 0)
            profile.constructionMaterials = MyriadOfDragons.Empire.BuildingEffects.Granted(profile, stage.materialsReward);      // CR-1772: Storage cap (flag building_ladders_v2)
        profile.claimedStageRewardIds.Add(stageId);
        MyriadOfDragons.Season.BattlePassSeason.AwardFirstClearXp(profile);      // CR-573: 100 Season XP for a stage's first clear, at most 22 a season (device-only counter)
        int permitsGranted = TryGrantChapterFinalePermit(profile, stageId);

        // Idempotent: the cleared stage must already have been unlocked to have been launchable,
        // but this keeps unlockedStageIds authoritative even for a hand-edited or pre-migration
        // save that reached this point without it.
        if (!profile.unlockedStageIds.Contains(stageId))
        {
            profile.unlockedStageIds.Add(stageId);
        }

        // Spell-Book Acquisition + Ownership Sync: stage first-clear is a required call site
        // (same service as Avatar level-up). Must run after unlockedStageIds mutations above
        // (this stage + next) so stage-gated spells (e.g. Cinder Lash at 1-2) land in
        // ownedSpellIds immediately - RecordMatchResult's level-up sync may already have
        // fired with the pre-unlock stage list.
        SpellOwnershipSync.SynchronizeEligibleSpellOwnership(profile);

        // Chapter-finale spell book. Must run AFTER the unlockedStageIds mutations above and
        // BEFORE SaveManager.Save() below, so the grant lands in the same persisted write as the
        // rest of the first-clear reward. persist:false because the Save() below covers it -
        // passing true would write the profile twice on every finale clear.
        SpellBookGrant.TryGrant(profile, stageId, persist: false);

        // Saved immediately after the first-clear reward/unlock mutation (Chapter 1 progression
        // contract #7) - not deferred to OnDestroy, OpenDeckBuilder's own save-on-close, or any
        // later action, so the result survives even if the player quits before doing anything
        // else.
        SaveManager.Save();
        return permitsGranted;
    }

    /// <summary>Resolves "&lt;stageId&gt;_post" from StoryDatabase the same way Campaign launch
    /// resolves "&lt;stageId&gt;_pre". Exposed for EditMode contract tests.</summary>
    public static string GetCampaignPostVictoryStoryKey(string stageId) => $"{stageId}_post";

    private static void TryPlayCampaignPostVictoryStory(string stageId)
    {
        if (string.IsNullOrEmpty(stageId)) return;
        StorySequence seq = StoryDatabase.GetSequence(GetCampaignPostVictoryStoryKey(stageId));
        if (seq == null) return;
        StoryOverlayPresenter.PlaySequence(seq, onCompleted: null);
    }

    // The owner-approved Home art (02_home.png = UI/RevampV2Approved/Home/home_v2, hash 1E8174118F...) is the backdrop. Its baked mock numbers, name,
    // count badges, Events caption/timer, tile row and rail labels are covered by HomeArtBoundLayout covers and opaque runtime plates/tiles, so no
    // baked text collides with a runtime control. (Replaces the unapproved UI/Beta113 Home shell bound by e9ae406f.)
    private const string HomeBackdropResource = HomeArtBoundLayout.ArtResource;

    private void BuildHomePageUI()
    {
        MyriadOfDragons.Diagnostics.RuntimeBreadcrumb.Mark("HomePagePresenter.BuildHomePageUI");
        // MS-CC11-043: BuildHomePageUI never tore down a prior homeCanvasObj before building a new
        // one - it only overwrote the field reference, leaving the OLD "HomePageCanvas" (with its
        // own, identically-named HomeRail_* controls) alive, active and still raycastable as an
        // orphaned sibling. Confirmed via a real PlayMode EventSystem.RaycastAll tap test: a real
        // tap at HomeRail_Alliance's own screen position hit a DIFFERENT GameObject also named
        // "HomeRail_Alliance" (reference-inequal, name-equal) - exactly the "control is visible but
        // does not respond" symptom the supplied build screenshots showed. Destroying any existing
        // canvas first makes every rebuild idempotent, the same guard every other metagame
        // presenter's own Open___ method already applies via CleanupStaleMetagameCanvases.
        if (homeCanvasObj != null)
        {
            if (Application.isPlaying)
            {
                // Destroy() lands at the end of the frame: deactivate NOW so the old canvas's
                // raycastable controls cannot be hit even for the remainder of this same frame -
                // same fix already applied to every other presenter's own outgoing-canvas teardown.
                homeCanvasObj.SetActive(false);
                TransientUiDestroy.Now(homeCanvasObj);
            }
            else TransientUiDestroy.Now(homeCanvasObj);
            homeCanvasObj = null;
        }
        GameObject orphanHomeCanvas = GameObject.Find("HomePageCanvas");
        if (orphanHomeCanvas != null)
        {
            orphanHomeCanvas.SetActive(false);
            if (Application.isPlaying) Destroy(orphanHomeCanvas);
            else DestroyImmediate(orphanHomeCanvas);
        }

        // Home is bound to the owner-approved Home artwork (see HomeArtBoundLayout): the artwork draws the whole scene, HUD, rail and
        // tile row; this method adds only live text over covered mock values and transparent raycast hit areas over each control.
        Canvas canvas = UISharedFoundation.CreateScreenCanvas("HomePageCanvas", new Vector2(1920, 1080));
        homeCanvasObj = canvas.gameObject;
        homeCanvasObj.transform.SetParent(transform, false);
        EmpireBuildingDetailPresenter.FeatureRoute = RouteBuildingFeature;

        // The approved Home artwork is the whole backdrop (HUD, rail, Events badge, scene). Nothing baked is left uncovered where a runtime control
        // replaces it: covers over the mock values, opaque rail plates and opaque tiles over the baked tile row.
        Image backgroundImage = UISharedFoundation.CreateFullscreenBackground(homeCanvasObj.transform, HomeBackdropResource, new Color(0.05f, 0.06f, 0.08f));
        backgroundImage.raycastTarget = false;
        backgroundImage.preserveAspect = false;
        HomeAmbientLayer.AddTo(homeCanvasObj.transform);

        // Semantic regions - authoritative parents for Home geometry (LOCKED 2026-08-25).
        HomeSemanticRegions.EnsureAll(homeCanvasObj.transform);
        Transform topHud = HomeRegion(HomeSemanticRegions.TopHud);
        Transform actionRail = HomeRegion(HomeSemanticRegions.ActionRail);
        Transform contentPanel = HomeRegion(HomeSemanticRegions.ContentPanel);

        PlayerProfile hudDefaults = new PlayerProfile();
        PlayerProfile profile = SaveManager.SaveData;
        string pName = MetagameShellProfileBinding.DisplayNameFor(profile != null ? profile.playerName : hudDefaults.playerName); // "Sovereign" shows as "Commander"
        int avatarLevel = 1;
        if (profile != null)
        {
            profile.ApplyDataToEmpire();
            avatarLevel = Mathf.Max(1, profile.avatarLevel);
        }
        PlayerProfile live = profile ?? hudDefaults;

        // 1) covers over every baked mock value, then 2) live text on top of them.
        HomeArtBoundLayout.AddCovers(topHud);
#if MOD_DEMO_DATA
        if (MyriadOfDragons.Metagame.ReviewBuild.IsOn)
        {   // CR-189: the one small REVIEW BUILD tag (Home and Landing only)
            var tagGo = new GameObject("ReviewBuildTag", typeof(RectTransform), typeof(UnityEngine.UI.Text)); tagGo.transform.SetParent(topHud, false);
            var tagT = tagGo.GetComponent<UnityEngine.UI.Text>(); tagT.font = MyriadOfDragons.UI.BodyFont.Regular(); tagT.text = MyriadOfDragons.Metagame.ReviewBuild.Tag; tagT.fontSize = 18; tagT.fontStyle = FontStyle.Bold; tagT.alignment = TextAnchor.MiddleCenter; tagT.color = new Color(1f, 0.82f, 0.3f, 0.75f); tagT.raycastTarget = false;
            var tagR = tagGo.GetComponent<RectTransform>(); tagR.anchorMin = tagR.anchorMax = new Vector2(0.5f, 1f); tagR.pivot = new Vector2(0.5f, 1f); tagR.anchoredPosition = new Vector2(0f, -4f); tagR.sizeDelta = new Vector2(260f, 24f);
        }
#endif
        HomeArtBoundLayout.AddIdentityPatches(topHud);
        _eventsTimerText = HomeArtBoundLayout.AddEventsTimerPlate(topHud); // plate over the baked mock timer; digits only when a banner source reports an active event
        Color cream = HexColor("#F2E5C9");
        Text playerNameText = HomeArtBoundLayout.AddText(topHud, "PlayerName", HomeArtBoundLayout.NameText, pName, TextAnchor.MiddleLeft, cream, 32); // Cinzel small caps run narrower than the old sans: 32 matches the approved name width
        avatarIdentityText = HomeArtBoundLayout.AddText(topHud, "PlayerLevelRole", HomeArtBoundLayout.HouseText, $"Avatar L{avatarLevel}", TextAnchor.MiddleLeft, HexColor("#7FC79A"), 24, false); // Cinzel small caps: 24 matches the approved house line width
        HomeArtBoundLayout.AddText(topHud, "PlayerLevel", HomeArtBoundLayout.LevelText, $"{avatarLevel}", TextAnchor.MiddleCenter, cream, 34);
        goldHudText = HomeArtBoundLayout.AddText(topHud, "HudValue_Gold", HomeArtBoundLayout.GoldText, FormatHudValue(live.gold), TextAnchor.MiddleLeft, cream, 30);
        gemsHudText = HomeArtBoundLayout.AddText(topHud, "HudValue_Gems", HomeArtBoundLayout.GemsText, FormatHudValue(MyriadOfDragons.Purchasing.WalletServices.DisplayedWith(live.gems)), TextAnchor.MiddleLeft, cream, 30);
        energyHudText = HomeArtBoundLayout.AddText(topHud, "HudValue_Stamina", HomeArtBoundLayout.StaminaText, $"{live.stamina}/{live.maxStamina}", TextAnchor.MiddleLeft, cream, 30);
        // The 4th pill shows Materials (owner decision 2026-10-06 item 5); Event Medals no longer draw on Home (the field and its logic are untouched).
        materialsHudText = HomeArtBoundLayout.AddText(topHud, "HudValue_Materials", HomeArtBoundLayout.MaterialsText, WalletFormat.Number(live.constructionMaterials), TextAnchor.MiddleLeft, cream, 30);
        HomeArtBoundLayout.FitValueToSlot(materialsHudText, HomeArtBoundLayout.MaterialsText, HomeArtBoundLayout.HudValueFontSize, HomeArtBoundLayout.HudValueFontFloor);
        HomeArtBoundLayout.FitValueToSlot(goldHudText, HomeArtBoundLayout.GoldText, HomeArtBoundLayout.HudValueFontSize, HomeArtBoundLayout.HudValueFontFloor);
        HomeArtBoundLayout.FitValueToSlot(gemsHudText, HomeArtBoundLayout.GemsText, HomeArtBoundLayout.HudValueFontSize, HomeArtBoundLayout.HudValueFontFloor);
        HomeArtBoundLayout.FitValueToSlot(energyHudText, HomeArtBoundLayout.StaminaText, HomeArtBoundLayout.HudValueFontSize, HomeArtBoundLayout.HudValueFontFloor);
        playerNameText.font = HomeArtBoundLayout.CinzelBold();   // Cinzel (D29): the name in the approved art is serif small caps
        playerNameText.fontStyle = FontStyle.Normal;
        avatarIdentityText.font = HomeArtBoundLayout.CinzelRegular();
        playerNameText.raycastTarget = false;

        // 3) hit areas: transparent, raycastable, one per artwork control (the artwork and covers never take input).
        HomeArtBoundLayout.AddHit(topHud, HomeArtBoundLayout.Identity, () => OpenAvatar());
        // MS-27: Gold and Gems open the Shop on PACKS; the Stamina pill and the "+" open it on STAMINA REFILLS.
        HomeArtBoundLayout.AddHit(topHud, HomeArtBoundLayout.HudGold, () => OpenShop(false));
        HomeArtBoundLayout.AddHit(topHud, HomeArtBoundLayout.HudGems, () => OpenShop(false));
        HomeArtBoundLayout.AddHit(topHud, HomeArtBoundLayout.HudStamina, () => OpenShop(true));
        // Materials are displayed only: the 4th pill has no hit region and no route (Shop does not sell them).
        // MS-60: the "+" beside the currency pills is removed; the Shop is reached from the left rail only.
        HomeArtBoundLayout.AddHit(topHud, HomeArtBoundLayout.Events, () => OpenQuestsEventsHub(1)); // the Events badge opens the EVENTS tab
        // The Events badge and its baked "EVENTS" caption stay as the approved art; only the baked fake timer and count badge are covered.
        BuildHomeBanner(topHud);

        // Left rail (owner decision 2026-10-06 item 3): QUESTS, WORLD MAP, GUILD, SHOP. The Profile and Inbox items are gone: the avatar opens Profile
        // and Mail lives in the Social drawer. WORLD MAP keeps its existing unavailable / discovery-only states.
        // Home Kit V7: the clean strip covers the baked rail (top 700 px only: the baked menu button stays), then icon + runtime label per item.
        HomeArtBoundLayout.AddRailStrip(actionRail);
        HomeArtBoundLayout.AddRailPlate(actionRail, HomeArtBoundLayout.Quests, StringTable.T("homepagepresenter.quests", "QUESTS"), 0); // D61: the rail label stays QUESTS (owner Home decision 3)
        if (MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Guild) || MyriadOfDragons.Metagame.ReleaseFlags.BetaUnlockAllEnabled) HomeArtBoundLayout.AddRailPlate(actionRail, HomeArtBoundLayout.Guild, StringTable.T("homepagepresenter.guild", "GUILD"), 2);
        if (MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.WorldMap)) HomeArtBoundLayout.AddRailPlate(actionRail, HomeArtBoundLayout.WorldMap, StringTable.T("homepagepresenter.world_map", "WORLD MAP"), 1);      // WORLDMAP: the closed beta has the World Map again
        HomeArtBoundLayout.AddRailPlate(actionRail, HomeArtBoundLayout.Shop, StringTable.T("homepagepresenter.shop", "SHOP"), 3);
        _railChatDot = ChatRailVisible ? HomeArtBoundLayout.AddRailChatPlate(actionRail, HomeArtBoundLayout.Chat, StringTable.T("homepagepresenter.chat", "CHAT")) : null;      // MT-61: CHAT under SHOP, with an unread dot
        _railBadges[0] = HomeArtBoundLayout.AddRailBadge(actionRail, 0); // DEAD-3: only the QUESTS rail item has a real count source
        RefreshRailBadges();
        HomeArtBoundLayout.AddHit(actionRail, HomeArtBoundLayout.Quests, () => OpenQuestsEventsHub(0)); // the Quests rail button opens the QUESTS tab
        if (MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Guild) || MyriadOfDragons.Metagame.ReleaseFlags.BetaUnlockAllEnabled) HomeArtBoundLayout.AddHit(actionRail, HomeArtBoundLayout.Guild, OpenGuildHallEntry);
        HomeArtBoundLayout.AddHit(actionRail, HomeArtBoundLayout.Shop, OpenShop);
        if (MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.WorldMap)) HomeArtBoundLayout.AddHit(actionRail, HomeArtBoundLayout.WorldMap, OpenWorldMapFromHome);      // WORLDMAP: the Empire Home's WORLD MAP rail entry invokes this route
        if (ChatRailVisible) HomeArtBoundLayout.AddHit(actionRail, HomeArtBoundLayout.Chat, () => OpenSocialDrawer(SocialDrawerTab.Chat));      // MT-61: the existing Chat entry (the Social drawer's Chat tab)
        // MS-37 (D60): MENU opens Settings directly (Back returns Home). Friends and Mail live in the Social drawer tabs.
        HomeArtBoundLayout.AddHit(actionRail, HomeArtBoundLayout.Menu, OpenSettings);
        {
            // CR-209: the Empire HUD's SPELLS slot opens the Spell Library through this route (a zero-size hidden button: not tappable, not in the layout, only EmpireHomeRoutes.Invoke reaches it)
            var spellsRoute = new GameObject("HomeRail_Spells", typeof(RectTransform), typeof(Button));
            spellsRoute.transform.SetParent(actionRail, false);
            var spellsGraphic = spellsRoute.AddComponent<Image>(); spellsGraphic.color = Color.clear; spellsGraphic.raycastTarget = false;
            Button spellsButton = spellsRoute.GetComponent<Button>(); spellsButton.targetGraphic = spellsGraphic; spellsButton.interactable = false;      // route only: onClick.Invoke still reaches it, a player tap never does
            spellsButton.onClick.AddListener(() => OpenSpellLoadoutPicker());
        }

        // Current Home: four runtime pillars (Campaign/Story, Empire, Guild, World Map) plus three compact secondary actions
        // (Shop, Collection, Social) so every supported route stays reachable. The legacy STORY/CARDS/SHOP/BATTLE row, the
        // floating HOME/SHOP bars and the oversized Chat panel are retired.
        BuildPrimaryPillarRail(contentPanel);
        BuildChatBar(contentPanel);

        if (SaveManager.SaveData != null)
            PlayerSettingsService.ApplyFromProfile(SaveManager.SaveData);

        TryAutoClaimWeeklyPermitsOnHomeOpen();

        // QA (owner 2026-11-08, build screenshot 70): the old 2D tile Home (STORY / CARDS / EMPIRE / VANGUARD tiles, chat bar, baked HUD) is RETIRED as a screen. This canvas is only the route host
        // that EmpireHomeRoutes / the Empire HUD invoke by button name, so its Canvas component is switched OFF: nothing of it can ever draw or take a tap, whatever any CanvasGroup / SetActive
        // restore path does (EmpireHomeBoot's failed-takeover restore, ShowHomeCanvas, PresentationTransitionRunner). The GameObject stays active, so every hidden route button still invokes.
        canvas.enabled = false;
    }

    /// <summary>CC12-UIUX-METAGAME-HANDOFF-047: exact 1920x1080 rects from the handoff, adapted to
    /// the confirmed four pillars (Campaign/Story, Empire, Guild, World Map - owner decision kept
    /// these over the handoff's own Collection/Shop substitution; Shop stays the secondary action
    /// built in BuildExplicitHomeAction). The handoff's row-1-of-three plus row-2-left shape is
    /// preserved verbatim, just relabeled: Campaign/Empire/Guild occupy its three row-1 tiles,
    /// World Map takes its row-2 Empire tile. Rects are placed directly in 1920x1080 canvas space
    /// (not HomeArtBoundLayout.Place's 1672x941 art-source space, since the handoff's numbers are
    /// already in reference-canvas pixels).
    ///
    /// Also fixes a real, pre-existing mis-wiring found while rewriting this: "WORLD MAP" was
    /// calling OpenStoryCampaign (the same action already bound to "CAMPAIGN / STORY"), not any
    /// World Map destination - tapping it opened Campaign instead. Now opens Empire then its own
    /// real World Map entry (EmpirePresenter.OpenCc10FrontierOnWorldMapForTests), the same real
    /// production path Empire's own Chip_WorldMap already uses.</summary>
    private void BuildPrimaryPillarRail(Transform parent)
    {
        GameObject container = new GameObject(HomePrimaryLayout.Container, typeof(RectTransform));
        container.transform.SetParent(parent, false);
        HomeHudShine shine = HomeHudShine.Attach(container.transform);
        RectTransform cr = container.GetComponent<RectTransform>();
        cr.anchorMin = Vector2.zero; cr.anchorMax = Vector2.one; cr.offsetMin = Vector2.zero; cr.offsetMax = Vector2.zero;

        // Tiles, left to right (owner decision 2026-10-06 item 2): STORY (Campaign), CARDS (Collection; Deck Builder stays inside it), EMPIRE,
        // ACTIVITIES (the new hub). EMPIRE and ACTIVITIES use the approved Home Kit V7 LabelClear tiles with runtime label and arrow.
        UnityEngine.Events.UnityAction[] actions = { OpenCampaignFromHome, OpenCollection, () => OpenEmpire(), OpenActivitiesHub };
        string[] icons = { null, null, "UI/Home3DV1/pieces/Tile_Hero_Empire", "UI/RevampV2Approved/Home/Home_Activities_Tile_LabelClear_402x372" }; // STORY/CARDS keep their baked art; EMPIRE/ACTIVITIES are the V7 tiles
        for (int i = 0; i < HomePrimaryLayout.PillarNames.Length; i++)
        {
            Rect r = HomePrimaryLayout.PillarRects[i];
            // Tiles 0-1 (STORY, CARDS) keep their baked art and label; tiles 2-3 (EMPIRE replaces the baked SHOP, ACTIVITIES replaces the baked BATTLE)
            // are the V7 tile art over the baked tile (see BuildPillarTile).
            GameObject tile = BuildPillarTile(container.transform, HomePrimaryLayout.PillarNames[i], HomePrimaryLayout.PillarLabels[i], r.x, r.y, r.width, r.height, actions[i], icons[i], coverBaked: i >= 2);
            shine.Register(tile.GetComponent<RectTransform>());
            if (i == 0) BindFirstSessionStory(tile.GetComponent<RectTransform>());      // CR-515: the STORY tile is the first-session tutorial's first control
        }
        MyriadOfDragons.UI.GuidedTutorial.FirstSessionTutorial.EnsureStarted();      // CR-515: a fresh profile that has not won Stage 1-1 gets the guided route (once; it never runs again after a win, a finish or a skip)
    }

    // CR-515: the first-session tutorial's anchors of Home (the STORY tile) and of the Campaign map (the Stage 1-1 node); each scope unregisters its anchors when its screen is rebuilt or destroyed
    private MyriadOfDragons.UI.GuidedTutorial.TutorialAnchorScope _tutorialHomeScope, _tutorialCampaignScope;

    private void BindFirstSessionStory(RectTransform storyTile)
    {
        _tutorialHomeScope?.Dispose();
        _tutorialHomeScope = MyriadOfDragons.UI.GuidedTutorial.TutorialAdapters.BindEmpireFirstSession(storyTile, null);
    }

    private void BindFirstSessionCampaign(CampaignMapPresenter campaign)
    {
        _tutorialCampaignScope?.Dispose();
        _tutorialCampaignScope = campaign != null && campaign.CanvasObjectForTests != null
            ? MyriadOfDragons.UI.GuidedTutorial.TutorialAdapters.BindCampaign(campaign.CanvasObjectForTests.transform) : null;
    }

    /// <summary>Real production World Map entry from Home: opens Empire (same as the EMPIRE
    /// pillar) then immediately selects its own real World Map section - the same
    /// OpenCc10FrontierOnWorldMapForTests seam Empire's own Chip_WorldMap chip already calls.
    /// No parallel/duplicate World Map construction.</summary>
    public void OpenWorldMap() => OpenWorldMapFromHome();

    private void OpenWorldMapFromHome()
    {
        if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled && !MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled) return;
        OpenEmpire();
        EmpirePresenter empire = gameObject.GetComponent<EmpirePresenter>();
        // Back from a World Map opened on Home returns to Home (the previous screen), not to the Empire shell beneath it.
        empire?.OpenWorldMapReturningTo(() =>
        {
            ShowHomeCanvas();
            SaveManager.Save();
            RefreshTopHUD();
            // Remove only the Empire shell; the component survives so a World Map -> Campaign/Guild hop that follows
            // this Back can still rebuild Empire and return to the World Map instead of calling a destroyed presenter.
            empire.TeardownUI();
        });
    }

    private static void PlaceCanvasPx(RectTransform rect, float x, float y, float w, float h)
    {
        rect.anchorMin = new Vector2(x / 1920f, 1f - (y + h) / 1080f);
        rect.anchorMax = new Vector2((x + w) / 1920f, 1f - y / 1080f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    /// <summary>CC12-MS-ICON-MAPPING-096: iconResourcePath is optional (null for Guild/World Map,
    /// which have no approved icon asset - stays text-only, per "do not substitute missing art").
    /// When supplied and it actually loads, the icon sits above the label as a non-raycast visual
    /// only; the button's own hit rect and raycast ownership are unchanged either way.</summary>
    private GameObject BuildPillarTile(Transform parent, string name, string label, float x, float y, float w, float h,
        UnityEngine.Events.UnityAction action, string iconResourcePath, bool coverBaked = true)
    {
        GameObject buttonObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObj.transform.SetParent(parent, false);
        PlaceCanvasPx(buttonObj.GetComponent<RectTransform>(), x, y, w, h);
        Image image = buttonObj.GetComponent<Image>();
        // coverBaked: the tile REPLACES a baked tile, so it is an opaque placeholder plate with a runtime label. Otherwise the approved baked tile art
        // and label already match the route (STORY, CARDS) and stay visible: only a transparent hit region sits over them.
        image.color = new Color(1f, 1f, 1f, 0.004f);
        image.raycastTarget = true;
        Button button = buttonObj.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(action);
        if (!coverBaked) return buttonObj;

        // Home Kit V7 (owner-authorised 2026-10-08): iconResourcePath is the approved LabelClear tile art (its own frame and medallion rings), scaled to the tile
        // rect and drawn under the runtime label and arrow, exactly like the baked STORY / CARDS tiles. If it cannot load, the approved bronze frame stands in.
        Sprite tileSprite = string.IsNullOrEmpty(iconResourcePath) ? null : Resources.Load<Sprite>(iconResourcePath);
        GameObject artObj = new GameObject("TileArt", typeof(RectTransform), typeof(Image));
        artObj.transform.SetParent(buttonObj.transform, false);
        UISharedFoundation.StretchFull(artObj.GetComponent<RectTransform>());
        Image artImg = artObj.GetComponent<Image>();
        artImg.raycastTarget = false;
        if (tileSprite != null)
        {
            artImg.sprite = tileSprite;
            artImg.preserveAspect = false;
            artImg.color = Color.white;
        }
        else HomeArtBoundLayout.ApplyBronzeFrame(artImg);

        // Cinzel Bold like the baked STORY / CARDS labels' small caps (mixed case: Cinzel draws the lowercase as small capitals).
        Text label2 = UISharedFoundation.CreateText(buttonObj.transform, "Label", HomeArtBoundLayout.TitleCase(label),
            UITextRole.Body, TextAnchor.MiddleLeft, HexColor("#F2E5C9"), true,
             new Vector2(390f, 220f));
        label2.font = HomeArtBoundLayout.CinzelBold();
        label2.alignment = TextAnchor.MiddleCenter;
        label2.fontSize = 18;
        label2.resizeTextForBestFit = false;
        label2.resizeTextMinSize = 18;
        label2.resizeTextMaxSize = 30;
        label2.fontStyle = FontStyle.Normal;
        label2.horizontalOverflow = HorizontalWrapMode.Wrap;
        label2.verticalOverflow = VerticalWrapMode.Truncate;
        label2.resizeTextForBestFit = true;
        label2.resizeTextMinSize = 14;
        label2.raycastTarget = false;
        UISharedFoundation.ApplyTextShadow(label2);
        RectTransform lr2 = label2.rectTransform;
        // Normalised in the tile (not absolute px) so it stays on the baked arrow's row at any window aspect: x 16-300 of 400, y 289-349 of 370.
         lr2.anchorMin = new Vector2(2f / 400f, 1f - 390f / 370f);
         lr2.anchorMax = new Vector2(398f / 400f, 1f - 170f / 370f);
        lr2.offsetMin = Vector2.zero;
        lr2.offsetMax = Vector2.zero;
        // No runtime arrow: the LabelClear tile art already bakes its own arrow ring (tile art px ~349,324).
        return buttonObj;
    }

    /// <summary>HUD values: exact below 10,000, otherwise K/M with one decimal (the artwork's own "128.4K" style).</summary>
    public static string FormatHudValue(int v) => WalletFormat.Number(v);

    private Transform HomeRegion(string regionName) =>
        HomeSemanticRegions.Ensure(homeCanvasObj.transform, regionName);

    /// <summary>Silent auto-claim on Home open. The manual Permit entry is the PERMIT tab of the Quests/Events hub
    /// (OpenPermitClaimEntry); Home shows no permit card.</summary>
    private void TryAutoClaimWeeklyPermitsOnHomeOpen()
    {
        PlayerProfile profile = SaveManager.SaveData;
        if (profile == null) return;

        int granted = TryClaimManualWeeklyPermits(profile, out string status);
        if (granted > 0)
            SaveManager.Save();
    }

    // UIUX geometry handoff s.4: identity plate (24,18,680,82); runtime name/level lane x 114..674 inside it.
    public const int IdentityPlateLeftPx = 24, IdentityPlateTopPx = 18, IdentityPlateRightPx = 704, IdentityPlateBottomPx = 100;
    public const float IdentityLaneLeftNorm = (114f - 24f) / 680f;
    public const float IdentityLaneRightNorm = (674f - 24f) / 680f;
    public const string IdentityMaskName = "IdentityMask";
    public const string ResourceBackingName = "ResourceRowBacking";
    public const int IdentityMaskLeftPx = 222;
    public const int IdentityMaskBottomPx = 112;

    private void RouteBuildingFeature(string key)
    {
        switch (key)
        {
            case "Deck": OpenDeckBuilder(); break;
            case "Campaign": OpenCampaignFromHome(); break;
            case "Evolve": OpenCollectionWithStateFilter(CollectionPresenter.StateFilter.CanEvolve); break;
            case "Skills": OpenCollection(); break;
            case "Guild": OpenGuildHallEntry(); break;
        }
    }

    private void OpenCollectionWithStateFilter(CollectionPresenter.StateFilter filter)
    {
        OpenCollection();
        CollectionPresenter collection = gameObject.GetComponent<CollectionPresenter>();
        if (collection != null) collection.SetStateFilterForTests(filter);
    }

    /// <summary>The Campaign world object: a player whose onboarding is incomplete (no match played) is taken through the
    /// approved opening Story into the Campaign onboarding - the entry the retired WELCOME card used to offer - and everyone
    /// else opens the Campaign map directly.</summary>
    private void OpenCampaignFromHome()
    {
        if (IsOnboardingIncomplete()) OnStartTutorialClicked();
        else OpenStoryCampaign();
    }

    /// <summary>Exposed for tests: the Campaign world object's own onClick target.</summary>
    public void OpenCampaignFromHomeForTests() => OpenCampaignFromHome();

    private void CreateDestinationButton(Transform parent, string label, float leftPx, float topPx, float rightPx, float bottomPx,
        UnityEngine.Events.UnityAction action)
    {
        GameObject btnObj = new GameObject($"Dest_{label}", typeof(RectTransform), typeof(Image), typeof(Button));
        btnObj.transform.SetParent(parent, false);
        SetScreenRectFromTopLeftPixels(btnObj.GetComponent<RectTransform>(), leftPx, topPx, rightPx, bottomPx);
        Image img = btnObj.GetComponent<Image>();
        Button btn = btnObj.GetComponent<Button>();
        HomeV3UiLibrary.ApplyNeutralActionButton(btn, img, new Color(0.11f, 0.14f, 0.19f, 0.9f));
        btn.onClick.AddListener(action);
        // Shared by DestinationBar, both tab hubs, and the Social drawer's tab strip (see the
        // label-box comment below) - one wiring point covers all of them.
        btnObj.AddComponent<InteractionStateController>().Tier = UIDesignTokens.FrameTier.Tier2Section;

        // Label box scales with the REAL button width (was a hardcoded 160px regardless of the
        // caller's actual button size) - at the T2Utility (28px) type floor, a fixed 160px box
        // wrapped longer labels like "COLLECTION" mid-word inside buttons that were actually
        // ~370px wide. 24px side padding, floor of 100px for the narrowest callers.
        float labelWidth = Mathf.Max(100f, (rightPx - leftPx) - 24f);
        Text text = UISharedFoundation.CreateText(btnObj.transform, "Label", label, UITextRole.Body,
            TextAnchor.MiddleCenter, HexColor("#F2E5C9"), true, new Vector2(labelWidth, 36f));
        // Interactive-label hard floor (>=28px, not just the 22px absolute floor - these are
        // Button labels): shared by DestinationBar, both tab hubs, and the Social drawer's tab
        // strip - all of them build their buttons through this one method.
        UIDesignTokens.Apply(text, UIDesignTokens.TypeTier.T2Utility);
        text.fontStyle = FontStyle.Bold;
        text.raycastTarget = false;
    }

    /// <summary>The "HOME" destination is this same screen - refreshes the live feed/HUD rather
    /// than opening anything, matching HomePage's own "no Back button, it is the root" rule
    /// (register: navigation dead-end audit).</summary>
    private void RefreshHomeFeed()
    {
        RefreshTopHUD();
        ShowHomeCanvas();
    }

    private static void SetLocalNormalisedRect(RectTransform rect, float left, float bottom, float right, float top)
    {
        rect.anchorMin = new Vector2(left, bottom);
        rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    /// <summary>
    /// Sets a screen-level RectTransform using HomeV3 spec pixels from the top-left origin.
    /// This conversion is only for root-level screen elements, never for local child layout.
    /// </summary>
    private static void SetScreenRectFromTopLeftPixels(RectTransform rect, float left, float top, float right, float bottom)
    {
        rect.anchorMin = new Vector2(left / 1920f, 1f - bottom / 1080f);
        rect.anchorMax = new Vector2(right / 1920f, 1f - top / 1080f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    /// <summary>Parent-local top-left pixels → anchors on that parent (not 1920×1080 root).
    /// Used by DestinationBar children only (WH-UI-HOME-DEST-LOCAL-LAYOUT-001).</summary>
    private static void SetParentLocalRectFromTopLeftPixels(
        RectTransform rect, float left, float top, float right, float bottom,
        float parentWidth, float parentHeight)
    {
        rect.anchorMin = new Vector2(left / parentWidth, 1f - bottom / parentHeight);
        rect.anchorMax = new Vector2(right / parentWidth, 1f - top / parentHeight);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static Sprite LoadHomeSprite(string fileName)
    {
        Sprite sprite = HomeV3UiLibrary.Load(fileName);
        if (sprite == null && !string.IsNullOrEmpty(fileName))
        {
            Debug.LogWarning(
                $"[Home] Failed to load HomeV3 sprite '{fileName}' " +
                $"(Resources/{HomeV3UiLibrary.ResourceRoot}{fileName}).");
        }

        return sprite;
    }

    private static Color HexColor(string hex, float alpha = 1f)
    {
        if (ColorUtility.TryParseHtmlString(hex, out Color parsed))
        {
            parsed.a = alpha;
            return parsed;
        }
        return Color.white;
    }

    /// <summary>Exposed for tests: the real "Story" tile's Button.onClick calls the private
    /// OpenStoryCampaign() directly - needed to build a real CampaignMapPresenter (with its own
    /// persistent status text and Launch Battle button) for the Campaign launch feedback
    /// contract's tests, which EditMode cannot reach by clicking through Home's UI.</summary>
    public void OpenStoryCampaignForTests() => OpenStoryCampaignMap(onExit: null);

    public void OpenEmpireForTests() => OpenEmpire();

    /// <summary>Exposed for tests: same hook the Home Avatar tile uses (direct entry, Back → Home).</summary>
    public void OpenAvatarForTests() => OpenAvatar(returnToEmpireOnBack: false);

    /// <summary>Exposed for tests: same hook the Home Settings gear uses.</summary>
    public void OpenSettingsForTests() => OpenSettings();

    public void OpenBattlePassForTests() => OpenBattlePass();

    public void OpenDailyLoginQuestsForTests() => OpenDailyLoginQuests();

    /// <summary>Destroy is not legal outside Play Mode (this project's own non-negotiable rule -
    /// DestroyImmediate(), not Destroy(), for anything reachable from Initialize(); EditMode
    /// tests that click through Empire/Avatar/Campaign nav reach this directly).
    /// Production (Play Mode) behavior and timing are unchanged - Destroy still runs there.
    ///
    /// Confirmed real defect (fresh-player Play Mode reproduction, Home -> Collection hub -> CARDS
    /// tab): Destroy() lands at the end of the frame, so every one of this method's many call
    /// sites across HomePagePresenter (OpenCollectionHub's own tab-hub teardown among them) left
    /// the outgoing screen - and its raycasts - live and overlapping the screen built the same
    /// frame, for that one frame. The exact bug class already fixed on CampaignMapPresenter,
    /// DeckBuilderPresenter, EmpireExpeditionPresenter and EmpireBuildingDetailPresenter, applied
    /// here too - this was the one remaining unguarded copy of the pattern.</summary>
    /// <summary>Empire/Avatar hand off to each other synchronously (often inside the same click), so the outgoing
    /// presenter must be gone NOW: a deferred Destroy() leaves it attached, GetComponent finds and re-Initializes it,
    /// and its pending OnDestroy then tears the fresh screen down while the old canvas is orphaned.</summary>
    private static void DestroyPresenterNow(Object obj)
    {
        if (obj == null) return;
        if (Application.isPlaying) DestroyImmediate(obj);
        else SafeDestroy(obj);
    }

    private static void SafeDestroy(Object obj)
    {
        if (obj == null) return;
        if (Application.isPlaying)
        {
            if (obj is GameObject go) go.SetActive(false);
            Destroy(obj);
        }
        else DestroyImmediate(obj);
    }

    private void EnsureTelemetryOutbox()
    {
        if (_telemetryOutbox == null)
            _telemetryOutbox = new RetentionTelemetryOutbox(RetentionTelemetryGatewayFactory.Create());
    }

    /// <summary>Home dock feature_entry — real retention-telemetry emit (register: remaining
    /// Metagame-owned call sites). Enqueue never blocks/throws.</summary>
    private void EmitFeatureEntry(string mode)
    {
        if (string.IsNullOrEmpty(mode)) return;
        if (mode != "empire") { _lastScreen = mode; Debug.Log("[CR-596] open " + mode); }
        if (mode != "empire") _lastScreen = mode;      // CR-591: the screen the player left Home for (named in the "[CR-591] Home chrome restored by" line)
        if (!MyriadOfDragons.UI.EmpireEntryPolicy.ShouldEmit(mode)) return;
        EnsureTelemetryOutbox();
        string playerId = RetentionTelemetryPlayerId.CurrentOrEmpty();
        _telemetryOutbox.Enqueue(RetentionTelemetryEvents.FeatureEntry(playerId, mode));
        _ = _telemetryOutbox.FlushAsync(System.Threading.CancellationToken.None);
    }

    /// <summary>Exposed for tests: same FeatureEntry emit Open* paths use.</summary>
    public void EmitFeatureEntryForTests(string mode) => EmitFeatureEntry(mode);

    private bool _openingEmpire;

    /// <summary>CR-598: re-entrancy guard around the real open (a nested OpenEmpire while one is running did nothing but destroy and rebuild).</summary>
    private void OpenEmpire(bool returnToCampaignOnBack = false, bool returnToAvatarOnBack = false)
    {
        MyriadOfDragons.Diagnostics.RuntimeBreadcrumb.Mark("HomePagePresenter.OpenEmpire");
        if (_openingEmpire) { Debug.Log("[CR-598] OpenEmpire ignored: one is already running"); return; }
        _openingEmpire = true;
        try { OpenEmpireCore(returnToCampaignOnBack, returnToAvatarOnBack); }
        finally { _openingEmpire = false; }
    }

    private void OpenEmpireCore(bool returnToCampaignOnBack, bool returnToAvatarOnBack)
    {
        EmitFeatureEntry("empire");
        if (homeCanvasObj != null) homeCanvasObj.SetActive(false);

        CampaignMapPresenter.CleanupStaleMetagameCanvases(true);      // CR-598: a live Empire canvas is not the stale one

        EmpirePresenter empire = gameObject.GetComponent<EmpirePresenter>();
        if (empire == null) empire = gameObject.AddComponent<EmpirePresenter>();

        empire.Initialize(
            onBackToHome: () =>
            {
                if (returnToCampaignOnBack)
                {
                    // N1/B: Empire opened from a Gate-blocked Campaign launch goes Back to the Campaign map, not Home.
                    SaveManager.Save();
                    DestroyPresenterNow(empire);
                    OpenStoryCampaign();
                    return;
                }
                if (returnToAvatarOnBack)
                {
                    // N3: Empire opened from the Avatar's OPEN EMPIRE goes Back to that same Avatar, not Home.
                    SaveManager.Save();
                    DestroyPresenterNow(empire);
                    OpenAvatar();
                    return;
                }
                ShowHomeCanvas();
                SaveManager.Save();
                RefreshTopHUD();
                DestroyPresenterNow(empire);
            },
            onOpenAvatar: () =>
            {
                DestroyPresenterNow(empire);
                // Opened from an Avatar: the Avatar button is the same as Back (it returns to that Avatar instead of stacking a second one).
                if (returnToAvatarOnBack) { SaveManager.Save(); OpenAvatar(); return; }
                OpenAvatar(returnToEmpireOnBack: true);
            });
    }

    private void OpenAvatar(bool returnToEmpireOnBack = false)
    {
        MyriadOfDragons.Diagnostics.RuntimeBreadcrumb.Mark("HomePagePresenter.OpenAvatar");
        EmitFeatureEntry("avatar");
        if (homeCanvasObj != null) homeCanvasObj.SetActive(false);
        CampaignMapPresenter.CleanupStaleMetagameCanvases();

        AvatarPresenter avatar = gameObject.GetComponent<AvatarPresenter>();
        if (avatar == null) avatar = gameObject.AddComponent<AvatarPresenter>();

        avatar.Initialize(
            onBackToHome: () =>
            {
                if (returnToEmpireOnBack)
                {
                    DestroyPresenterNow(avatar);
                    OpenEmpire();
                    // CR-590: OpenEmpire (like OpenAvatar before it) sets the Home canvas inactive. EmpireHomeBoot reads an inactive Home canvas as "another screen is open" and never takes over again
                    // ("[EmpireHome] still waiting: Home canvas hidden: another screen is open"): the Empire stood there with every button dead. The Home canvas goes back on (the boot keeps it invisible).
                    ShowHomeCanvas();
                    RefreshTopHUD();
                    RestoreEmpireInputsSoon();      // CR-582
                    return;
                }

                ShowHomeCanvas();
                RefreshTopHUD();
                DestroyPresenterNow(avatar);
                RestoreEmpireInputsSoon();      // CR-582
            },
            onOpenEmpire: () =>
            {
                DestroyPresenterNow(avatar);
                // Avatar opened from Empire: OPEN EMPIRE is just Back (plain Empire). Avatar opened from Home: Empire whose Back returns to this Avatar.
                if (returnToEmpireOnBack) { OpenEmpire(); ShowHomeCanvas(); RefreshTopHUD(); }      // CR-590: the same Home-canvas restore as Back
                else OpenEmpire(returnToAvatarOnBack: true);
                RestoreEmpireInputsSoon();      // CR-582
            },
            onOpenSpellLoadout: () =>
            {
                DestroyPresenterNow(avatar);
                OpenSpellLoadoutPicker(returnToAvatar: true, avatarReturnsToEmpire: returnToEmpireOnBack);
            });
        avatar.OnOpenDeckBuilder = () => { DestroyPresenterNow(avatar); PushOpener(() => OpenAvatar(returnToEmpireOnBack)); OpenDeckBuilder(); };      // CR-590: the Deck Builder's Back returns to this Avatar (it fell through to the Home hub, which stays hidden behind the Empire)      // CC13 2026-11-08: the Avatar DECK tab's EDIT DECK button
    }

    /// <summary>CR-582: Back from the Avatar left the Empire drawn but with every button dead until a restart. The Avatar opening switches the Empire's raycaster off (HomeInputGate) and cleans its canvas up; the screens that
    /// close it must leave the Empire taking taps. After the Avatar's own exit (and again a few times while the scene settles) this re-polls the gate and, when no page is open, switches the Empire canvas's raycaster and
    /// CanvasGroup back on and makes sure an EventSystem is enabled. Each repair it has to make is logged, so a recurrence names the cause.</summary>
    private void RestoreEmpireInputsSoon()
    {
        if (!Application.isPlaying) return;
        StartCoroutine(RestoreEmpireInputsRoutine());
    }

    private System.Collections.IEnumerator RestoreEmpireInputsRoutine()
    {
        MyriadOfDragons.Diagnostics.RuntimeBreadcrumb.Mark("HomePagePresenter.RestoreEmpireInputsRoutine");
        for (int i = 0; i < 5; i++)
        {
            yield return new WaitForSecondsRealtime(i == 0 ? 0.05f : 0.3f);
            RepairEmpireInputs();
        }
    }

    public static void RepairEmpireInputs()
    {
        foreach (HomeInputGateDriver d in Object.FindObjectsByType<HomeInputGateDriver>(FindObjectsSortMode.None)) d.Poll();      // the gate follows the pages that really are open now
        bool pageOpen = HomeInputGate.Shared.IsClosed;
        UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
        if (es != null && !es.enabled) { es.enabled = true; Debug.LogWarning("[CR-582] the EventSystem was disabled: enabled"); }
        if (pageOpen) return;      // a real page is on top: the Empire is meant to be quiet
        foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (c == null || c.name != "EmpireCanvas" || !c.gameObject.activeInHierarchy) continue;
            GraphicRaycaster gr = c.GetComponent<GraphicRaycaster>();
            if (gr != null && !gr.enabled) { gr.enabled = true; Debug.LogWarning("[CR-582] the Empire raycaster was off: restored"); }
            CanvasGroup g = c.GetComponent<CanvasGroup>();
            if (g != null && (g.alpha < 1f || !g.interactable || !g.blocksRaycasts)) { g.alpha = 1f; g.interactable = true; g.blocksRaycasts = true; Debug.LogWarning("[CR-582] the Empire CanvasGroup was closed: restored"); }
        }
    }

    private enum SocialDrawerTab { Chat, Mail, Friends }

    private GameObject _socialDrawerObj;
    private SocialDrawerTab _socialDrawerActiveTab = SocialDrawerTab.Chat;

    /// <summary>Opens the global Social drawer overlay - three tabs (Chat/Mail/Friends), each
    /// swapping in the real existing presenter's own canvas rather than reimplementing chat/mail/
    /// friends inside the drawer. Accessible from any destination per the locked design; built
    /// here on Home since every destination routes back through Home's own gameObject/lifecycle.</summary>
    private void OpenSocialDrawer() => OpenSocialDrawer(SocialDrawerTab.Chat);

    /// <summary>The Chat channel the NEXT chat tab should open on (GLOBAL / GUILD from the compact chat bar); consumed once.</summary>
    private string _socialDrawerChatChannel;

    private bool _focusChatComposerNext;

    private void OpenSocialDrawer(SocialDrawerTab startTab, string chatChannel = null, bool focusChatComposer = false)
    {
        if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled && !MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled) return;
        // MS-53 (D84): an under-13 player has no Chat, guild chat or Friends; the drawer opens on Mail (system notices) only.
        if (!MyriadOfDragons.UI.AgeGate.SocialAllowed && startTab != SocialDrawerTab.Mail) { startTab = SocialDrawerTab.Mail; chatChannel = null; focusChatComposer = false; }
        _socialDrawerChatChannel = chatChannel;
        _focusChatComposerNext = focusChatComposer && startTab == SocialDrawerTab.Chat;
        EmitFeatureEntry("social_drawer");
        if (homeCanvasObj != null) homeCanvasObj.SetActive(false);
        if (_socialDrawerObj != null) SafeDestroy(_socialDrawerObj);

        _socialDrawerObj = new GameObject("SocialDrawer", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        _socialDrawerObj.transform.SetParent(transform, false);
        Canvas canvas = _socialDrawerObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        CanvasScaler scaler = _socialDrawerObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = UISharedFoundation.MatchWidthOrHeight;

        GameObject dim = new GameObject("Dimmer", typeof(RectTransform), typeof(Image));
        dim.transform.SetParent(_socialDrawerObj.transform, false);
        UISharedFoundation.StretchFull(dim.GetComponent<RectTransform>());
        Image dimImg = dim.GetComponent<Image>();
        dimImg.color = UIFrozenTokens.ColorBackground;
        dimImg.raycastTarget = true;

        // Full-canvas transparent host (own sorting canvas, above every hosted screen) holding the band and the three tabs.
        GameObject tabBar = new GameObject("TabBar", typeof(RectTransform));
        tabBar.transform.SetParent(_socialDrawerObj.transform, false);
        UISharedFoundation.StretchFull(tabBar.GetComponent<RectTransform>());
        Canvas railCanvas = tabBar.AddComponent<Canvas>();
        railCanvas.overrideSorting = true;
        railCanvas.sortingOrder = 30;
        tabBar.AddComponent<GraphicRaycaster>();

        // MS-19 / owner rule D34: ONE 3-tab header CHAT / MAIL / FRIENDS on the approved Social kit plates (the active tab wears the glowing plate,
        // the others the idle plate). No five-tab strip. The band is gone: the kit's own flourishes flank the tabs.
        // CR-621: the two SocialKit header flourishes belonged to the old tab plates; the MailChat3DV1 tabs carry their own ornament, so they are not drawn
        bool socialOpen = MyriadOfDragons.UI.AgeGate.SocialAllowed; // MS-53: under 13 sees the Inbox tab only
        if (socialOpen) CreateSocialKitTab(tabBar.transform, StringTable.T("homepagepresenter.chat", "CHAT"), 0, () => SwitchSocialDrawerTab(SocialDrawerTab.Chat));
        CreateSocialKitTab(tabBar.transform, StringTable.T("homepagepresenter.mail", "MAIL"), 1, () => SwitchSocialDrawerTab(SocialDrawerTab.Mail));
        if (socialOpen) CreateSocialKitTab(tabBar.transform, StringTable.T("homepagepresenter.friends", "FRIENDS"), 2, () => SwitchSocialDrawerTab(SocialDrawerTab.Friends));

        // One exit path: each hosted screen's own < BACK closes the whole drawer (no second CLOSE control).
        SwitchSocialDrawerTab(startTab);
    }

    // Kit tab slots (canvas px, centre): CHAT, MAIL, FRIENDS - the centres of the approved plates in the Mail reference.
    // MT-111: the Mail tab is 320 wide idle / 360 selected so "BANDEJA DE ENTRADA" and "BOÎTE DE RÉCEPTION" fit; the centres are 304 apart so a selected tab still only touches its neighbours' idle edges.
    private static readonly Vector2[] SocialKitTabCentres = { new Vector2(685f, 108f), new Vector2(989f, 105f), new Vector2(1293f, 108f) };
    private static readonly Vector2[] SocialKitIdleSizes = { new Vector2(188f, 64f), new Vector2(188f, 64f), new Vector2(188f, 64f) };      // CR-621: the Tab_Normal plate is 2.94:1 (462 x 157): 188 x 64
    private static readonly Vector2[] SocialKitSelectedSizes = { new Vector2(212f, 72f), new Vector2(212f, 72f), new Vector2(212f, 72f) };      // Tab_Selected 462 x 158

    private void CreateSocialKitTab(Transform parent, string label, int slot, UnityEngine.Events.UnityAction action)
    {
        // CR-649: the object name is the tab's ENUM name (CHAT / MAIL / FRIENDS), never the display text: in ms the label is "BUAL", Enum.Parse of that threw in SwitchSocialDrawerTab and the Chat drawer never finished opening (the ms tour stopped at step 5)
        GameObject btnObj = new GameObject("Dest_" + ((SocialDrawerTab)Mathf.Clamp(slot, 0, 2)).ToString().ToUpperInvariant(), typeof(RectTransform), typeof(Image), typeof(Button));
        btnObj.transform.SetParent(parent, false);
        Image img = btnObj.GetComponent<Image>();
        Button btn = btnObj.GetComponent<Button>();
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(action);
        TouchTarget.Expand(img);      // CR-658: the Chat / Mail / Friends drawer tabs: 88 px hit area
        Text text = UISharedFoundation.CreateText(btnObj.transform, "Label", slot == 1 ? StringTable.T("homepagepresenter.inbox", "INBOX") : label, UITextRole.Body,
            TextAnchor.MiddleCenter, HexColor("#F2E5C9"), true, new Vector2(200f, 40f));
        text.font = HomeArtBoundLayout.CinzelBold();
        text.fontSize = 30;
        text.fontStyle = FontStyle.Bold;
        text.raycastTarget = false;
        text.resizeTextForBestFit = true; text.resizeTextMinSize = 22; text.resizeTextMaxSize = 30;      // MT-111: a long translation shrinks to the 22 px floor instead of clipping
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        UISharedFoundation.StretchFull(text.rectTransform);
        ApplySocialKitTab(btn, slot, false);
    }

    /// <summary>Selected = the glowing plate (the kit ships one, Mail's, as an empty plate; the label is runtime text), idle = the idle plate.</summary>
    private static void ApplySocialKitTab(Button btn, int slot, bool active)
    {
        Image img = btn.GetComponent<Image>();
        Sprite sp = SocialKit.Get(active ? "Social_Tab_Mail_Selected_Empty" : (slot == 2 ? "Social_Tab_Friends_Idle_Empty" : "Social_Tab_Chat_Idle_Empty"));
        img.sprite = sp;
        img.type = Image.Type.Simple;
        img.preserveAspect = false;
        img.color = sp != null ? Color.white : new Color(0.11f, 0.14f, 0.19f, 0.9f); // no sprite: a plain plate, never a black box
        Vector2 size = active ? SocialKitSelectedSizes[slot] : SocialKitIdleSizes[slot];
        Vector2 c = SocialKitTabCentres[slot];
        SetScreenRectFromTopLeftPixels(img.rectTransform, c.x - size.x * 0.5f, c.y - size.y * 0.5f, c.x + size.x * 0.5f, c.y + size.y * 0.5f);
        Text label = btn.transform.Find("Label")?.GetComponent<Text>();
        if (label != null) label.color = active ? HexColor("#FFE9A8") : HexColor("#F2E5C9");
    }

    private void SwitchSocialDrawerTab(SocialDrawerTab tab)
    {
        if (!MyriadOfDragons.UI.AgeGate.SocialAllowed) tab = SocialDrawerTab.Mail; // MS-53 (D84)
        _socialDrawerActiveTab = tab;
        if (_socialDrawerObj != null)
        {
            foreach (Button b in _socialDrawerObj.GetComponentsInChildren<Button>(true))
            {
                if (!b.name.StartsWith("Dest_")) continue;
                bool active = b.name == "Dest_" + tab.ToString().ToUpperInvariant();
                if (System.Enum.TryParse(b.name.Substring(5), true, out SocialDrawerTab slotTab)) ApplySocialKitTab(b, (int)slotTab, active);      // CR-649: never throws on an unexpected name
            }
        }

        // Tear down whichever of the three tab presenters is currently live before opening the
        // newly-selected one - only one tab's content is ever on screen at a time.
        SafeDestroy(gameObject.GetComponent<ChatSocialPresenter>());
        SafeDestroy(gameObject.GetComponent<MailInboxPresenter>());
        SafeDestroy(gameObject.GetComponent<FriendsPresenter>());

        // onBack wired to CloseSocialDrawer, not a no-op - each sub-presenter's own real Back
        // button must close the whole drawer and restore Home, not silently do nothing (a real
        // bug caught before shipping: an empty callback would tear down the sub-presenter's
        // canvas but leave the drawer's tab bar/dimmer stranded on screen with nothing under it).
        switch (tab)
        {
            case SocialDrawerTab.Chat:
                EmitFeatureEntry("chat_social");
                ChatSocialPresenter chatPresenter = gameObject.AddComponent<ChatSocialPresenter>();
                chatPresenter.Initialize(CloseSocialDrawer, null, _socialDrawerChatChannel);
                _socialDrawerChatChannel = null; // a later switch back to the CHAT tab opens the default channel
                if (_focusChatComposerNext) { _focusChatComposerNext = false; chatPresenter.FocusComposerNextFrame(); }
                RaiseSocialContentAboveDrawer(ChatSocialPresenter.CanvasName);
                break;
            case SocialDrawerTab.Mail:
                EmitFeatureEntry("mail_inbox");
                gameObject.AddComponent<MailInboxPresenter>().Initialize(CloseSocialDrawer);
                RaiseSocialContentAboveDrawer(MailInboxPresenter.CanvasName);
                break;
            case SocialDrawerTab.Friends:
                EmitFeatureEntry("friends");
                gameObject.AddComponent<FriendsPresenter>().Initialize(CloseSocialDrawer);
                RaiseSocialContentAboveDrawer(FriendsPresenter.CanvasName);
                break;
        }
    }

    private void RaiseSocialContentAboveDrawer(string canvasName)
    {
        GameObject content = GameObject.Find(canvasName);
        if (content == null) return;

        Canvas contentCanvas = content.GetComponent<Canvas>();
        if (contentCanvas != null)
            contentCanvas.sortingOrder = 21;

        // Keep the drawer's navigation controls above the active social content. Child Canvases
        // override the drawer canvas so Mail/Chat/Friends Back remains visible and clickable.
        Canvas tabCanvas = _socialDrawerObj != null
            ? _socialDrawerObj.transform.Find("TabBar")?.gameObject.GetComponent<Canvas>()
            : null;
        if (tabCanvas == null && _socialDrawerObj != null)
        {
            GameObject tabBar = _socialDrawerObj.transform.Find("TabBar")?.gameObject;
            if (tabBar != null)
            {
                tabCanvas = tabBar.AddComponent<Canvas>();
                tabCanvas.overrideSorting = true;
            }
        }
        if (tabCanvas != null)
            tabCanvas.sortingOrder = 22;
    }

    private void CloseSocialDrawer()
    {
        SafeDestroy(gameObject.GetComponent<ChatSocialPresenter>());
        SafeDestroy(gameObject.GetComponent<MailInboxPresenter>());
        SafeDestroy(gameObject.GetComponent<FriendsPresenter>());
        if (_socialDrawerObj != null) SafeDestroy(_socialDrawerObj);
        _socialDrawerObj = null;
        bool reopened = PopOpener(); // BACK-4: a drawer opened from the Guild Hall returns there
        if (!reopened) ShowHomeFromScreen();
        if (!reopened) RefreshHomeChatLines(); // the drawer may have shown or posted newer messages
    }

    /// <summary>Exposed for tests: the Social drawer button's own onClick target.</summary>
    public void OpenSocialDrawerForTests() => OpenSocialDrawer();
    public GameObject SocialDrawerObjectForTests => _socialDrawerObj;

    /// <summary>2026-09-29 beta navigation flow: Quests contains only Daily Login, Battle Pass, Permit
    /// and approved quest progression. Guild, Circuit and Memory each have their own real route now
    /// (Guild -> GUILD rail slot -> Guild Hall directly; Circuit -> Empire's Chip_Circuit; Memory ->
    /// Empire's Chip_Memory) instead of being buried as tabs here, superseding the older "six screens
    /// under one hub" LOCKED design.</summary>
    private void OpenQuestsEventsHub() => OpenQuestsEventsHub(0);

    /// <summary>MS-30: Quests and Events are TWO separate destinations (the tabbed hub is gone). <paramref name="tab"/> 0 = QUESTS (Daily Login + Daily Quests, with a
    /// PERMIT entry inside), 1 = EVENTS (the active event card and the Battle Pass entry). Kept as one entry so existing callers still compile.</summary>
    private void OpenQuestsEventsHub(int tab)
    {
        if (tab == 1) OpenEvents(); else OpenDailyLoginQuests();
    }

    /// <summary>The Events destination (the Events badge and the top banner): active event card + Battle Pass entry. Back returns to Home.</summary>
    private void OpenEvents()
    {
        EmitFeatureEntry("events");
        if (homeCanvasObj != null) homeCanvasObj.SetActive(false);
        CampaignMapPresenter.CleanupStaleMetagameCanvases();

        EventsPresenter events = gameObject.GetComponent<EventsPresenter>();
        if (events == null) events = gameObject.AddComponent<EventsPresenter>();
        events.Initialize(
            () =>
            {
                SafeDestroy(events);
                LeaveToOpenerOrHome();
            },
            (out string name, out string countdown) =>
            {
                name = null; countdown = null;
                if (_bannerSource == null) return false;
                string n; long ends; MyriadOfDragons.Frontier.Cc10ServerClock clock;
                if (!_bannerSource.TryGetActive(out n, out ends, out clock) || string.IsNullOrWhiteSpace(n) || clock == null || !clock.HasSample || clock.RemainingMs(ends) <= 0) return false;
                name = n;
                countdown = string.Format(HomeCopy.BannerCountdownFormat, MyriadOfDragons.Frontier.Cc10ServerClock.FormatRemaining(clock.RemainingMs(ends)));
                return true;
            },
            () => { SafeDestroy(events); PushOpener(OpenEvents); OpenBattlePass(); }); // BACK-2: Battle Pass Back returns to Events
    }

    public void OpenEventsFromGuildHall(System.Action reopen = null) { PushOpener(reopen ?? OpenGuildHallEntry); OpenEvents(); } // reopen: the real caller (N-53)

    // ---- Guild Hall landing navigation (owner 2026-10-11): the Guild Hall screen opens these existing Home destinations ----
    /// <summary>Opens the Social drawer on the GUILD chat channel (the Guild Hall chat button).</summary>
    public void OpenGuildChatDrawerFromGuildHall(System.Action reopen = null) { PushOpener(reopen ?? OpenGuildHallEntry); OpenSocialDrawer(SocialDrawerTab.Chat, "Guild"); }
    /// <summary>Opens the Social drawer on its Mail tab (the Guild Hall nav bar's Mail).</summary>
    public void OpenMailDrawerFromGuildHall(System.Action reopen = null) { PushOpener(reopen ?? OpenGuildHallEntry); OpenSocialDrawer(SocialDrawerTab.Mail); }
    /// <summary>Opens Quests (the Guild Hall nav bar's Quests); Back returns to the Guild Hall (BACK-4).</summary>
    public void OpenQuestsEventsHubFromGuildHall(System.Action reopen = null) { PushOpener(reopen ?? OpenGuildHallEntry); OpenQuestsEventsHub(); }
    /// <summary>Opens Settings directly (the Guild Hall nav bar's More; MS-37 removed the Menu hub); Back returns to the Guild Hall.</summary>
    public void OpenMenuHubFromGuildHall(System.Action reopen = null) { PushOpener(reopen ?? OpenGuildHallEntry); OpenSettings(); }

    private IChatSocialGateway _homeChatGateway;

    private static IChatSocialGateway NewHomeChatGateway()
    {
#if MOD_DEMO_DATA
        return new MyriadOfDragons.Metagame.DemoData.DemoChatSocialGateway();
#else
        if (MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled)
            return new MyriadOfDragons.Metagame.DemoData.DemoChatSocialGateway();
        return new UnityCloudCodeChatSocialGateway();
#endif
    }
    private string _homeChatTab = "Global";
    private Text[] _homeChatTabLabels;
    private Text[] _homeChatLines;
    private int _homeChatSeq;
    private const int HomeChatLineCount = 3; // owner 2026-10-11: three visible lines
    private const int HomeChatMaxChars = 76;  // MS-47: each message wraps to two lines in the 480 px bar, so nothing is clipped
    private Button[] _homeChatTranslate;      // MS-47 (D65): per-message TRANSLATE icon, DEMO build only

    /// <summary>Test seam: supplies the chat gateway the compact bar reads (a fake). Production leaves it null, which reads the real, deployed
    /// Chat module (only while the game is playing, so edit-mode builds of Home never call the network).</summary>
    public void SetHomeChatGatewayForTests(IChatSocialGateway gateway) => _homeChatGateway = gateway;
    public string HomeChatTabForTests => _homeChatTab;
    public string HomeChatLineForTests(int index) => _homeChatLines != null && index >= 0 && index < _homeChatLines.Length && _homeChatLines[index] != null ? _homeChatLines[index].text : null;
    public System.Threading.Tasks.Task RefreshHomeChatLinesForTests() => RefreshHomeChatLinesAsync();
    public void SelectHomeChatTabForTests(string channelLabel) { _homeChatTab = channelLabel; ApplyHomeChatTabVisuals(); }

    private void SelectHomeChatTab(string channelLabel)
    {
        _homeChatTab = channelLabel;
        ApplyHomeChatTabVisuals();
        RefreshHomeChatLines();
    }

    private void ApplyHomeChatTabVisuals()
    {
        if (_homeChatTabLabels == null) return;
        for (int i = 0; i < _homeChatTabLabels.Length && i < 2; i++)
        {
            if (_homeChatTabLabels[i] == null) continue;
            string channel = i == 0 ? "Global" : "Guild";
            _homeChatTabLabels[i].color = channel == _homeChatTab ? HexColor("#FFD98A") : HexColor("#F2E5C9");
        }
    }

    private void RefreshHomeChatLines() { _ = RefreshHomeChatLinesAsync(); }

    private static string HomeOwnAccountIdOrNull()
    {
        try
        {
            var auth = Unity.Services.Authentication.AuthenticationService.Instance;
            return auth.IsSignedIn ? auth.PlayerId : null;
        }
        catch (System.Exception) { return null; }
    }

    private void SetHomeChatLines(int seq, string[] lines)
    {
        if (seq != _homeChatSeq || _homeChatLines == null) return; // a newer refresh superseded this one
        if (lines != null) MyriadOfDragons.UI.ChatLineCache.Put(_homeChatTab, lines);      // CR-376: the World Map chat feed reads the client's own cache
        for (int i = 0; i < _homeChatLines.Length; i++)
        {
            if (_homeChatLines[i] == null) return; // Home was torn down while the request was in flight
            // null = unavailable (offline, any gateway failure, or no gateway): the deck's offline line, never an invented message. A successful
            // read with no message at all shows the deck's empty line.
            bool unavailable = lines == null;
            bool empty = !unavailable && System.Array.TrueForAll(lines, l => string.IsNullOrEmpty(l));
            _homeChatLines[i].text = unavailable ? (i == 0 ? HomeCopy.ChatOffline : string.Empty)
                : empty ? (i == 0 ? HomeCopy.ChatEmpty : string.Empty)
                : (i < lines.Length ? lines[i] : string.Empty);
            if (_homeChatTranslate != null && i < _homeChatTranslate.Length && _homeChatTranslate[i] != null)
                _homeChatTranslate[i].gameObject.SetActive(!unavailable && !empty && !string.IsNullOrEmpty(_homeChatLines[i].text));
        }
    }

    /// <summary>READ-ONLY source for the compact bar: the latest few messages of the selected tab's channel through the existing Chat gateway
    /// (FetchChatHistory). Refreshed when Home builds, when the tab changes and when the drawer closes. Any failure, timeout, offline state or a
    /// missing gateway shows the existing "Chat isn't live yet." line. No posting from the bar; the full drawer posts.</summary>
    private async System.Threading.Tasks.Task RefreshHomeChatLinesAsync()
    {
        if (_homeChatLines == null) return;
        int seq = ++_homeChatSeq;
        IChatSocialGateway gateway = _homeChatGateway ?? (Application.isPlaying ? (_homeChatGateway = NewHomeChatGateway()) : null);
        if (gateway == null) { SetHomeChatLines(seq, null); return; }

        string[] lines = null;
        try
        {
            System.Threading.Tasks.Task<FetchChatHistoryGatewayResult> call =
                gateway.FetchChannelHistoryAsync(ChatSocialPresenter.ChannelIdFor(_homeChatTab), HomeChatLineCount, System.Threading.CancellationToken.None);
            System.Threading.Tasks.Task winner = await System.Threading.Tasks.Task.WhenAny(call, System.Threading.Tasks.Task.Delay(15000));
            if (winner == call)
            {
                FetchChatHistoryGatewayResult result = await call;
                if (result != null && result.success)
                    lines = ChatBarLines.Compose(result.messages, HomeOwnAccountIdOrNull(), HomeChatLineCount, HomeChatMaxChars); // MS-47: two wrapped lines each
            }
        }
        catch (System.Exception) { lines = null; }
        SetHomeChatLines(seq, lines);
    }

    /// <summary>Compact chat bar (owner decision 2026-10-06 item 4): lower-left, clipped to its own region (RectMask2D), well clear of the left
    /// rail. Four tabs: GLOBAL and GUILD select that channel for the bar's lines AND open the full drawer's Chat tab on the matching channel;
    /// FRIENDS opens the drawer on the friends list; PM is visible but disabled (no composer). Mail stays a tab inside the full drawer. The lines
    /// region shows the latest 3-5 real messages of the selected channel (read-only, see <see cref="RefreshHomeChatLinesAsync"/>) and is one tap
    /// target that opens the drawer on that channel; when the source is unavailable it shows "Chat is offline.", and "No messages yet." when the read
    /// succeeds with none (copy deck wording). The PM tab is disabled, with its "Private messages are unavailable." line in the footer. No message is
    /// ever invented.</summary>
    private void BuildChatBar(Transform parent)
    {
        if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled && !MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled) return;
        if (!MyriadOfDragons.UI.AgeGate.SocialAllowed) return; // MS-53 (D84): no chat bar for an under-13 player
        Rect r = HomePrimaryLayout.ChatBarRect;
        // Home Kit V7 (owner decision 2026-10-08): the approved empty chat-bar shell (634x133) is drawn at its NATIVE size as the top strip of the bar (the bar
        // is exactly 634 wide, so no scaling). The four tabs sit inside the strip, right of the speech-bubble medallion and left of the chevron. Below the strip
        // the message lines and footer sit on a plain dark panel with a thin gold outline (no new art).
        const float shellW = 480f, shellH = 100f; // MS-47: the 634x133 shell scaled uniformly (x0.757) to the 480 px bar
        GameObject root = new GameObject("ChatBar", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        root.transform.SetParent(parent, false);
        PlaceCanvasPx(root.GetComponent<RectTransform>(), r.x, r.y, r.width, r.height);
        Image bg = root.GetComponent<Image>();
        bg.color = new Color(1f, 1f, 1f, 0f); // mask host only
        bg.raycastTarget = false; // only the tabs and the lines region take taps; the bar never blocks anything else

        GameObject panelObj = new GameObject("ChatBarPanel", typeof(RectTransform), typeof(Image));
        panelObj.transform.SetParent(root.transform, false);
        RectTransform panelRt = panelObj.GetComponent<RectTransform>();
        panelRt.anchorMin = Vector2.zero; panelRt.anchorMax = Vector2.one;
        panelRt.offsetMin = Vector2.zero; panelRt.offsetMax = new Vector2(0f, -(shellH - 2f));
        Image panelImg = panelObj.GetComponent<Image>();
        panelImg.color = new Color(0.03f, 0.05f, 0.10f, 0.78f); // dark translucent navy
        panelImg.raycastTarget = false;
        // Thin gold outline as four 2 px edge lines (the Outline effect tints the whole fill, which read as a brown box).
        Color gold = new Color(0.72f, 0.58f, 0.3f, 0.9f);
        for (int e = 0; e < 4; e++)
        {
            GameObject line = new GameObject("PanelEdge_" + e, typeof(RectTransform), typeof(Image));
            line.transform.SetParent(panelObj.transform, false);
            RectTransform lrt = line.GetComponent<RectTransform>();
            if (e == 0) { lrt.anchorMin = new Vector2(0f, 1f); lrt.anchorMax = new Vector2(1f, 1f); lrt.pivot = new Vector2(0.5f, 1f); lrt.sizeDelta = new Vector2(0f, 2f); }
            else if (e == 1) { lrt.anchorMin = new Vector2(0f, 0f); lrt.anchorMax = new Vector2(1f, 0f); lrt.pivot = new Vector2(0.5f, 0f); lrt.sizeDelta = new Vector2(0f, 2f); }
            else if (e == 2) { lrt.anchorMin = new Vector2(0f, 0f); lrt.anchorMax = new Vector2(0f, 1f); lrt.pivot = new Vector2(0f, 0.5f); lrt.sizeDelta = new Vector2(2f, 0f); }
            else { lrt.anchorMin = new Vector2(1f, 0f); lrt.anchorMax = new Vector2(1f, 1f); lrt.pivot = new Vector2(1f, 0.5f); lrt.sizeDelta = new Vector2(2f, 0f); }
            lrt.anchoredPosition = Vector2.zero;
            Image li = line.GetComponent<Image>();
            li.color = gold;
            li.raycastTarget = false;
        }

        Sprite chatShell = Resources.Load<Sprite>("UI/Home3DV1/pieces/Bar_Chat");
        if (chatShell != null)
        {
            GameObject shellObj = new GameObject("ChatBarShell", typeof(RectTransform), typeof(Image));
            shellObj.transform.SetParent(root.transform, false);
            RectTransform shellRt = shellObj.GetComponent<RectTransform>();
            shellRt.anchorMin = shellRt.anchorMax = new Vector2(0f, 1f);
            shellRt.pivot = new Vector2(0f, 1f);
            shellRt.anchoredPosition = Vector2.zero;
            shellRt.sizeDelta = new Vector2(shellW, shellH);
            Image shellImg = shellObj.GetComponent<Image>();
            shellImg.sprite = chatShell;
            shellImg.type = Image.Type.Simple;
            shellImg.preserveAspect = true;
            shellImg.color = Color.white;
            shellImg.raycastTarget = false;
        }

        string[] labels = { HomeCopy.ChatTabGlobal, HomeCopy.ChatTabGuild, HomeCopy.ChatTabFriends, HomeCopy.ChatTabPm };
        float[] widths = { 83f, 76f, 93f, 63f };   // 315 px: from x 66 (right of the medallion) to 381 (left of the chevron at ~384), the old layout x0.662
        float x = 66f;
        _homeChatTabLabels = new Text[labels.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            GameObject tab = new GameObject("ChatTab_" + (i == 3 ? "PM" : labels[i]), typeof(RectTransform), typeof(Image), typeof(Button));
            tab.transform.SetParent(root.transform, false);
            RectTransform tr = tab.GetComponent<RectTransform>();
            tr.anchorMin = new Vector2(0f, 1f); tr.anchorMax = new Vector2(0f, 1f); tr.pivot = new Vector2(0f, 1f);
            tr.anchoredPosition = new Vector2(x, 0f);
            tr.sizeDelta = new Vector2(widths[i] - 6f, 64f);
            tr.anchoredPosition = new Vector2(x + 3f, -(shellH - 64f) * 0.5f);
            x += widths[i];
            Image img = tab.GetComponent<Image>();
            Button btn = tab.GetComponent<Button>();
            // Tabs wear the same approved pill art as the currency pills (visual only; the handlers below are unchanged).
            Sprite tabPill = Resources.Load<Sprite>("UI/Home3DV1/pieces/Pill_Resource_Gold");
            if (tabPill != null) { img.sprite = tabPill; img.type = Image.Type.Simple; img.preserveAspect = false; img.color = Color.white; btn.targetGraphic = img; btn.transition = Selectable.Transition.ColorTint; }
            else HomeV3UiLibrary.ApplyNeutralActionButton(btn, img, new Color(0.11f, 0.14f, 0.19f, 0.92f));
            if (i == 0 || i == 1)
            {
                string channelLabel = i == 0 ? "Global" : "Guild";
                btn.onClick.AddListener(() => SelectHomeChatTab(channelLabel)); // N-38: select the channel; tapping the chat lines opens the drawer on it
            }
            else if (i == 2) btn.onClick.AddListener(() => OpenSocialDrawer(SocialDrawerTab.Friends));
            else { btn.interactable = false; img.color = new Color(0.55f, 0.55f, 0.55f, 0.85f); }
            Text label = UISharedFoundation.CreateText(tab.transform, "Text", labels[i], UITextRole.Body, TextAnchor.MiddleCenter,
                i == 3 ? new Color(0.62f, 0.62f, 0.62f) : HexColor("#F2E5C9"), true, new Vector2(widths[i], 40f));
            label.fontSize = 15;
            label.fontStyle = FontStyle.Bold;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.raycastTarget = false;
            UISharedFoundation.StretchFull(label.rectTransform);
            _homeChatTabLabels[i] = label;
        }
        ApplyHomeChatTabVisuals();

        // Message lines region: one tap target that opens the drawer on Chat; up to five lines, clipped by the bar's own mask.
        GameObject area = new GameObject("ChatLines", typeof(RectTransform), typeof(Image), typeof(Button));
        area.transform.SetParent(root.transform, false);
        RectTransform ar = area.GetComponent<RectTransform>();
        ar.anchorMin = Vector2.zero; ar.anchorMax = Vector2.one;
        ar.offsetMin = new Vector2(0f, 30f); ar.offsetMax = new Vector2(0f, -(shellH + 4f)); // below the shell strip; the bottom 30 px hold the PM line
        Image areaImg = area.GetComponent<Image>();
        areaImg.color = new Color(1f, 1f, 1f, 0.004f);
        areaImg.raycastTarget = true;
        Button areaBtn = area.GetComponent<Button>();
        areaBtn.targetGraphic = areaImg;
        areaBtn.transition = Selectable.Transition.None;
        areaBtn.onClick.AddListener(() => OpenSocialDrawer(SocialDrawerTab.Chat, _homeChatTab, focusChatComposer: true)); // MS-27: tapping the bar opens the chat ready to type
        _homeChatLines = new Text[HomeChatLineCount];
        _homeChatTranslate = new Button[HomeChatLineCount];
        for (int i = 0; i < HomeChatLineCount; i++)
        {
            int lineIndex = i;
            Text t = UISharedFoundation.CreateText(area.transform, "Line_" + i, string.Empty, UITextRole.Body, TextAnchor.MiddleLeft,
                HexColor("#CFC3A8"), true, new Vector2(400f, 56f));
            t.fontSize = 22; // MS-46: Cinzel at the 22 px floor
            t.font = HomeArtBoundLayout.CinzelRegular();
            t.horizontalOverflow = HorizontalWrapMode.Wrap;   // MS-47: two lines per message, nothing clipped
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.alignment = TextAnchor.UpperLeft;
            t.raycastTarget = false;
            RectTransform lr = t.rectTransform;
            lr.anchorMin = new Vector2(0f, 1f); lr.anchorMax = new Vector2(1f, 1f); lr.pivot = new Vector2(0f, 1f);
            lr.offsetMin = new Vector2(12f, -(4f + 56f * (i + 1))); lr.offsetMax = new Vector2(-60f, -(4f + 56f * i)); // right 60 px: the TRANSLATE icon
            _homeChatLines[i] = t;
            if (MyriadOfDragons.UI.ChatTranslation.Available)
            {
                // MS-47 (D65): offer TRANSLATE only when the active runtime translator can answer.
                GameObject tr = new GameObject("Translate_" + i, typeof(RectTransform), typeof(Image), typeof(Button));
            tr.transform.SetParent(area.transform, false);
            RectTransform trr = (RectTransform)tr.transform;
            trr.anchorMin = trr.anchorMax = new Vector2(1f, 1f); trr.pivot = new Vector2(1f, 1f);
            trr.anchoredPosition = new Vector2(-10f, -(8f + 56f * i)); trr.sizeDelta = new Vector2(44f, 36f);
            Image tri = tr.GetComponent<Image>();
            tri.color = new Color(0.18f, 0.32f, 0.4f, 0.95f);
            DeckShellKit.SkinPanel(tri, "C_DescriptionPanel_FrameRing");
            tri.color = new Color(0.55f, 0.85f, 0.95f, 1f);
            Button trb = tr.GetComponent<Button>(); trb.targetGraphic = tri; trb.transition = Selectable.Transition.None;
            trb.onClick.AddListener(async () =>
            {
                Text line = _homeChatLines[lineIndex];
                if (line == null || string.IsNullOrEmpty(line.text)) return;
                string result = await MyriadOfDragons.UI.ChatTranslation.TranslateAsync(line.text);      // order 3: the Chat language setting drives the request
                if (line != null)
                    line.text = string.IsNullOrEmpty(result)
                        ? StringTable.T("chatsocialpresenter.translation_unavailable", "Translation is not available right now.")
                        : result;
            });
            Image trIcon = MyriadOfDragons.UI.MicroIcons.AddTo(tr.transform, "TranslateIcon", MyriadOfDragons.UI.MicroIcon.Translate, 32f, Vector2.zero, new Vector2(0.5f, 0.5f)); // MS-53: KIT_MICRO_ICONS_V1
            trIcon.rectTransform.sizeDelta = new Vector2(32f, 32f);
            tr.SetActive(false);
            _homeChatTranslate[i] = trb;
            }
        }

        // PM is disabled and has no composer: its deck line sits in the footer, outside the message lines.
        Text pmNote = UISharedFoundation.CreateText(root.transform, "ChatPmNote", HomeCopy.PmDisabled, UITextRole.Body, TextAnchor.MiddleLeft,
            new Color(0.62f, 0.62f, 0.62f), true, new Vector2(400f, 28f));
        pmNote.fontSize = 22;
#if MOD_DEMO_DATA
        pmNote.enabled = false; // DEMO build: no "unavailable" line (D7); real builds keep the fail-closed note
#endif
        pmNote.horizontalOverflow = HorizontalWrapMode.Overflow;
        pmNote.raycastTarget = false;
        RectTransform pr = pmNote.rectTransform;
        pr.anchorMin = new Vector2(0f, 0f); pr.anchorMax = new Vector2(1f, 0f); pr.pivot = new Vector2(0f, 0f);
        pr.offsetMin = new Vector2(12f, 2f); pr.offsetMax = new Vector2(-12f, 28f);

        RefreshHomeChatLines();
    }

    /// <summary>Vanguard hub: the closed-test sandbox exposes each approved activity route as
    /// its own tile. The regular release flags still determine the set when the sandbox is off.</summary>
    private void OpenActivitiesHub()
    {
        EmitFeatureEntry("activities_hub");
        // The hub is a full-screen destination: do not leave Home rails, chat, or bottom
        // navigation composited above its tiles.
        HideHomeForScreen();
        var hubItems = BuildActivitiesHubItems();
        BuildTabHub("ActivitiesHub", hubItems.ToArray(), HomeCopy.ActivitiesTitle);
    }

    /// <summary>MT-59: the tiles of the Activities hub for the current flags (the labels, in order); a test reads it, the hub draws it.</summary>
    public string[] ActivitiesHubLabelsForTests() { var items = BuildActivitiesHubItems(); var labels = new string[items.Count]; for (int i = 0; i < labels.Length; i++) labels[i] = items[i].Item1; return labels; }

    private System.Collections.Generic.List<(string, UnityEngine.Events.UnityAction)> BuildActivitiesHubItems()
    {
        var hubItems = new System.Collections.Generic.List<(string, UnityEngine.Events.UnityAction)>();
        // Owner decision (B): Memory Expedition is hidden in the beta, so it has no Vanguard tile. Owner decision (A): CARGO is the approved Missions screen.
        hubItems.Add((StringTable.T("homepagepresenter.command_circuit", "COMMAND CIRCUIT"), OpenSoloCircuit));
        if (MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Guild) || MyriadOfDragons.Metagame.ReleaseFlags.BetaUnlockAllEnabled) hubItems.Add((StringTable.T("vanguard.guild_expedition", "GUILD EXPEDITION"), OpenGuildExpeditionFromHome));
        if (!TacticalPuzzleLibrary.IsEmpty) hubItems.Add((StringTable.T("homepagepresenter.war_room", "WAR ROOM"), OpenWarRoomFromHome));
        if ((MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled || MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled) && !MyriadOfDragons.UI.GuidedTutorial.Ftue.IsLocked(MyriadOfDragons.UI.GuidedTutorial.Ftue.Feature.Tavern)) { hubItems.Add((StringTable.T("vanguard.missions_cargo", "MISSIONS & CARGO"), OpenMissionsFromHome)); hubItems.Add((StringTable.T("vanguard.cargo", "CARGO"), OpenCargoFromHome)); }      // CR-1567: the Tavern (Missions & Cargo) tile appears after Stage 1-3      // CR-567 (locked by BS and CC13): one route, one label: MISSIONS & CARGO (it opens the Missions screen)      // CC13 2026-11-07: the closed-test sandbox shows Cargo (= the Missions screen) too
        if (MyriadOfDragons.Metagame.ReleaseFlags.VeinRelayVisible) hubItems.Add((StringTable.T("homepagepresenter.vein_relay", "VEIN RELAY"), OpenVeinRelayFromHome));
        if (MyriadOfDragons.Metagame.ReleaseFlags.EmpireDefenseVisible) hubItems.Add((StringTable.T("homepagepresenter.empire_defense", "EMPIRE DEFENSE"), OpenEmpireDefenseFromHome));      // P2606
        if (DemoBuild.Active) hubItems.Add((StringTable.T("vanguard.showcase", "SHOWCASE BATTLE"), OpenShowcaseFromHome));      // CR-804 (P804): demo / closed-test builds only
        return hubItems;
    }

    /// <summary>CR-804 (P804): the Showcase tile: arms the curated 9 v 9 battle and shows the battle canvas (its StartNewMatch consumes the armed flag). Ignored outside a demo / closed-test build.</summary>
    private void OpenShowcaseFromHome()
    {
        GameBootstrap bootstrap = GameBootstrap.Instance;
        if (bootstrap == null || !DemoBuild.Active) return;
        DisarmCircuitBattle();
        currentActiveStage = null; _returnToCampaignAfterBattle = false;
        if (!bootstrap.ArmShowcaseBattle()) return;
        CampaignMapPresenter.CleanupStaleMetagameCanvases();
        if (homeCanvasObj != null) homeCanvasObj.SetActive(false);
        bootstrap.SetBattleCanvasVisible(true);
    }

    // MS-38 (D60): Cargo and Vein Relay are no longer Frontier tabs; the Activities hub opens them through the Frontier section launcher
    // (fail-closed gateway and DEMO labelling stay inside the launcher / shell). Back reopens the Activities hub, so neither is a dead end.
    private void OpenMissionsFromHome()
    {
        EmitFeatureEntry("missions");
        OpenFrontierSectionFromHome(MyriadOfDragons.Frontier.FrontierSectionLauncher.OpenMissions);
    }

    public void OpenCargo() => OpenCargoFromHome();

    private void OpenCargoFromHome()
    {
        // P2600: Cargo IS in the closed beta: the CARGO tile opens the Cargo board (the sandbox's demo Cc10 gateway) through the Frontier section launcher;
        // the MISSIONS & CARGO tile keeps opening the approved UX74 Missions screen.
        EmitFeatureEntry("cargo");
        OpenFrontierSectionFromHome(MyriadOfDragons.Frontier.FrontierSectionLauncher.OpenCargo);
    }

    /// <summary>MT-83: the Frontier player rankings, opened the way the Missions and Vein Relay sections are (the smoke route and the World Map's RANKINGS tab reach the same board).</summary>
    private void OpenRankingsFromHome()
    {
        if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled && !MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled) return;
        EmitFeatureEntry("rankings");
        OpenFrontierSectionFromHome(MyriadOfDragons.Frontier.FrontierSectionLauncher.OpenRankings);
    }

    /// <summary>P2606: the EMPIRE DEFENSE tile (difficulty D1-D3 on the entry, then the board). Back reopens the Activities hub.</summary>
    private void OpenEmpireDefenseFromHome()
    {
        if (!MyriadOfDragons.Metagame.ReleaseFlags.EmpireDefenseVisible) return;      // no click path reaches a hidden screen
        EmitFeatureEntry("empire_defense");
        OpenMetagameShellPresenter<EmpireDefensePresenter>(pass => pass.Initialize(OpenActivitiesHub));
    }

    public void OpenEmpireDefenseForTests() => OpenEmpireDefenseFromHome();

    public void OpenVeinRelay() => OpenVeinRelayFromHome();

    private void OpenVeinRelayFromHome()
    {
        if (!MyriadOfDragons.Metagame.ReleaseFlags.VeinRelayVisible) return;      // MT-59: no click path reaches a hidden screen
        EmitFeatureEntry("vein_relay");
        OpenFrontierSectionFromHome(MyriadOfDragons.Frontier.FrontierSectionLauncher.OpenVeinRelay);
    }

    private void OpenFrontierSectionFromHome(System.Func<GameObject, System.Action, MyriadOfDragons.Frontier.Cc10FrontierPresenter> open)
    {
        if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled && !MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled) return;
        HideHomeForScreen();      // MT-80: one pair for every Frontier section (Missions, Vein Relay, Cargo)
        open(gameObject, OpenActivitiesHub);
    }

    public void OpenActivitiesHubForTests() => OpenActivitiesHub();
    public void OpenWorldMapForTests() => OpenWorldMap();
    public void OpenCargoForTests() => OpenCargo();
    public void OpenVeinRelayForTests() => OpenVeinRelay();
    public void OpenWarRoom() => OpenWarRoomFromHome();
    public void OpenWarRoomFromHomeForTests() => OpenWarRoom();

    private void OpenEmpireExpeditionFromHome()
    {
        EmitFeatureEntry("empire_expedition");
        OpenMetagameShellPresenter<EmpireExpeditionPresenter>(pass => pass.Initialize(
            onBack: () =>
            {
                ShowHomeCanvas();
                RefreshTopHUD();
                SafeDestroy(pass);
            },
#if MOD_DEMO_DATA
            guildBonusQuery: new MyriadOfDragons.Empire.DemoGuildExpeditionBonusQuery()));
#else
            guildBonusQuery: UnavailableGuildExpeditionBonusQuery.Instance));
#endif
    }

    private void OpenGuildExpeditionFromHome()
    {
        EmitFeatureEntry("guild_expedition");
        OpenMetagameShellPresenter<GuildExpeditionPresenter>(pass => pass.Initialize(() =>
        {
            ShowHomeCanvas();
            RefreshTopHUD();
            SafeDestroy(pass);
        }));
    }

    private void OpenWarRoomFromHome()
    {
        if (TacticalPuzzleLibrary.IsEmpty) return; // D158: the route is blocked while the library has zero definitions
        EmitFeatureEntry("war_room");
        OpenMetagameShellPresenter<TacticalPuzzlePresenter>(pass => pass.Initialize(TacticalPuzzleLibrary.AvailablePuzzles(), onExit: () =>
        {
            ShowHomeCanvas();
            RefreshTopHUD();
            SafeDestroy(pass);
        }));
    }

    private GameObject _tabHubObj;

    /// <summary>Shared minimal hub shell for Quests/Events and Collection - a tab strip over a
    /// dimmed backdrop; tapping a tab tears the hub down and opens the real existing presenter
    /// for that tab (unchanged onBack, returns straight to Home, same as every other destination
    /// today). Kept deliberately thin rather than a deep per-hub reimplementation.</summary>
    private void BuildTabHub(string hubName, (string label, UnityEngine.Events.UnityAction action)[] tabs, string title = null)
    {
        if (homeCanvasObj != null) homeCanvasObj.SetActive(false);
        if (_tabHubObj != null) SafeDestroy(_tabHubObj);
        _currentHubName = hubName;
        _hubReturnName = null;
        _hubReturnArmed = false;

        _tabHubObj = new GameObject(hubName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        _tabHubObj.transform.SetParent(transform, false);
        Canvas canvas = _tabHubObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = _tabHubObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = UISharedFoundation.MatchWidthOrHeight;
        CinzelScreenSkin.Attach(_tabHubObj); // MS-24: Cinzel face, 22 px floor

        bool fieldOps = hubName == "ActivitiesHub"; // D64 / WH-23: the Field Operations hub is the approved painted kit, not the plate hub
        if (!fieldOps)
        {
            // Approved world backdrop under the hub (was a flat navy slab), dimmed so the cards stay readable.
            UISharedFoundation.CreateFullscreenBackground(_tabHubObj.transform, "UI/Backdrops/Zihan_City_NO NAMES", UIFrozenTokens.ColorBackground)
                .raycastTarget = false;
            GameObject hubDim = new GameObject("HubDim", typeof(RectTransform), typeof(Image));
            hubDim.transform.SetParent(_tabHubObj.transform, false);
            UISharedFoundation.StretchFull(hubDim.GetComponent<RectTransform>());
            Image hubDimImg = hubDim.GetComponent<Image>();
            hubDimImg.color = new Color(0.02f, 0.03f, 0.05f, 0.55f);
            hubDimImg.raycastTarget = false;

            GameObject header = new GameObject("Header", typeof(RectTransform), typeof(Image));
            header.transform.SetParent(_tabHubObj.transform, false);
            SetScreenRectFromTopLeftPixels(header.GetComponent<RectTransform>(), 0, 0, 1920, 100);
            Image headerBg = header.GetComponent<Image>();
            headerBg.sprite = null;
            headerBg.color = UIFrozenTokens.ColorHeader;
            headerBg.raycastTarget = false;

        }
        UiBackButton.Create(_tabHubObj.transform, CloseTabHub);

        if (fieldOps)
        {
            // Built before the shared Back above is re-raised, so the Back plate stays on top of the kit art.
            ActivitiesHubRevisedKit.Build(_tabHubObj.transform, tabs, PickHubTab, TabHubSubtitle);      // CR-224: the UX41 Revised layout
            _tabHubObj.transform.Find("Btn_Back")?.SetAsLastSibling();
            return;
        }
        // No tab row here: the cards below are the hub's navigation.
        BuildTabHubCards(_tabHubObj.transform, tabs);

        if (!string.IsNullOrEmpty(title))
        {
            // Hub title sits in the header band, right of the shared Back.
            Text hubTitle = UISharedFoundation.CreateText(_tabHubObj.transform, "HubTitle", title, UITextRole.Display, TextAnchor.MiddleLeft,
                HexColor("#F2E5C9"), true, new Vector2(900f, 36f));
            hubTitle.fontSize = 28;
            hubTitle.fontStyle = FontStyle.Bold;
            hubTitle.raycastTarget = false;
            SetScreenRectFromTopLeftPixels(hubTitle.rectTransform, 240, 32, 1680, 68);
        }
    }

    /// <summary>Runs a hub route: the hub is torn down, the hub is remembered as the opener so Back returns to it, then the route opens.</summary>
    private void PickHubTab(UnityEngine.Events.UnityAction action)
    {
        SafeDestroy(_tabHubObj);
        _tabHubObj = null;
        _hubReturnName = _currentHubName;
        _hubReturnArmed = false;
        action();
    }

    private static string TabHubSubtitle(string label)
    {
        switch (label)
        {
            // 2026-09-29: Quests is the only remaining BuildTabHubCards caller (Daily Login/Battle
            // Pass/Permit only - Guild/Circuit/Memory each got their own direct route, and the
            // CollectionHub launcher that used to pass CARDS/SHOP/BAZAAR/VIP here was retired). Those
            // labels' cases were dead (unreachable) and are removed rather than left stale.
            case "DAILY LOGIN": return "Claim today's login reward";
            case "BATTLE PASS": return "Tiers, quests and rewards";
            case "PERMIT": return "Claim your weekly permits";
            case "COMMAND CIRCUIT": return HomeCopy.CommandCircuitSubtitle;
            case "MEMORY EXPEDITION": return HomeCopy.MemoryExpeditionSubtitle;
            case "EMPIRE EXPEDITION": return HomeCopy.EmpireExpeditionSubtitle;
            case "GUILD EXPEDITION": return HomeCopy.GuildExpeditionSubtitle;
            case "WAR ROOM": return HomeCopy.WarRoomSubtitle;
            default: return string.Empty;
        }
    }

    /// <summary>A hub used to open as an empty screen (backdrop, header, a tab strip and nothing else). It now lands on one
    /// large card per destination that runs the SAME action as its tab, so the screen is never a dead end.</summary>
    private void BuildTabHubCards(Transform parent, (string label, UnityEngine.Events.UnityAction action)[] tabs)
    {
        GameObject grid = new GameObject("HubCards", typeof(RectTransform));
        grid.transform.SetParent(parent, false);
        SetScreenRectFromTopLeftPixels(grid.GetComponent<RectTransform>(), 72, 140, 1848, 960);

        int columns = tabs.Length >= 5 ? 4 : tabs.Length == 3 ? 3 : tabs.Length <= 4 ? 2 : 3;
        int rows = (tabs.Length + columns - 1) / columns;
        const float gap = 24f, areaW = 1776f, areaH = 820f;
        float cardW = (areaW - gap * (columns - 1)) / columns;
        float cardH = Mathf.Min(420f, (areaH - gap * (rows - 1)) / rows);
        for (int i = 0; i < tabs.Length; i++)
        {
            (string label, UnityEngine.Events.UnityAction action) tab = tabs[i];
            int col = i % columns, row = i / columns;
            float l = col * (cardW + gap), t = row * (cardH + gap);

            GameObject card = new GameObject("HubCard_" + tab.label, typeof(RectTransform), typeof(Image), typeof(Button));
            card.transform.SetParent(grid.transform, false);
            SetParentLocalRectFromTopLeftPixels(card.GetComponent<RectTransform>(), l, t, l + cardW, t + cardH, areaW, areaH);
            Image img = card.GetComponent<Image>();
            Button btn = card.GetComponent<Button>();
            HomeV3UiLibrary.ApplyNeutralActionButton(btn, img, new Color(0.11f, 0.14f, 0.19f, 0.92f));
            string artName = HubTileArt(tab.label);
            Sprite art = string.IsNullOrEmpty(artName) ? null : Resources.Load<Sprite>("UI/FieldOperations/" + artName);
            if (art != null)
            {
                img.sprite = Resources.Load<Sprite>("UI/FieldOperations/FO_TileFrame_9Patch");
                img.type = Image.Type.Sliced;
                GameObject picture = new GameObject("Art", typeof(RectTransform), typeof(Image));
                picture.transform.SetParent(card.transform, false);
                Image pictureImage = picture.GetComponent<Image>();
                pictureImage.sprite = art;
                pictureImage.preserveAspect = true;
                pictureImage.raycastTarget = false;
                SetLocalNormalisedRect(pictureImage.rectTransform, 0.06f, 0.16f, 0.94f, 0.92f);
            }
            btn.onClick.AddListener(() =>
            {
                SafeDestroy(_tabHubObj);
                _tabHubObj = null;
                _hubReturnName = _currentHubName;
                _hubReturnArmed = false;
                tab.action();
            });
            card.AddComponent<InteractionStateController>().Tier = UIDesignTokens.FrameTier.Tier2Section;

            Text title = UISharedFoundation.CreateText(card.transform, "Title", tab.label, UITextRole.Display,
                TextAnchor.LowerCenter, HexColor("#F2E5C9"), true, new Vector2(cardW - 32f, 60f));
            title.fontSize = 34;
            title.fontStyle = FontStyle.Bold;
            title.raycastTarget = false;
            SetLocalNormalisedRect(title.rectTransform, 0.04f, 0.5f, 0.96f, 0.72f);

            Text sub = UISharedFoundation.CreateText(card.transform, "Subtitle", TabHubSubtitle(tab.label), UITextRole.Body,
                TextAnchor.UpperCenter, HexColor("#CFC3A8"), true, new Vector2(cardW - 32f, 44f));
            sub.fontSize = 24;
            sub.raycastTarget = false;
            SetLocalNormalisedRect(sub.rectTransform, 0.04f, 0.28f, 0.96f, 0.48f);
        }
    }

    private static string HubTileArt(string label)
    {
        if (label == StringTable.T("vanguard.cargo", "CARGO")) return "FO_Tile_Cargo_Picture";
        if (label == StringTable.T("vanguard.missions_cargo", "MISSIONS & CARGO")) return "FO_Tile_EmpireExpedition_Picture";      // CR-567: the merged tile wears the Missions picture
        switch (label)
        {
            case "WAR ROOM": return "FO_Tile_WarRoom_Picture";
            case "COMMAND CIRCUIT": return "FO_Tile_CommandCircuit_Picture";
            case "MEMORY EXPEDITION": return "FO_Tile_MemoryExpedition_Picture";
            case "MISSIONS": return "FO_Tile_EmpireExpedition_Picture";
            case "GUILD EXPEDITION": return "FO_Tile_GuildExpedition_Picture";
            case "CARGO": return "FO_Tile_Cargo_Picture";
            case "VEIN RELAY": return "FO_Tile_VeinRelay_Picture";
            default: return null;
        }
    }

    private int _hubBackCount;
    public int HubBackCountForTests => _hubBackCount;

    private void CloseTabHub()
    {
        if (_tabHubObj == null) return;      // MT-81: a second press while the first is processed (the hub is already gone) does nothing
        SafeDestroy(_tabHubObj);
        _tabHubObj = null;
        _hubReturnName = null;
        _hubBackCount++;
        ShowHomeCanvas();
    }

    /// <summary>Exposed for tests.</summary>
    public void OpenQuestsEventsHubForTests() => OpenQuestsEventsHub();
    public GameObject TabHubObjectForTests => _tabHubObj;

    public void OpenCommandCircuit() => OpenSoloCircuit();

    private void OpenSoloCircuit()
    {
        EmitFeatureEntry("solo_circuit");
        OpenMetagameShellPresenter<SoloCircuitPresenter>(pass => pass.Initialize(SaveManager.SaveData, System.DateTime.UtcNow, () =>
        {
            ShowHomeCanvas();
            RefreshTopHUD();
            SafeDestroy(pass);
        }, OpenCampaignFromHome, StartCommandCircuitBattle));
    }

    private bool _circuitBattleArmed;
    private MyriadOfDragons.Empire.SoloCircuitTrial _circuitBattleTrial;
    private bool _returnToCircuitAfterBattle;

    /// <summary>UX76: a Command Circuit trial's START. Launches an ordinary (non-Campaign, non-tutorial) battle against an AI deck through the same
    /// OnToBattleClicked entry as Home's To Battle (saved-deck gate and Deck Builder redirect included). A WIN of that match clears the trial through the
    /// existing SoloCollectionCircuit.RecordClear rules (once per trial per day, capped, the Circuit bank). Returns false only when no battle could be
    /// started at all (no GameBootstrap). Not the War Room puzzle.</summary>
    public bool StartCommandCircuitBattle(MyriadOfDragons.Empire.SoloCircuitTrial trial)
    {
        GameBootstrap bootstrap = GameBootstrap.Instance;
        if (bootstrap == null) return false;
        MyriadOfDragons.Metagame.CommandCircuitTrialDefinition definition =
            MyriadOfDragons.Metagame.CommandCircuitTrials.For(trial);
        if (definition == null || !bootstrap.IsCommandCircuitTrialBattleConfigValid(definition)) return false;
        DisarmCircuitBattle();
        currentActiveStage = null;      // a stale Campaign stage must never take this win as its own first-clear
        _returnToCampaignAfterBattle = false;
        if (_battleController != null && bootstrap.HasValidConfirmedDeckForNormalBattle())
        {
            _circuitBattleTrial = trial;
            _circuitBattleArmed = true;
            _battleController.OnMatchCompleted += HandleCircuitBattleCompleted;
        }
        _circuitEntering = true;
        try { OnCommandCircuitBattleClicked(definition); } finally { _circuitEntering = false; }
        return true;
    }

    private void OnCommandCircuitBattleClicked(MyriadOfDragons.Metagame.CommandCircuitTrialDefinition definition)
    {
        GameBootstrap bootstrap = GameBootstrap.Instance;
        if (bootstrap != null && !bootstrap.HasValidConfirmedDeckForNormalBattle())
        {
            bootstrap.EnsureApprovedStarterCollectionGranted();
            OpenDeckBuilder(entryStatusMessage: FormatNormalBattleDeckBlockedMessage(ResolveDeckSlotCountForCopy()));
            return;
        }
        if (bootstrap == null) return;

        CampaignMapPresenter.CleanupStaleMetagameCanvases();
        if (homeCanvasObj != null) homeCanvasObj.SetActive(false);
        bootstrap.SetPendingCommandCircuitTrialForNextMatch(definition);
        bootstrap.SetBattleCanvasVisible(true);
    }

    private bool _circuitEntering;      // CR-552: true only while StartCommandCircuitBattle itself enters the battle

    private void DisarmCircuitBattle()
    {
        if (_circuitBattleArmed && _battleController != null) _battleController.OnMatchCompleted -= HandleCircuitBattleCompleted;
        _circuitBattleArmed = false;
    }

    private void HandleCircuitBattleCompleted(MatchResult result)
    {
        DisarmCircuitBattle();
        if (GameBootstrap.Instance != null && GameBootstrap.Instance.IsTutorialMatch) return;
        if (currentActiveStage != null) return;      // a Campaign match took over: not this trial's battle
        _returnToCircuitAfterBattle = true;      // Return-to-city from the result lands back on the Circuit
        if (!result.IsVictory) return;
        PlayerProfile profile = SaveManager.SaveData;
        if (profile == null || profile.soloCircuitProgress == null) return;
        MyriadOfDragons.Empire.SoloCircuitClearResult clear = MyriadOfDragons.Empire.SoloCollectionCircuit.RecordClear(profile.soloCircuitProgress, _circuitBattleTrial, System.DateTime.UtcNow);
        if (clear.Cleared) SaveManager.Save();
    }

    private void OpenGuildHallEntry()
    {
        if (!MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Guild) && !MyriadOfDragons.Metagame.ReleaseFlags.BetaUnlockAllEnabled) return; // MS-59 / CR-424; beta_unlock_all opens the closed-test route
        EmitFeatureEntry("guild_hall");
        OpenMetagameShellPresenter<GuildHallEntryPresenter>(pass => pass.Initialize(() =>
        {
            ShowHomeCanvas();
            RefreshTopHUD();
            SafeDestroy(pass);
        }));
    }

    public void OpenSoloCircuitForTests() => OpenCommandCircuit();
    public void OpenGuildHallEntryForTests() => OpenGuildHallEntry();
    public void OpenShopForTests() => OpenShop();
    public void OpenCollectionForTests() => OpenCollection();

    /// <summary>The merged Permit entry (locked design: "SERVER-KEY and WEEKLY-permit-claim merge
    /// into ONE Quests/Events entry with two labeled sub-states... no player-facing implementation
    /// terminology, no two permanent Home buttons for what's really one logical feature"). Both
    /// sub-states run from this one tab tap: the local scheduled weekly claim, then the
    /// server-authoritative PermitWeekKey screen.</summary>
    private void OpenPermitClaimEntry()
    {
        // MS-35 DUP-17: one visible Permit claim. The local weekly grant already runs silently on Home open
        // (TryAutoClaimWeeklyPermitsOnHomeOpen), so this entry no longer repeats it; CLAIM WEEKLY on the Permit screen is the only claim a player sees.
        OpenPermitWeekKey();
    }

    public void OpenBazaarForTests() => OpenBazaar();
    public void OpenChatSocialForTests() => OpenChatSocial();
    public void OpenMailInboxForTests() => OpenMailInbox();
    public void OpenFriendsForTests() => OpenFriends();
    public void OpenMemoryExpeditionForTests() => OpenMemoryExpedition();
    public void OpenVipSubscriptionForTests() => OpenVipSubscription();
    public void OpenPermitWeekKeyForTests() => OpenPermitWeekKey();
    public void OpenSpellLoadoutPickerForTests() => OpenSpellLoadoutPicker();

    private void OpenMetagameShellPresenter<T>(System.Action<T> initialize) where T : MonoBehaviour
    {
        HideHomeForScreen();      // CC13: the MT-80 pair, so the Back that ends in ShowHomeCanvas rebuilds the Empire the cleanup destroyed

        T presenter = gameObject.GetComponent<T>();
        if (presenter == null) presenter = gameObject.AddComponent<T>();
        initialize(presenter);
    }

    private void OpenBazaar()
    {
        if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled && !MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled) return;
        EmitFeatureEntry("bazaar");
        OpenMetagameShellPresenter<BazaarPresenter>(pass => pass.Initialize(() =>
        {
            // A Bazaar opened from the Shop pushed the Shop as its opener, so Back returns there; otherwise Home.
            SafeDestroy(pass);
            LeaveToOpenerOrHome();
        }));
    }

    private void OpenChatSocial()
    {
        EmitFeatureEntry("chat_social");
        OpenMetagameShellPresenter<ChatSocialPresenter>(pass => pass.Initialize(() =>
        {
            ShowHomeCanvas();
            RefreshTopHUD();
            SafeDestroy(pass);
        }));
    }

    private void OpenMailInbox()
    {
        // D34: every Social screen carries the 3-tab CHAT / MAIL / FRIENDS header, which the Social drawer owns.
        OpenSocialDrawer(SocialDrawerTab.Mail);
    }

    private void OpenFriends()
    {
        // D34 (MS-24): Friends opens inside the Social drawer so it carries the 3-tab CHAT / MAIL / FRIENDS header on the approved Social kit plates.
        OpenSocialDrawer(SocialDrawerTab.Friends);
    }

    public void OpenMemoryExpedition()
    {
        // Owner decision (B): hidden in the beta; no hub tile. Kept as a harmless no-op while the flag is off (callers: EmpirePresenter marker, tests).
        if (!MyriadOfDragons.Metagame.ReleaseFlags.MemoryExpeditionVisible) return;      // MT-59: no click path reaches a hidden screen
        EmitFeatureEntry("memory_expedition");
        OpenMetagameShellPresenter<MemoryExpeditionPresenter>(pass => pass.Initialize(() =>
        {
            ShowHomeCanvas();
            RefreshTopHUD();
            SafeDestroy(pass);
        }));
    }

    private void OpenVipSubscription()
    {
        EmitFeatureEntry("vip_subscription");
        OpenMetagameShellPresenter<VipSubscriptionPresenter>(pass => pass.Initialize(() =>
        {
            SafeDestroy(pass);
            LeaveToOpenerOrHome();
        }));
    }

    private void OpenPermitWeekKey()
    {
        EmitFeatureEntry("permit_week_key");
        OpenMetagameShellPresenter<PermitWeekKeyPresenter>(pass => pass.Initialize(() =>
        {
            SafeDestroy(pass);
            LeaveToOpenerOrHome();
        }));
    }

    private void OpenSpellLoadoutPicker(bool returnToAvatar = false, bool avatarReturnsToEmpire = false)
    {
        MyriadOfDragons.UI.GuidedTutorial.Ftue.MarkSpellsOpened();      // P536: the Spells pulse on Home ends once it is opened
        MyriadOfDragons.UI.GuidedTutorial.Ftue.ShowReopenHint("spells");      // CR-645 (P461)
        EmitFeatureEntry("spell_loadout");
        OpenMetagameShellPresenter<SpellLoadoutPickerPresenter>(pass => pass.Initialize(() =>
        {
            SafeDestroy(pass);
            if (returnToAvatar)
            {
                // Opened from Avatar: Back returns to Avatar (the previous screen), not past it to Home.
                OpenAvatar(avatarReturnsToEmpire);
                return;
            }
            ShowHomeCanvas();
            RefreshTopHUD();
        }));
    }

    private void OpenSettings()
    {
        EmitFeatureEntry("settings");
        CampaignMapPresenter.CleanupStaleMetagameCanvases();      // MT-69: Settings is a popup, so Home stays drawn behind its dim

        SettingsPresenter settings = gameObject.GetComponent<SettingsPresenter>();
        if (settings == null) settings = gameObject.AddComponent<SettingsPresenter>();

        settings.Initialize(
            onBackToHome: () =>
            {
                SafeDestroy(settings);
                LeaveToOpenerOrHome();
            },
            onLogoutCompleted: message =>
            {
                SafeDestroy(settings);
                ReturnToSignIn(message); // MS-45 N-24: the sign-in screen shows the result; Home is torn down
            },
            onReplayTutorial: () =>
            {
                // Existing save: rerun the same tutorial (Story -> the approved Stage 1-1 tutorial battle, via
                // OnStartTutorialClicked's StoryGameplayHandoffAdapter route) with no reset - progression, rewards
                // already claimed and SaveSystem are untouched.
                ShowHomeFromScreen();
                DestroyPresenterNow(settings);
                OnStartTutorialClicked();
            });
    }

    /// <summary>MS-45 N-24: after Log Out the player lands on the Startup / sign-in screen, which shows <paramref name="message"/>; Continue builds a fresh Home.</summary>
    private void ReturnToSignIn(string message)
    {
        _openers.Clear();
        CampaignMapPresenter.CleanupStaleMetagameCanvases();
        GameObject host = gameObject;
        if (_tabHubObj != null) DestroyPresenterNow(_tabHubObj);
        if (homeCanvasObj != null) DestroyPresenterNow(homeCanvasObj);
        StartupSoftLandingPresenter.NoticeForNextShow = message;
        DestroyPresenterNow(this);
        host.AddComponent<StartupSoftLandingPresenter>();
    }

    /// <summary>Exposed for tests: the Settings REPLAY TUTORIAL action.</summary>
    public void ReplayTutorialForTests() => OnStartTutorialClicked();

    private void OpenBattlePass()
    {
        EmitFeatureEntry("battle_pass");
        if (homeCanvasObj != null) homeCanvasObj.SetActive(false);
        CampaignMapPresenter.CleanupStaleMetagameCanvases();

        BattlePassPresenter pass = gameObject.GetComponent<BattlePassPresenter>();
        if (pass == null) pass = gameObject.AddComponent<BattlePassPresenter>();

        pass.Initialize(() =>
        {
            SafeDestroy(pass);
            LeaveToOpenerOrHome();
        });
    }

    private void OpenDailyLoginQuests()
    {
        EmitFeatureEntry("daily_login");
        if (!DailyLoginQuestsPresenter.PopupLayout && homeCanvasObj != null) homeCanvasObj.SetActive(false);      // MT-69: the popup keeps Home drawn behind its dim
        CampaignMapPresenter.CleanupStaleMetagameCanvases();

        DailyLoginQuestsPresenter daily = gameObject.GetComponent<DailyLoginQuestsPresenter>();
        if (daily == null) daily = gameObject.AddComponent<DailyLoginQuestsPresenter>();

        daily.Initialize(() =>
        {
            SafeDestroy(daily);
            LeaveToOpenerOrHome();
        }, null, null, () => // MS-60: no PERMIT entry in Quests (the standalone Permit screen is unreachable)
        {
            // MS-47: GO on an incomplete quest. Every daily quest is a play / win quest, so GO opens the Campaign map (the tutorial first while onboarding is
            // incomplete); the map's own Back returns here.
            SafeDestroy(daily);
            if (IsOnboardingIncomplete()) OnStartTutorialClicked();
            else OpenStoryCampaign(onExit: OpenDailyLoginQuests);
        });
    }

    private void OpenStoryCampaign() => OpenStoryCampaign(onExit: null);

    /// <summary>CC12-MS-WORLDMAP-CAMPAIGN-ROUTE-031: the narrow seam a caller outside Home (World
    /// Map's own "Campaign" button, routed through the EmpirePresenter/Cc10FrontierPresenter
    /// siblings this exact GameObject already carries) uses to reach the real Campaign screen
    /// through Home's own, single, unduplicated battle-launch/match-result/telemetry wiring
    /// (TryLaunchCampaignStage, EmitCampaignMatchTelemetry, GetNextStageId - all unchanged, all
    /// still only ever called from here). The only thing a non-Home caller can customize is where
    /// Campaign's top-level Back goes afterward - everything else about how Campaign opens and
    /// plays is identical to the normal Home -> Campaign/Story route.</summary>

    private void OpenStoryCampaign(System.Action onExit)
    {
        if (campaignOnboardingActive) { OpenStoryCampaignMap(onExit); return; }
        ShowCampaignChapterHub(onExit);
    }

    private void ShowCampaignChapterHub(System.Action onExit)
    {
        if (homeCanvasObj != null) homeCanvasObj.SetActive(false);
        CampaignMapPresenter.CleanupStaleMetagameCanvases();
        if (_campaignChapterHub != null) SafeDestroy(_campaignChapterHub);
        _campaignChapterHub = gameObject.AddComponent<CampaignChapterHubPresenter>();
        _campaignChapterHub.Initialize(SaveManager.SaveData,
            chapter =>
            {
                if (_campaignChapterHub != null) { _campaignChapterHub.Close(); SafeDestroy(_campaignChapterHub); _campaignChapterHub = null; }
                OpenStoryCampaignMap(onExit, chapter + "-1");
            },
            () =>
            {
                if (_campaignChapterHub != null) { _campaignChapterHub.Close(); SafeDestroy(_campaignChapterHub); _campaignChapterHub = null; }
                if (onExit != null) onExit(); else { ShowHomeCanvas(); RefreshTopHUD(); }
            });
    }

    private void OpenStoryCampaignMap(System.Action onExit, string initialStageId = null)
    {
        EmitFeatureEntry("campaign");
        MyriadOfDragons.Metagame.FunnelTelemetryServices.Record(MyriadOfDragons.Metagame.FunnelSteps.CampaignOpen);      // MT-36 funnel
        if (homeCanvasObj != null) homeCanvasObj.SetActive(false);
        CampaignMapPresenter.CleanupStaleMetagameCanvases();

        CampaignMapPresenter campaign = gameObject.GetComponent<CampaignMapPresenter>();
        if (campaign == null)
        {
            campaign = gameObject.AddComponent<CampaignMapPresenter>();
        }

        campaign.Initialize(
            onBackToHome: () =>
            {
                _returnToCampaignAfterBattle = false;
                if (campaign != null) SafeDestroy(campaign);
                if (onExit != null)
                {
                    onExit();
                }
                else
                {
                    ShowCampaignChapterHub(null);
                }
            },
            onLaunchBattle: (stageData) => TryLaunchCampaignStage(stageData, campaign),
            onGateBlocked: () =>
            {
                // Same real navigation the deck-blocked launch already gets (auto-opens Deck Builder):
                // a Chapter 2 attempt the Gate cannot yet allow routes straight to the real Empire
                // screen, where the Gate row now explains exactly what is missing, rather than
                // leaving the player stranded on Campaign with only a static message.
                campaign.TeardownMapForBattle();
                // DestroyImmediate, not the deferred SafeDestroy: Empire's own Back can return here
                // (OpenStoryCampaign again) within the next couple of frames - see
                // TryLaunchCampaignStage's deck-blocked branch for the identical, already-fixed race.
                if (Application.isPlaying) DestroyImmediate(campaign);
                else SafeDestroy(campaign);
                OpenEmpire(returnToCampaignOnBack: true);
                gameObject.GetComponent<EmpirePresenter>()?.HighlightGateAndOpen();      // CR-194b: the Gate opens, with a caption
            },
            initialStageId: initialStageId ?? (campaignOnboardingActive ? "1-1" : null)
        );
        BindFirstSessionCampaign(campaign);      // CR-515

        if (campaignOnboardingActive)
        {
            // Deck Builder writes the shared profile while GameBootstrap remains alive. Refresh
            // that production snapshot before choosing the Campaign onboarding copy, otherwise
            // the player returns from a confirmed deck to stale "build and confirm" guidance.
            GameBootstrap.Instance?.RefreshProfileFromSave();
            PlayerProfile onboardingProfile = SaveManager.SaveData;
            GameBootstrap onboardingBootstrap = GameBootstrap.Instance;
            if (onboardingBootstrap != null && !onboardingBootstrap.HasValidConfirmedDeckForNormalBattle())
                campaign.SetOnboardingGuidance(CampaignOnboardingDeckCopy);
            else if (onboardingProfile != null && onboardingProfile.claimedStageRewardIds != null
                     && onboardingProfile.claimedStageRewardIds.Contains("1-1"))
                campaign.SetOnboardingGuidance(CampaignOnboardingOrderCopy + " " + CampaignOnboardingGateCopy);
            else
                campaign.SetOnboardingGuidance(CampaignOnboardingDeckCopy);
        }
    }

    /// <summary>The exact required player-facing text for each way a Campaign launch can block
    /// (Campaign launch feedback contract, requirement 2) - one source of truth so the Campaign
    /// map's status surface and the Deck Builder redirect never drift apart from each other or
    /// from what LaunchCampaignStage/TryLaunchCampaignStage actually checks.</summary>
    /// <summary>Exact Campaign→Deck redirect copy when Barracks still grants the L1 default (10).
    /// EditMode contracts assert this literal; live redirects use <see cref="FormatDeckBlockedMessage"/>.</summary>
    public static string DeckBlockedMessage =>
        $"Build and confirm a deck before launching a Campaign stage. {DeckCapacityHint()}";

    private static string DeckCapacityHint()
    {
        PlayerProfile profile = SaveManager.SaveData;
        int level = profile?.Empire?.BarracksLevel ?? 1;
        int slots = profile?.Empire?.DeckSlotCount > 0 ? profile.Empire.DeckSlotCount : PlayerEmpireData.DeckSlotsForBarracksLevel(level);
        return PlayerEmpireData.TryGetNextDeckSlotMilestone(level, out int milestone, out _)
            ? $"Cards selected 0 / {slots}; next slot at Barracks Lv {milestone}."
            : $"Cards selected 0 / {slots}.";
    }

    public static string FormatDeckBlockedMessage(int deckSlots) =>
        $"Build and confirm a {deckSlots}-card deck before launching a Campaign stage.";

    public static string FormatNormalBattleDeckBlockedMessage(int deckSlots) =>
        $"Build and confirm a {deckSlots}-card deck before normal Battle.";

    /// <summary>Live Barracks Deck Slots for player-facing copy (falls back to L1 Barracks slots).</summary>
    public static int ResolveDeckSlotCountForCopy()
    {
        PlayerProfile profile = SaveManager.SaveData;
        if (profile == null)
            return PlayerEmpireData.DeckSlotsForBarracksLevel(1);

        profile.ApplyDataToEmpire();
        int slots = profile.Empire != null ? profile.Empire.DeckSlotCount : 0;
        return slots > 0 ? slots : PlayerEmpireData.DeckSlotsForBarracksLevel(1);
    }
    /// <summary>Campaign launch Stamina gate — copy tracks <see cref="GameBootstrap.CampaignStaminaCostPerAttempt"/>.</summary>
    public static string StaminaBlockedMessage =>
        $"Need {GameBootstrap.CampaignStaminaCostPerAttempt} Stamina to launch this stage.";
    public static string LockedBlockedMessage => StringTable.T("homepagepresenter.this_stage_is_locked_complete_the_pr", "This stage is locked. Complete the previous stage first.");
    public static string InvalidConfigBlockedMessage => StringTable.T("homepagepresenter.this_stage_cannot_launch_because_its", "This stage cannot start because its battle setup is not valid.");
    public static string GateBlockedMessage => StringTable.T("homepagepresenter.this_chapter_requires_a_higher_gate", "This chapter requires a higher Gate level. Upgrade Gate on the Empire screen to proceed.");

    /// <summary>
    /// The real Campaign-stage launch gate, in the exact required order (Campaign stamina-entry
    /// contract, requirement 2): stage battle-configuration validity, stage unlock, a confirmed
    /// player deck, then the Stamina cost - each one must already be true before the next check
    /// even runs, and Stamina is spent only once every earlier prerequisite has passed. Any
    /// failure blocks the launch completely safely (requirement 3): Battle is never revealed
    /// (OnToBattleClicked/SetBattleCanvasVisible is never reached), no campaign context is
    /// created (currentActiveStage/SetPendingCampaignStageForNextMatch untouched), and nothing is
    /// spent.
    ///
    /// Campaign launch feedback contract: the caller (CampaignMapPresenter's Launch button) needs
    /// to know WHAT happened to render the right player-facing text, so this now returns a
    /// CampaignLaunchOutcome instead of relying on Debug.Log (requirement 6) - Debug.Log here is
    /// diagnostic only, never the player's actual feedback. The one exception with its own
    /// explicit routing is a missing/invalid deck (requirement 3): this method itself closes the
    /// Campaign map and opens the existing Deck Builder with the exact required message, rather
    /// than leaving that to the caller - there is nothing useful left to show on the Campaign map
    /// in that case.
    ///
    /// Stage unlock is read directly from PlayerProfile.unlockedStageIds - the same sole
    /// authority CampaignMapPresenter.RefreshStageUnlockStatus itself reads from - rather than
    /// requiring a live CampaignMapPresenter instance, so this gate has exactly one source of
    /// truth and no second unlock-tracking system.
    ///
    /// Extracted from OpenStoryCampaign's own onLaunchBattle callback into a named method so a
    /// test can drive the real gate directly - EditMode cannot click through
    /// CampaignMapPresenter's UI (its Launch Battle button) to reach it otherwise.
    /// </summary>
    private CampaignLaunchOutcome TryLaunchCampaignStage(CampaignStageData stageData, CampaignMapPresenter campaign)
    {
        GameBootstrap bootstrap = GameBootstrap.Instance;
        if (bootstrap == null)      // CR-360: every check below is `bootstrap != null &&`; with none the map was torn down and Battle never opened
        {
            Debug.LogWarning("[Battle] WARN TryLaunchCampaignStage(" + (stageData != null ? stageData.stageId : "null") + "): GameBootstrap.Instance is null; launch refused");
            return CampaignLaunchOutcome.BlockedInvalidConfig;
        }
        Debug.Log("[Battle] campaign launch requested for stage " + (stageData != null ? stageData.stageId : "null"));
        if (stageData == null || !CampaignMapPresenter.IsStageWithinChapterCap(stageData.stageId))
            return CampaignLaunchOutcome.BlockedByGate;

        // Campaign-stage battle-configuration contract, requirement 9: an invalid/missing stage
        // battle config must block launch safely, before Battle is ever revealed and before the
        // Campaign map itself is torn down - never a silent fallback deck.
        if (bootstrap != null && !bootstrap.IsCampaignStageBattleConfigValid(stageData))
        {
            return CampaignLaunchOutcome.BlockedInvalidConfig;
        }

        RollDailyQuestDayBeforePlay();   // before the match, so its win counts toward today's objectives
        PlayerProfile profile = SaveManager.SaveData;
        if (profile?.unlockedStageIds == null || !profile.unlockedStageIds.Contains(stageData.stageId))
        {
            return CampaignLaunchOutcome.BlockedLocked;
        }

        // Block W: Gate is necessary but not sufficient (EMPIRE_SCHEMA_LOCK) - stage unlock alone
        // no longer means Campaign will actually launch. Checked after stage-unlock (a locked
        // stage must always block first, regardless of Gate) and before the deck/Stamina checks.
        if (CampaignMapPresenter.TryParseStageChapter(stageData.stageId, out int chapter)
            && !PlayerEmpireData.IsCampaignChapterAllowedByGate(profile.gateLevel, chapter))
        {
            return CampaignLaunchOutcome.BlockedByGate;
        }

        if (bootstrap != null && !bootstrap.HasValidConfirmedDeckForNormalBattle())
        {
            // Requirement 3: routed directly to Deck Builder with its own existing status
            // surface - the player is never stranded on a now-meaningless Campaign map.
            bootstrap.EnsureApprovedStarterCollectionGranted();
            if (campaign != null)
            {
                campaign.TeardownMapForBattle();
                // DestroyImmediate, not the usual deferred SafeDestroy: the onboarding/Deck Builder redirect can
                // return here (OpenDeckBuilder's own onBackToHome -> OpenStoryCampaign) within the same or the
                // next couple of frames - a deferred Destroy() had not always applied by then, so
                // OpenStoryCampaign's own gameObject.GetComponent<CampaignMapPresenter>() reuse check found and
                // re-Initialize()'d this same component just before Unity's still-queued Destroy() removed it out
                // from under that fresh state, leaving Campaign absent when the player backed out of Deck
                // Builder. Component-only, not the canvas GameObject - matches this project's established
                // DestroyImmediate-in-Play-Mode exception (see StartupSoftLandingPresenter.OnContinuePressed's own
                // comment) for exactly this "must not survive into the very next synchronous step" case.
                if (Application.isPlaying) DestroyImmediate(campaign);
                else SafeDestroy(campaign);
            }
            OpenDeckBuilder(entryStatusMessage: FormatDeckBlockedMessage(ResolveDeckSlotCountForCopy()), returnToCampaignOnBack: true);
            return CampaignLaunchOutcome.BlockedNoDeck;
        }

        // Campaign stamina-entry contract, requirement 1/2/3: exactly 1 Stamina, spent only now
        // that every earlier prerequisite is confirmed valid - CurrencyManager (via GameBootstrap.
        // TrySpendCampaignStaminaForAttempt) is the sole stamina authority, requirement 9.
        if (bootstrap != null && !bootstrap.TrySpendCampaignStaminaForAttempt())
        {
            return CampaignLaunchOutcome.BlockedInsufficientStamina;
        }

        currentActiveStage = stageData;
        _returnToCampaignAfterBattle = true;
        Debug.Log($"Launching Battle for Stage {stageData.stageId}: {stageData.title}");
        if (campaign != null)
        {
            campaign.TeardownMapForBattle();
            SafeDestroy(campaign);
        }
        OnToBattleClicked(stageData);
        return CampaignLaunchOutcome.Launched;
    }

    /// <summary>Launches the stage that follows <paramref name="currentStageId"/> (order: CampaignMapPresenter.GetNextStageId), through the
    /// same TryLaunchCampaignStage path as the Campaign map's Launch Battle - unlock, Gate, confirmed deck, Stamina and config rules are
    /// unchanged. Returns true only when the battle was launched; returns false and does nothing when there is no next stage, it is not
    /// unlocked, its chapter is gated, there is no confirmed deck, or the launch is otherwise blocked (so no Deck Builder / Empire redirect fires).</summary>
    public bool TryLaunchNextCampaignStage(string currentStageId)
    {
        if (ReleaseFlags.TutorialEncountersV2Enabled
            && MyriadOfDragons.Battle.TutorialRoute.IsRouteStage(currentStageId))
        {
            string routeNextId = MyriadOfDragons.Battle.TutorialRoute.NextStage(currentStageId);
            if (!string.IsNullOrEmpty(routeNextId))
            {
                CampaignStageData routeNext = CampaignMapPresenter.GetStageForTests(routeNextId);
                if (routeNext == null) return false;
                PlayerProfile routeProfile = SaveManager.SaveData;
                if (routeProfile == null || routeProfile.unlockedStageIds == null
                    || !routeProfile.unlockedStageIds.Contains(routeNextId)) return false;

                GameBootstrap routeBootstrap = GameBootstrap.Instance;
                if (routeBootstrap == null) return false;
                // Keep the result overlay's campaign-stage attribution on the same stage
                // while the route encounter uses its deterministic tutorial decks.
                routeBootstrap.SetPendingCampaignStageForNextMatch(routeNext);
                routeBootstrap.StartApprovedTutorialBattle(false, routeNextId);
                return true;
            }
        }

        string nextId = CampaignMapPresenter.GetNextStageId(currentStageId);
        if (string.IsNullOrEmpty(nextId)) return false;
        CampaignStageData next = CampaignMapPresenter.GetStageForTests(nextId);
        if (next == null) return false;

        PlayerProfile profile = SaveManager.SaveData;
        if (profile?.unlockedStageIds == null || !profile.unlockedStageIds.Contains(nextId)) return false;
        if (CampaignMapPresenter.TryParseStageChapter(nextId, out int chapter)
            && !PlayerEmpireData.IsCampaignChapterAllowedByGate(profile.gateLevel, chapter)) return false;
        GameBootstrap bootstrap = GameBootstrap.Instance;
        if (bootstrap != null && !bootstrap.HasValidConfirmedDeckForNormalBattle()) return false;

        return TryLaunchCampaignStage(next, null) == CampaignLaunchOutcome.Launched;
    }

    /// <summary>Exposed for tests: EditMode cannot click through CampaignMapPresenter's Launch
    /// Battle button, so this is the only way to exercise the real launch gate (stage config,
    /// stage unlock, confirmed deck, Stamina spend, in that exact order) without reimplementing
    /// it. campaignPresenterOrNull mirrors the real call site's own CampaignMapPresenter
    /// reference, purely so it can be torn down on a successful launch exactly as production
    /// does - passing null (no live map to destroy) does not skip or weaken any of the checks
    /// above, all of which read PlayerProfile/GameBootstrap state directly.</summary>
    public CampaignLaunchOutcome LaunchCampaignStageForTests(CampaignStageData stageData, CampaignMapPresenter campaignPresenterOrNull = null) =>
        TryLaunchCampaignStage(stageData, campaignPresenterOrNull);

    private void OpenDeckBuilder(string entryStatusMessage = null, bool returnToCampaignOnBack = false, bool startOnFormation = false, bool reconcileHomeOnBack = false)
    {
        EmitFeatureEntry("deck_builder");
        MyriadOfDragons.UI.GuidedTutorial.Ftue.ShowReopenHint(startOnFormation ? "formation" : "deck");      // CR-645 (P461): the hint repeats when Deck / Formation are reopened
        if (homeCanvasObj != null) homeCanvasObj.SetActive(false);
        CampaignMapPresenter.CleanupStaleMetagameCanvases();

        DeckBuilderPresenter deckBuilder = gameObject.GetComponent<DeckBuilderPresenter>();
        if (deckBuilder == null) deckBuilder = gameObject.AddComponent<DeckBuilderPresenter>();

        // MS-45 N-51: a Deck Builder reached from a Campaign launch pushes Campaign as its opener, so Back (also after the CARDS hop and back) returns there;
        // everything else goes to whichever screen opened it, else Home. campaignOnboardingActive no longer forces Back to Campaign.
        if (returnToCampaignOnBack)
        {
            _openers.Clear();
            PushOpener(() => OpenStoryCampaign());
        }

        deckBuilder.Initialize(
            onBackToHome: () =>
            {
                SaveManager.Save();
                deckBuilder.TeardownUI();
                SafeDestroy(deckBuilder);
                if (reconcileHomeOnBack)
                {
                    _openers.Clear();
                    ShowHomeFromScreen();
                    RedirectHomeHubToEmpire(true); // WH-220: direct Lineup smoke entry must rebuild Empire before its Home assertion.
                }
                else LeaveToOpenerOrHome(); // BACK-9: whichever screen opened the Deck Builder / Collection pair (Campaign, Shop, Home...)
            },
            entryStatusMessage: entryStatusMessage,
            onOpenCollection: () =>
            {
                deckBuilder.TeardownUI();
                SafeDestroy(deckBuilder);
                OpenCollection();
            },
            // MS-41 (D64): the FORMATION tab is an embedded preview board; no battle launcher, so no formation opener is passed.
            startOnFormation: startOnFormation
        );
    }

    /// <summary>Stable public smoke/tutorial entry for the Cards host's LINEUP tab.</summary>
    public void OpenLineup() => OpenDeckBuilder(startOnFormation: true, reconcileHomeOnBack: true);

    private void OpenCollection()
    {
        EmitFeatureEntry("collection");
        if (homeCanvasObj != null) homeCanvasObj.SetActive(false);
        CampaignMapPresenter.CleanupStaleMetagameCanvases();

        CollectionPresenter collection = gameObject.GetComponent<CollectionPresenter>();
        if (collection == null) collection = gameObject.AddComponent<CollectionPresenter>();

        collection.Initialize(
            onBackToHome: () =>
            {
                SaveManager.Save();
                collection.TeardownUI();
                SafeDestroy(collection);
                LeaveToOpenerOrHome(); // BACK-9: the opener (Shop...) or Home. Collection and Deck Builder are peer tabs: switching never pushes.
            },
            onOpenDeckBuilder: () =>
            {
                collection.TeardownUI();
                SafeDestroy(collection);
                OpenDeckBuilder();
            },
            onOpenFormation: () =>
            {
                // D44: the FORMATION tab shows the deck summary first; its OPEN FORMATION button is the launcher into the existing formation screen.
                collection.TeardownUI();
                SafeDestroy(collection);
                OpenDeckBuilder(startOnFormation: true);
            }
        );
    }

    private void OpenShop() => OpenShop(false);

    /// <summary>Opens the Shop on PACKS (<paramref name="staminaRefills"/> false) or on STAMINA REFILLS (true), through the Shop's category seam.</summary>
    private void OpenShop(bool staminaRefills)
    {
        EmitFeatureEntry("shop");
        if (homeCanvasObj != null) homeCanvasObj.SetActive(false);
        CampaignMapPresenter.CleanupStaleMetagameCanvases();

        ShopPresenter shop = gameObject.GetComponent<ShopPresenter>();
        if (shop == null) shop = gameObject.AddComponent<ShopPresenter>();

        shop.Initialize(
            profile: SaveManager.SaveData,
            onBackToHome: () =>
            {
                SaveManager.Save();
                shop.TeardownUI();
                SafeDestroy(shop);
                LeaveToOpenerOrHome();
            },
            // BACK-3/7/9: every screen the Shop opens returns to the Shop (pack open > Collection, Bazaar, VIP).
            onOpenCollection: () =>
            {
                shop.TeardownUI();
                SafeDestroy(shop);
                PushOpener(() => OpenShop(staminaRefills));
                OpenCollection();
            },
            onOpenBazaar: () =>
            {
                shop.TeardownUI();
                SafeDestroy(shop);
                PushOpener(() => OpenShop(staminaRefills));
                OpenBazaar();
            }
            // MS-60: no onOpenPermit; the EVOLUTION PERMIT panel in SUPPLIES claims in place (the standalone EXPEDITION PERMIT screen is unreachable).
        );
        shop.SelectCategoryForTests(staminaRefills);
    }

    private void RefreshTopHUD()
    {
        RefreshHomeBanner();
        RefreshRailBadges();
        if (SaveManager.SaveData == null) return;
        if (goldHudText != null) { goldHudText.text = FormatHudValue(SaveManager.SaveData.gold); HomeArtBoundLayout.FitValueToSlot(goldHudText, HomeArtBoundLayout.GoldText, HomeArtBoundLayout.HudValueFontSize, HomeArtBoundLayout.HudValueFontFloor); }
        if (gemsHudText != null) { gemsHudText.text = FormatHudValue(MyriadOfDragons.Purchasing.WalletServices.DisplayedWith(SaveManager.SaveData.gems)); HomeArtBoundLayout.FitValueToSlot(gemsHudText, HomeArtBoundLayout.GemsText, HomeArtBoundLayout.HudValueFontSize, HomeArtBoundLayout.HudValueFontFloor); }
        if (materialsHudText != null) { materialsHudText.text = WalletFormat.Number(SaveManager.SaveData.constructionMaterials); HomeArtBoundLayout.FitValueToSlot(materialsHudText, HomeArtBoundLayout.MaterialsText, HomeArtBoundLayout.HudValueFontSize, HomeArtBoundLayout.HudValueFontFloor); }
        if (energyHudText != null) { energyHudText.text = WalletFormat.Stamina(SaveManager.SaveData.stamina, SaveManager.SaveData.maxStamina); HomeArtBoundLayout.FitValueToSlot(energyHudText, HomeArtBoundLayout.StaminaText, HomeArtBoundLayout.HudValueFontSize, HomeArtBoundLayout.HudValueFontFloor); }

        if (avatarIdentityText != null)
        {
            PlayerProfile profile = SaveManager.SaveData;
            profile.ApplyDataToEmpire();
            avatarIdentityText.text =
                $"Avatar L{Mathf.Max(1, profile.avatarLevel)}";
        }
    }

    /// <summary>
    /// First-time normal-battle entry contract: gated on the same saved-deck validation
    /// GameBootstrap.StartNewMatch itself relies on (HasValidConfirmedDeckForNormalBattle wraps
    /// its own TryBuildSavedPlayerDeck - no second validator here). A missing/invalid/incomplete
    /// deck must never reveal an empty/blocked normal Battle; it opens the existing Deck Builder
    /// instead, ensuring a fresh player already owns the approved starter cards first (via the
    /// existing tutorial entitlement grant, exposed read-only for this call site - not a new
    /// grant path) so they have something to build a deck from. A valid confirmed deck falls
    /// through to the unchanged normal Battle entry route below.
    ///
    /// campaignStage: null for the ordinary Home "To Battle" tile (its own Button.onClick still
    /// calls this with no arguments - requirement 4, completely unchanged). Non-null only when
    /// OpenStoryCampaign's onLaunchBattle callback invokes this after already confirming the
    /// stage's battle configuration resolves (IsCampaignStageBattleConfigValid) - attaching it to
    /// GameBootstrap via SetPendingCampaignStageForNextMatch is the one handoff point into the
    /// existing Battle startup path (requirement 6: no second, parallel battle system).
    /// </summary>
    private void OnToBattleClicked(CampaignStageData campaignStage = null)
    {
        if (!_circuitEntering) DisarmCircuitBattle();      // CR-552: any other battle entry (Home To Battle, a Campaign stage) must not inherit an armed Circuit trial from a battle that was never finished: a later win would be recorded as that trial's clear
        GameBootstrap bootstrap = GameBootstrap.Instance;
        if (bootstrap != null && !bootstrap.HasValidConfirmedDeckForNormalBattle())
        {
            bootstrap.EnsureApprovedStarterCollectionGranted();
            OpenDeckBuilder(entryStatusMessage: FormatNormalBattleDeckBlockedMessage(ResolveDeckSlotCountForCopy()));
            return;
        }

        if (bootstrap == null)      // CR-360: with no GameBootstrap the old code hid Home and then did nothing: a blank sky
        {
            Debug.LogWarning("[Battle] WARN OnToBattleClicked: GameBootstrap.Instance is null; staying on Home");
            return;
        }
        Debug.Log("[Battle] Transitioning to Battle (stage " + (campaignStage != null ? campaignStage.stageId : "none") + ")");
        CampaignMapPresenter.CleanupStaleMetagameCanvases();
        if (homeCanvasObj != null)
        {
            homeCanvasObj.SetActive(false);
        }

        bootstrap?.SetPendingCampaignStageForNextMatch(campaignStage);
        bootstrap?.SetBattleCanvasVisible(true);
    }

    /// <summary>The approved, already-authored Chapter 1 opening Story (StoryDatabase "intro_prologue"). Its copy is
    /// used as authored; nothing here writes new Story text.</summary>
    public const string TutorialOpeningStoryId = "intro_prologue";

    private bool tutorialStoryPending;

    /// <summary>Exposed for tests: true from Start Tutorial until the opening Story hands off to Formation.</summary>
    public bool TutorialStoryPendingForTests => tutorialStoryPending;
    public bool CampaignOnboardingActiveForTests => campaignOnboardingActive;
    public string LastCompletedCampaignStageForTests => lastCompletedCampaignStageId;

    /// <summary>Exposed for tests: the Start Tutorial action itself.</summary>
    public void StartTutorialForTests() => OnStartTutorialClicked();

    private StoryGameplayHandoffAdapter _tutorialHandoffAdapter;

    /// <summary>The one adapter the opening Story hands off through, or null before the opening starts. FR subscribes to its
    /// StoryCompleted event for Formation / first battle; Home never creates a second adapter.</summary>
    public StoryGameplayHandoffAdapter StoryHandoffAdapter => _tutorialHandoffAdapter;

    /// <summary>Raised once when the opening Story completes (natural end, Skip or Reduced Motion all converge on the adapter's
    /// single completion gate). Navigation is not performed here: FR consumes this for Formation / the first battle.</summary>
    public event System.Action TutorialStoryCompleted;

    /// <summary>Exposed for tests: the real StoryGameplayHandoffAdapter this entry point uses,
    /// or null before the first Start Tutorial tap.</summary>
    public StoryGameplayHandoffAdapter TutorialHandoffAdapterForTests => _tutorialHandoffAdapter;

    /// <summary>MS-CC11-004: production onboarding entry point. The approved opening Story hands
    /// off through the approved StoryGameplayHandoffAdapter (AE-owned bridge) straight into the
    /// real, existing Campaign Stage 1-1 entry (BeginCampaignOnboarding -> OpenStoryCampaign,
    /// unchanged) - never directly into GameBootstrap's offline scripted tutorial battle. The
    /// adapter's own exactly-once guard (_completionAccepted/_gameplayLaunched) is Story
    /// completion's single continuation path, so Continue, Skip and Reduced Motion (all three
    /// already converge on StoryOverlayPresenter.EndSequence, the one place PlaySequence's
    /// callback ever fires) can never double-enter Campaign. From there, the normal deck gate,
    /// stage launch, Battle, reward, unlock, and Save paths remain authoritative and unchanged -
    /// exactly the same as every other Campaign entry point (the Campaign world tile once
    /// onboarding is complete, and every per-stage Story -> AttemptLaunch(stage) launch).</summary>
    private void OnStartTutorialClicked()
    {
        MyriadOfDragons.Metagame.FunnelTelemetryServices.Record(MyriadOfDragons.Metagame.FunnelSteps.TutorialStep, "opening_story_start");      // MT-37 funnel
        // One Story per tap: a second tap while it plays is ignored. A stale flag (Story host destroyed without a
        // completion) never blocks a later tap.
        if (tutorialStoryPending && GameObject.Find("StoryOverlayHost") != null) return;

        if (_tutorialHandoffAdapter == null)
        {
            _tutorialHandoffAdapter = gameObject.AddComponent<StoryGameplayHandoffAdapter>();
            _tutorialHandoffAdapter.StoryCompleted += () => TutorialStoryCompleted?.Invoke();
        }
        // MS no longer routes Story completion into Campaign Stage 1-1 itself. The adapter gets a non-null (so its exactly-once
        // gate holds) no-route continuation, and the completed Story is published on TutorialStoryCompleted for FR to consume
        // (Formation / first battle). Nothing here opens Campaign or Battle.
        _tutorialHandoffAdapter.Initialize(OnStoryHandoffAccepted);

        StorySequence opening = StoryDatabase.GetSequence(TutorialOpeningStoryId);
        if (opening == null || opening.lines == null || opening.lines.Count == 0)
        {
            _tutorialHandoffAdapter.AcceptStoryCompletion();
            return;
        }

        tutorialStoryPending = true;
        StoryOverlayPresenter.PlaySequence(opening, OnTutorialStoryCompleted);
    }

    /// <summary>The adapter's continuation: deliberately empty - the single completion event is the consumer seam.</summary>
    private void OnStoryHandoffAccepted() { BeginCampaignOnboarding(); }      // CR-1571 (P1571 item 1): the opening story hands off into the Campaign Stage 1-1 entry (deck gate, stage, battle); no scripted tutorial battle

    /// <summary>Exposed for tests / downstream consumers: the former Story continuation, Campaign Stage 1-1 onboarding entry.
    /// Story completion no longer calls this; a consumer of TutorialStoryCompleted decides what follows.</summary>
    public void EnterCampaignOnboardingForTests() => BeginCampaignOnboarding();

    private void OnTutorialStoryCompleted()
    {
        if (!tutorialStoryPending) return;   // exactly-once handoff (Story also guards its own completion)
        tutorialStoryPending = false;
        MyriadOfDragons.Metagame.FunnelTelemetryServices.Record(MyriadOfDragons.Metagame.FunnelSteps.TutorialStep, "opening_story_done");      // MT-37 funnel
        if (this == null) return;            // Home was torn down while the Story played
        PlayerProfile seenProfile = SaveManager.SaveData;
        if (seenProfile != null)
        {
            // MS-45 N-15: Skip and natural completion both land here, so onboarding is persisted exactly once, before the handoff.
            seenProfile.MarkChapterSeen(TutorialOpeningStoryId);
            SaveManager.Save();
        }
        _tutorialHandoffAdapter?.AcceptStoryCompletion();
    }

    /// <summary>The real Campaign Stage 1-1 entry a fresh tutorial run hands off into via
    /// StoryGameplayHandoffAdapter. Restored under MS-CC11-004 (previously removed under
    /// MS-BETA-FLOW-CLOSURE, which routed Start Tutorial directly into GameBootstrap's offline
    /// scripted tutorial battle instead - that direction is now explicitly forbidden).</summary>
    private void BeginCampaignOnboarding()
    {
        Debug.Log("Starting connected Campaign onboarding at Stage 1-1...");
        campaignOnboardingActive = true;
        lastCompletedCampaignStageId = null;
        // A fresh tutorial entry must not inherit a stage selected by an earlier Campaign or
        // Battle session. This is local attribution state only; SaveSystem progression remains
        // authoritative and is not reset here.
        currentActiveStage = null;
        OpenStoryCampaign();
    }
}

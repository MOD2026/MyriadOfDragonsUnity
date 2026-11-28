using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Frontier
{
    /// <summary>
    /// CC10 presentation shell (legacy uGUI, procedural, landscape 1920x1080). Input and display
    /// only: every button forwards to <see cref="Cc10FrontierClient.ExecuteAsync"/> and the screen
    /// re-renders from the server snapshot. No runtime art is bound - none is APPROVED-RUNTIME for
    /// any CC10 screen yet (UIUX/AD gate; see docs/CC10_PHASE1_READINESS_AUDIT_2026-09-27.md §2),
    /// so surfaces are flat panels only.
    /// </summary>
    public sealed partial class Cc10FrontierPresenter : MonoBehaviour
    {
        public const float MinTouch = 64f;
        private const float RefW = 1920f, RefH = 1080f;
        private const float TabH = 64f, RowH = 96f;
        /// <summary>Top of the header controls: the approved safe area starts at y=32 (48,32,1824,1016).</summary>
        public const float HeaderY = 32f;

        public static IReadOnlyList<string> SectionOrderForTests => SectionOrder;
        /// <summary>D60: the Frontier hub shows SIX tabs. Every other section stays selectable through SelectSection (Guild Research / Guild Rankings
        /// from the Guild Landing, Territory from Guild Management, Individual Research from the Empire Academy, Cargo / Vein Relay from the
        /// Activities hub) but is not listed here.</summary>
        private static readonly string[] SectionOrder =
        {
            // D79: THREE tabs. Tavern is a strip on top of Missions, NPC spots are markers on the World Map and Journal is a RECENT RESULTS strip
            // under Missions; those sections stay selectable (SelectSection) but are not tabs.
            Cc10SystemId.Missions, Cc10SystemId.IndividualRankings,      // P2526 (owner round 4): the World Map is not in the closed beta: no tab
        };

        private string[] _tabs;

        /// <summary>D2 / CC12_WORLDMAP_PLACEMENT_RELOCATION_BETA_AUTHORITY: World Map needs the server (placement and relocation are deferred), so its tab is
        /// hidden in a real build and shown only for the DEMO data source (labelled DEMO). The section stays selectable by route.</summary>
        private string[] ComputeTabs()
        {
            // WH queue: World Map is a first-class Frontier destination in review and release.
            return SectionOrder;
        }

        private Cc10FrontierClient _client;
        private Func<IEnumerable<CardProgressionRecord>> _cards;
        private Action _onBack;
        private Action _onHome;
        private string _active = Cc10SystemId.Missions;
        private RectTransform _content;
        private Text _banner;
        private Text _titleText;
        private Text _status;
        private Font _font;
        private bool _built;

        // Host gap closures (docs/CC10_BETA_AUTHORITY_2026-09-27.md): the season context
        // GetRankingView needs, and the guild id GetGuildState needs, are host-owned facts this
        // presenter never invents - a null/empty provider just leaves the section read-only.
        private Func<string> _guildId;
        private Func<string> _callerPseudonym;

        /// <summary>MS-METAGAME-RUNTIME-GAPS: Research hub -> specialty-domain drill state. Null
        /// means "show the hub" (one summary row per domain, derived from the real, existing
        /// Cc10Rules.ResearchCatalog NodeIds via Cc10ViewModels.ResearchDomainOf - no invented
        /// domain data); non-null means "show only that domain's real rows, plus a Back-to-hub
        /// row". Shared per-presenter, not per-scope, because only one of IndividualResearch/
        /// GuildResearch is ever the active section at once; reset on every SelectSection so
        /// switching tabs never leaves a stale drill applied to the wrong scope.</summary>
        private string _researchDomainDrill;
        private const string ResearchHubOpenDomainEndpoint = "__ResearchHubOpenDomain__";
        private const string ResearchHubBackEndpoint = "__ResearchHubBack__";
        private string _researchNodeDrill;
        private const string ResearchNodeBackEndpoint = "__ResearchNodeBack__";

        // MS/GUI-CC11-015: World Map base placement + Cargo participant selection. Local UI-only
        // selection state (which cell/mission/avatar/formation is highlighted before Confirm) -
        // never mutated into server state directly; every Confirm goes through the real
        // Cc10FrontierClient command, which is the only place that ever calls the server.
        private string _baseSelectedCellId;
        // Place/Relocate flow state: a modal-local confirm step, then a processing lock while the
        // server call is in flight. Both are presenter-only; nothing here is persisted or invented.
        private bool _baseConfirmPending;
        private bool _baseProcessing;
        private string _baseResultNote = string.Empty;
        // Academy Research (server-authoritative, BE 5b7465b2 / FR 6b853db0 binding): presenter-only
        // navigation + a processing lock. Phase/options/progress/receipts live on the client.
        private bool _academyRequested;
        private bool _academyProcessing;
        private string _academyCategory;
        private string _academyNote = string.Empty;
        public bool AcademyProcessingForTests => _academyProcessing;
        public string AcademyCategoryForTests => _academyCategory;
        public bool BaseConfirmPendingForTests => _baseConfirmPending;
        public bool BaseProcessingForTests => _baseProcessing;
        private bool _baseSnapshotRequested;
        private string _worldMapSelectedMarkerId;
        private string _cargoSelectedMissionId;
        /// <summary>MS-CC11-036: the real, server-owned cargoId carried by the selected mission's
        /// own Cc10MissionDto.cargoId - distinct from missionId/avatarId/formationId. Never
        /// derived from missionId; AcceptCargoParticipants sends this, never a substitute.</summary>
        private string _cargoSelectedCargoId;
        private string _cargoSelectedAvatarId;
        private string _cargoSelectedFormationId;
        private bool _cargoCatalogRequested;
        /// <summary>CC11-MS-FLOW-003: same request-once-per-screen guard as _baseSnapshotRequested/
        /// _cargoCatalogRequested. GuildTerritory's Render() re-fires RefreshGuildStateAsync every
        /// time GuildSnapshot is still null, and RefreshGuildStateAsync calls RaiseChanged() (->
        /// Render()) on EVERY outcome, including failure - without this guard, a gateway that
        /// resolves synchronously and keeps failing recurses Render()->fetch->RaiseChanged()->
        /// Render() with no yield point, a real StackOverflowException (reproduced via a real fake
        /// gateway test, not hypothetical).</summary>
        private bool _guildStateRequested;
        private string _autoRankingKey;
        private InputField _seasonInput;
        private GameObject _seasonBar;
        private GameObject _guildHallSubTabBar;
        private string _guildHallSubTab = Cc10ViewModels.Cc10GuildHallSection.Members;
        private GameObject _minigamePlaySurface;
        private Cc10VeinRelayRoundDriver _veinRelayDriver;
        private GameObject _veinRelayResult;
        /// <summary>MT-71: the timed 12-round play (cue, answer window). Off only in the old PlayMode tests that tap the lanes straight through.</summary>
        public static bool VeinRelayTimedRounds = true;
        public Cc10VeinRelayRoundDriver VeinRelayDriverForTests => _veinRelayDriver;
        public GameObject VeinRelayResultForTests => _veinRelayResult;
        private Image _featureBackdrop;
        private GameObject _fallbackBackdrop;
        private string _featureBackdropLoaded;

        /// <summary>The ONE backdrop of each section, from the 3DV1 kit generation (the older UI/CC10 backdrops are no longer bound here). Missions has none while its
        /// plate is drawn (the plate is its own backdrop and shell); Cargo and Vein Relay draw their own full-screen layers, so they are absent. GuildTerritory is
        /// outside this pass and keeps its approved CC10 backdrop.</summary>
        private static readonly Dictionary<string, string> FeatureBackdropPath = new Dictionary<string, string>
        {
            { Cc10SystemId.Tavern, "UI/Tavern3DV1/pieces/Backdrop_Tavern_Clean" },
            { Cc10SystemId.Missions, "UI/Tavern3DV1/pieces/Backdrop_Tavern_Clean" },
            { Cc10SystemId.NpcSpots, "UI/Tavern3DV1/pieces/Backdrop_Tavern_Clean" },
            { Cc10SystemId.Journal, "UI/Tavern3DV1/pieces/Backdrop_Tavern_Clean" },
            { Cc10SystemId.WorldMap, "UI/WorldMap3DV1/pieces/Backdrop_World_Clean" },
            { Cc10SystemId.GuildTerritory, "UI/CC10/GuildTerritory/Backdrop_Normal" },
            { Cc10SystemId.IndividualResearch, "UI/AcademyResearch3DV1/pieces/AcademyResearch_Backdrop_1920x1080" },
            { Cc10SystemId.GuildResearch, "UI/AcademyResearch3DV1/pieces/AcademyResearch_Backdrop_1920x1080" },
            { Cc10SystemId.IndividualRankings, "UI/FrontierV3_3DV1/pieces/Rankings_Backdrop_Valley_1920x1080" },
            { Cc10SystemId.GuildRankings, "UI/FrontierV3_3DV1/pieces/Rankings_Backdrop_Valley_1920x1080" },
        };

        /// <summary>Binds the active section's backdrop. No-ops (repeated calls are cheap) when nothing changed.</summary>
        private void RefreshFeatureBackdrop()
        {
            ApplyTavernBackdropTreatmentScope();
            if (_featureBackdrop == null) return;
            if (!FeatureBackdropPath.TryGetValue(_active, out string path))
            {
                _featureBackdrop.enabled = false;
                _featureBackdropLoaded = null;
                return;
            }
            if (_active == Cc10SystemId.WorldMap && MotionPolicy.ReduceMotion) path += "_ReducedMotion";
            if (path == _featureBackdropLoaded) return;
            Sprite sprite = Resources.Load<Sprite>(path);
            _featureBackdrop.sprite = sprite;
            _featureBackdrop.enabled = sprite != null;
            _featureBackdropLoaded = path;
        }

        private void ApplyTavernBackdropTreatmentScope()
        {
            bool tavernFamily = _active == Cc10SystemId.Tavern || _active == Cc10SystemId.Missions
                || _active == Cc10SystemId.NpcSpots || _active == Cc10SystemId.Journal;
            SetBackdropTreatmentMarker(_fallbackBackdrop, tavernFamily);
            SetBackdropTreatmentMarker(_featureBackdrop != null ? _featureBackdrop.gameObject : null, tavernFamily);
        }

        private static void SetBackdropTreatmentMarker(GameObject target, bool exempt)
        {
            if (target == null) return;
            NoBackdropTreatment marker = target.GetComponent<NoBackdropTreatment>();
            if (exempt)
            {
                if (marker == null) target.AddComponent<NoBackdropTreatment>();
            }
            else if (marker != null)
            {
                UnityEngine.Object.DestroyImmediate(marker);
            }
        }

        /// <summary>A section whose board is its own opaque full-screen plate (Missions) or draws its own layers (Cargo): the feature backdrop under it would be a hidden layer, so it is switched off.</summary>
        private void DropFeatureBackdrop()
        {
            if (_featureBackdrop == null) return;
            _featureBackdrop.enabled = false;
            _featureBackdropLoaded = null;
        }

        public bool FeatureBackdropVisibleForTests => _featureBackdrop != null && _featureBackdrop.enabled;
        public Sprite FeatureBackdropSpriteForTests => _featureBackdrop != null ? _featureBackdrop.sprite : null;

        private static readonly Dictionary<string, Sprite> RowMarkerCrops = new Dictionary<string, Sprite>();

        /// <summary>State icon per row, from CC10_APPROVED_RUNTIME_ART_HANDOFF_2026-09-27.md's new
        /// system-state atlases. Every cell index is chosen from the row's own already-computed real
        /// fields (ActionLabel/ActionEnabled/Detail - themselves derived from real server DTOs in
        /// Cc10ViewModels, never re-derived from raw enums here), so this never invents a state. Where
        /// an atlas has fewer cells than the system has real terminal statuses (Guild Territory's 7 real
        /// Cc10ContestStatus values against 4 atlas cells), the mapping is a documented approximation,
        /// not a precise 1:1 - stated here rather than silently asserted as exact.</summary>
        private static Sprite RowStateSprite(string systemId, Cc10Row row)
        {
            (string path, int cellIndex, int cellCount)? pick = systemId switch
            {
                Cc10SystemId.Tavern => ("UI/CC10/Tavern/" + TavernSuffix(), TavernCellIndex(row), 5),
                Cc10SystemId.Missions => ("UI/CC10/MissionBoard/StateWell_4State_" + Suffix(), MissionCellIndex(row), 4),
                Cc10SystemId.NpcSpots => ("UI/CC10/NPCEncounter/State_4State_" + Suffix(), NpcEncounterCellIndex(row), 4),
                Cc10SystemId.Cargo => ("UI/CC10/Cargo/StateAtlas_6State_" + Suffix(), CargoCellIndex(row), 6),
                Cc10SystemId.IndividualResearch => ("UI/CC10/Research/NodeStateAtlas_6State_" + Suffix(), ResearchCellIndex(row), 6),
                Cc10SystemId.GuildResearch => ("UI/CC10/Research/NodeStateAtlas_6State_" + Suffix(), ResearchCellIndex(row), 6),
                Cc10SystemId.GuildTerritory => ("UI/CC10/GuildTerritory/ContestStates_4State_" + Suffix(), GuildTerritoryCellIndex(row), 4),
                Cc10SystemId.Minigame when row.EntityKey == "minigame" => ("UI/CC10/VeinRelay/ResultStates_4State_" + Suffix(), VeinRelayResultCellIndex(row), 4),
                _ => null,
            };
            if (pick == null || pick.Value.cellIndex < 0) return null;
            Sprite atlas = Resources.Load<Sprite>(pick.Value.path);
            return CropAtlasCell(atlas, pick.Value.cellIndex, 128, 128, pick.Value.cellCount);
        }

        /// <summary>Result icon only for the real terminal/verified minigame states (success/failure/
        /// retry/disabled) - Available/Active show no result yet, since there is none.</summary>
        private static int VeinRelayResultCellIndex(Cc10Row row)
        {
            if (row.Detail != null && row.Detail.StartsWith("Verified")) return 0; // success
            if (row.Detail == "Claimed") return 0; // success (already claimed)
            if (row.Detail != null && row.Detail.StartsWith("Failed")) return 1;
            if (row.ActionLabel == "Play again") return 2; // Expired/Abandoned - retry/refresh
            return -1; // Available/Ready/Active - no result yet
        }

        private static string Suffix() => MotionPolicy.ReduceMotion ? "ReducedMotion" : "Normal";
        private static string TavernSuffix() => "UpgradeStates_5State_" + Suffix();

        private static int TavernCellIndex(Cc10Row row)
        {
            if (row.DisabledReason == Cc10Copy.Offline) return 4; // error/reconnect
            if (row.ActionLabel == "Complete") return row.ActionEnabled ? 2 /* complete */ : 1 /* upgrading */;
            if (row.ActionLabel == "Upgrade") return row.ActionEnabled ? 0 /* available */ : 3 /* insufficient/disabled (max level) */;
            return 3;
        }

        private static int MissionCellIndex(Cc10Row row)
        {
            if (row.ActionLabel == "Start") return 0; // available
            if (row.ActionLabel == "Abandon" || row.ActionLabel == "Claim") return 1; // accepted/active
            if (row.Detail.Contains("Failed") || row.Detail.Contains("Expired") || row.Detail.Contains("Abandoned")) return 2;
            return 3; // Claimed - nothing further
        }

        private static int NpcEncounterCellIndex(Cc10Row row)
        {
            // NpcSpots rows carry the real Cc10SpotStatus string verbatim in Detail (AddSpots).
            if (row.Detail == Cc10SpotStatus.Available) return 0;
            if (row.Detail == Cc10SpotStatus.Bound) return 1; // threat/active
            if (row.Detail == Cc10SpotStatus.Expired) return 2;
            return 3; // Cleared - resolved, no further action
        }

        private static int CargoCellIndex(Cc10Row row)
        {
            if (row.ActionLabel == "Scout") return 0;
            if (row.ActionLabel == "Dispatch") return 1;
            if (row.ActionLabel == "Deliver") return 2;
            if (row.ActionLabel == "Claim") return 3;
            if (row.Detail.Contains("Intercepted")) return 4;
            return 5; // Failed/Expired/Abandoned terminal
        }

        private static int ResearchCellIndex(Cc10Row row)
        {
            if (row.Detail == "Completed") return 4;
            if (row.ActionLabel == "Complete") return 3; // completing (ready to complete)
            if (row.ActionLabel == "Cancel") return 2; // started (in progress)
            if (row.ActionLabel != null && row.ActionLabel.StartsWith("Start")) return row.ActionEnabled ? 1 : 0; // available / locked
            return 0;
        }

        /// <summary>Approximate: the atlas's 4 cells (available district/enrolled/contested/season
        /// locked) do not 1:1 cover Cc10ContestStatus's real 7 values - Owned maps to "season locked"
        /// (no further caller action) and Active/Resolving both map to "contested" as the closest real
        /// meaning. Documented here, not asserted as exact.</summary>
        private static int GuildTerritoryCellIndex(Cc10Row row)
        {
            if (row.ActionLabel == "Enroll") return 0;
            if (row.Detail.StartsWith("Owned by")) return 3;
            if (row.Detail.StartsWith(Cc10ContestStatus.Enrolled)) return 1;
            return 2; // Active/Resolving
        }

        /// <summary>One decorative marker crop per row on the two sections the approved pack ships a
        /// marker atlas for - NPC hotspots (WorldMap_HotspotAtlas_ThreatTiers, one representative
        /// 64x128 cell of the 12; real per-tier/per-type selection is a larger follow-up, not invented
        /// here) and guild territory (WorldMap_GuildColorMarkerAtlas, the atlas's own first color cell).
        /// Always non-raycast - the row's own Button owns the tap, matching every other decorative
        /// element in this shell.</summary>
        private static Sprite RowMarkerSprite(string systemId)
        {
            string key = systemId == Cc10SystemId.NpcSpots ? "npc" : systemId == Cc10SystemId.GuildTerritory ? "guild" : null;
            if (key == null) return null;
            if (RowMarkerCrops.TryGetValue(key, out Sprite cached) && cached != null) return cached;

            string path = key == "npc"
                ? "UI/CC10/WorldMap/" + (MotionPolicy.ReduceMotion ? "HotspotAtlas_ThreatTiers_ReducedMotion" : "HotspotAtlas_ThreatTiers_Normal")
                : "UI/CC10/WorldMap/" + (MotionPolicy.ReduceMotion ? "GuildColorMarkerAtlas_128px_4Color_ReducedMotion" : "GuildColorMarkerAtlas_128px_4Color_Normal");
            Sprite atlas = Resources.Load<Sprite>(path);
            if (atlas == null) return null;
            Rect cell = key == "npc" ? new Rect(0, 0, 64, 128) : new Rect(0, 0, 128, 128);
            Sprite crop = Sprite.Create(atlas.texture, cell, new Vector2(0.5f, 0.5f), atlas.pixelsPerUnit);
            crop.name = path + "_cell0";
            RowMarkerCrops[key] = crop;
            return crop;
        }
        private Cc10VeinRelaySession _veinRelaySession;
        private Text _veinRelayRoundLabel;
        private Text _veinRelayCountdownLabel;
        private List<Button> _veinRelayLaneButtons;
        private List<Image> _veinRelayLaneIcons;
        private Image _veinRelayProgressOrnament;
        private Image _veinRelayTimeoutOverlay;

        public Image VeinRelayProgressOrnamentForTests => _veinRelayProgressOrnament;
        public Image VeinRelayTimeoutOverlayForTests => _veinRelayTimeoutOverlay;
        public List<Image> VeinRelayLaneIconsForTests => _veinRelayLaneIcons;

        public string ActiveSection => _active;
        public string StatusText => _status != null ? _status.text : string.Empty;
        public string BannerText => _banner != null ? _banner.text : string.Empty;
        public RectTransform Root { get; private set; }

        public void Initialize(Action onBack, Cc10FrontierClient client,
            Func<IEnumerable<CardProgressionRecord>> cards = null,
            Func<string> guildId = null, Func<string> callerPseudonym = null, Action onHome = null)
        {
            if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled) { onBack?.Invoke(); return; } // CR-71: release build: no social / network screen, no gateway built, no network call
            if (_built) return;
            _built = true;
            _onBack = onBack;
            _onHome = onHome;
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _cards = cards;
            _guildId = guildId;
            _callerPseudonym = callerPseudonym;
            _font = HomeArtBoundLayout.CinzelRegular() ?? MyriadOfDragons.UI.BodyFont.Regular(); // WH-21: Cinzel on every Frontier label
            Build();
            GuildKitSkin.Attach(Root.gameObject);
#if MOD_DEMO_DATA
            MyriadOfDragons.Metagame.DemoData.DemoDataTag.AttachIfDemo(Root, _client.IsDemoData);
            GuildKit.MoveDemoTagTopRight(Root); // WH-22: top-right corner, never over the title
#endif
            _client.Changed += Render;
            Render();
        }

        /// <summary>Exposed for tests and for a real season picker elsewhere in the shell: fetches
        /// GetRankingView for (scope, seasonId) and re-renders. The presenter never guesses a
        /// season id - this is the one entry point that supplies one.</summary>
        public async void LoadRankingSeason(string scope, string seasonId)
        {
            if (_client == null || string.IsNullOrEmpty(seasonId)) return;
            await _client.RefreshRankingViewAsync(scope, seasonId, _guildId?.Invoke());
        }

        public string SeasonInputTextForTests => _seasonInput != null ? _seasonInput.text : string.Empty;

        private void OnDestroy()
        {
            if (_client != null) _client.Changed -= Render;
            // CC11-MS-NAV-002: Root's canvas GameObject is a child of THIS shared host GameObject
            // (Build() parents it via `transform`, i.e. the Empire GameObject this presenter lives
            // on), not of this component - destroying the component alone (every existing onBack
            // caller does `Destroy(host)`, host being this component) never destroyed it. A real,
            // previously-uncaught stale-canvas/input-blocker defect: the full-screen
            // GraphicRaycaster at sortingOrder 190 stayed alive and raycasting after every prior
            // "Back" tap out of this shell. Existing tests only ever asserted the component
            // reference was gone, never the canvas.
            if (Root != null)
            {
                GameObject canvasGo = Root.gameObject;
                if (Application.isPlaying) Destroy(canvasGo);
                else DestroyImmediate(canvasGo);
            }
        }

        public void SelectSection(string systemId)
        {
            _active = systemId;
            _researchDomainDrill = null;
            _researchNodeDrill = null;
            _boardSel = 0;
            _baseSelectedCellId = null;
            _worldMapSelectedMarkerId = null;
            _baseConfirmPending = false;
            _baseResultNote = string.Empty;
            _academyCategory = null;
            _academyNote = string.Empty;
            _cargoSelectedMissionId = null;
            _cargoSelectedCargoId = null;
            _cargoSelectedAvatarId = null;
            _cargoSelectedFormationId = null;
            _cargoNote = string.Empty;
            // MS-CC11-024/034: re-request on every re-entry, not just once per presenter lifetime -
            // an avatar/formation another cargo run held gets released server-side on that run's
            // own terminal state (Delivered/Claimed/Intercepted/Abandoned/Expired/Failed via the
            // existing per-row actions below), a base's cooldown/conflict can resolve while the
            // player was elsewhere, and a reconnect needs a fresh attempt too - so this always
            // calls the real refresh on entry (RefreshXAsync already handles "currently offline"
            // internally and is cheap/safe to call regardless of connection state; it never
            // fabricates a value on failure, it keeps the last accepted one).
            if (systemId == Cc10SystemId.WorldMap)
            {
                _ = RefreshWorldMapDataAsync();
                // The canonical GetWorldMapSnapshot read: without this the held snapshot (central contest
                // colour tokens, mapVersion/occupancyVersion, epoch reset) never reaches the screen.
                _ = _client.RefreshWorldMapAsync();
            }
            if (systemId == Cc10SystemId.Cargo) _ = _client.RefreshCargoSelectionCatalogAsync();
            // CC11-MS-RESEARCH-005: real server catalog (BE baac6c8b), same re-request-on-entry
            // convention as the two lines above - triggered from SelectSection (a real navigation
            // event), never from Render() itself, so this can never recurse the way the
            // GuildTerritory fetch once did before its own request-guard fix.
            if (systemId == Cc10SystemId.IndividualResearch || systemId == Cc10SystemId.GuildResearch)
                _ = _client.RefreshResearchCatalogAsync();
            Render();
        }

        public string BaseSelectedCellIdForTests => _baseSelectedCellId;
        public string CargoSelectedMissionIdForTests => _cargoSelectedMissionId;
        public string CargoSelectedCargoIdForTests => _cargoSelectedCargoId;
        public string CargoSelectedAvatarIdForTests => _cargoSelectedAvatarId;
        public string CargoSelectedFormationIdForTests => _cargoSelectedFormationId;

        /// <summary>Exposed for tests: the research hub's current drill state, or null at the hub.</summary>
        public string ResearchDomainDrillForTests => _researchDomainDrill;
        public string ResearchNodeDrillForTests => _researchNodeDrill;

        private async Task RefreshWorldMapDataAsync()
        {
            if (!await _client.RefreshWorldMapBaseSnapshotAsync()) return;
            await RefreshWorldMapRegionFromAuthoritativeBoundsAsync();
        }

        private async Task<bool> RefreshWorldMapRegionFromAuthoritativeBoundsAsync()
        {
            Cc10WorldMapBoundsDto bounds = _client.BaseSnapshot != null ? _client.BaseSnapshot.mapBounds : null;
            if (bounds == null || !bounds.minX.HasValue || !bounds.minY.HasValue
                || !bounds.maxX.HasValue || !bounds.maxY.HasValue)
                return false;

            return await _client.RefreshWorldMapRegionAsync(
                bounds.minX.Value, bounds.minY.Value, bounds.maxX.Value, bounds.maxY.Value);
        }

        public async void RefreshFromServer() => await _client.RefreshAsync();

        private bool _retryInFlight;

        /// <summary>True while the single Retry owner is running.</summary>
        public bool RetryInFlightForTests => _retryInFlight;

        /// <summary>The ONE Retry owner. Every Retry/Refresh control on this shell delegates here, so a double tap or
        /// two different controls can never run two retries at once. It re-issues only EXISTING client reads for the
        /// active section - never a command - so a retry can not create or replay a mutation.</summary>
        public async System.Threading.Tasks.Task RetryActiveSection()
        {
            if (_retryInFlight || _client == null) return;
            _retryInFlight = true;
            try
            {
                switch (_active)
                {
                    case Cc10SystemId.WorldMap:
                        await RefreshWorldMapDataAsync();
                        await _client.RefreshWorldMapAsync();
                        break;
                    case Cc10SystemId.Cargo:
                        await _client.RefreshCargoSelectionCatalogAsync();
                        break;
                    case Cc10SystemId.IndividualResearch:
                    case Cc10SystemId.GuildResearch:
                        await _client.RefreshAcademyResearchAsync();
                        await _client.RefreshResearchCatalogAsync();
                        break;
                    case Cc10SystemId.IndividualRankings:
                    case Cc10SystemId.GuildRankings:
                        ReconnectRankings();
                        break;
                    case Cc10SystemId.GuildTerritory:
                        ReconnectTerritory();
                        break;
                    default:
                        await _client.RefreshAsync();
                        break;
                }
            }
            finally { _retryInFlight = false; }
        }

        /// <summary>Truthful note for a non-clean World Map snapshot read; accepted and
        /// not-attempted states remain silent.</summary>
        public static string WorldMapRefreshNote(Cc10WorldMapRefresh refresh)
        {
            switch (refresh)
            {
                case Cc10WorldMapRefresh.Stale: return "Map update ignored: it was older than the data already held.";
                case Cc10WorldMapRefresh.SchemaRejected: return "Map data could not be read (unsupported version).";
                case Cc10WorldMapRefresh.Malformed:
                case Cc10WorldMapRefresh.Offline: return "Open the World Map to refresh this region.";
                case Cc10WorldMapRefresh.AcceptedAfterReset: return "The server reset the map; showing the new map.";
                default: return null;
            }
        }

        /// <summary>Replaces the flat research row list with either a hub (one summary row per
        /// real domain, tap opens that domain) or a single drilled-in domain's real rows plus a
        /// Back-to-hub row. Purely a navigation grouping over rows Cc10ViewModels.AddResearch
        /// already built - no cost/timer/prerequisite value here differs from the flat list; the
        /// same real row is just shown after one extra tap instead of inline.</summary>
        private void ApplyResearchHubDrill(Cc10SectionVm vm)
        {
            List<Cc10Row> real = vm.Rows;
            if (string.IsNullOrEmpty(_researchDomainDrill))
            {
                var hub = new List<Cc10Row>();
                foreach (string domain in real.Select(r => Cc10ViewModels.ResearchDomainOf(r.EntityKey)).Distinct())
                {
                    int count = real.Count(r => Cc10ViewModels.ResearchDomainOf(r.EntityKey) == domain);
                    hub.Add(new Cc10Row
                    {
                        Title = domain,
                        Detail = count == 1 ? "1 node" : count + " nodes",
                        ActionLabel = "View",
                        ActionEnabled = true,
                        Endpoint = ResearchHubOpenDomainEndpoint,
                        EntityKey = domain,
                    });
                }
                vm.Rows = hub;
            }
            else
            {
                var drilled = real.Where(r => Cc10ViewModels.ResearchDomainOf(r.EntityKey) == _researchDomainDrill).ToList();
                Cc10Row nodeRow = string.IsNullOrEmpty(_researchNodeDrill) ? null : drilled.FirstOrDefault(r => r.EntityKey == _researchNodeDrill);
                if (nodeRow != null)
                {
                    string scope = _active == Cc10SystemId.GuildResearch ? Cc10ResearchScope.Guild : Cc10ResearchScope.Individual;
                    List<Cc10Row> detail = Cc10ViewModels.BuildResearchNodeDetail(_client, nodeRow, scope);
                    detail.Insert(0, new Cc10Row
                    {
                        Title = "< Back to " + _researchDomainDrill,
                        ActionLabel = "Back",
                        ActionEnabled = true,
                        Endpoint = ResearchNodeBackEndpoint,
                        EntityKey = "BackToDomain",
                    });
                    vm.Rows = detail;
                    return;
                }
                _researchNodeDrill = null; // the drilled node is gone (state changed) - show the domain list
                drilled.Insert(0, new Cc10Row
                {
                    Title = "< Back to Research",
                    ActionLabel = "Back",
                    ActionEnabled = true,
                    Endpoint = ResearchHubBackEndpoint,
                    EntityKey = "BackToHub",
                });
                vm.Rows = drilled;
            }
        }

        public async void RunRow(Cc10Row row)
        {
            if (row == null || !row.HasAction || !row.ActionEnabled) return;
            if (_active == Cc10SystemId.Minigame && (row.Endpoint == Cc10Endpoints.CreateMinigameSession || row.Endpoint == Cc10Endpoints.StartMinigameSession)) { await StartVeinRelayAsync(); return; }
            Cc10CommandOutcome result = await _client.ExecuteAsync(_active, row.Endpoint, row.Payload, row.EntityKey);
            if (_status == null) return; // destroyed while awaiting
            _status.text = FailureLine(result.Outcome, result.Message);
        }

        // ---- build ---------------------------------------------------------------------

        private void Build()
        {
            var canvasGo = new GameObject("Cc10FrontierCanvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 190;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(RefW, RefH);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            // WH-33: the shared aspect-aware policy (match width on a narrower-than-16:9 screen so the 1920 layout is never cut, match height otherwise);
            // the old fixed 0.5 cut the right edge of every 1920 layout on a 16:10 screen.
            scaler.matchWidthOrHeight = UISharedFoundation.MatchWidthOrHeight;
            canvasGo.AddComponent<GraphicRaycaster>();
            MotionKitDepth.Attach(canvasGo.transform);
            ScreenMotion.Attach(canvasGo.transform, AmbientPreset.Mist);      // CR-145: Frontier = mist

            Root = (RectTransform)canvasGo.transform;
            _fallbackBackdrop = Panel("Backdrop", Root, 0, 0, RefW, RefH, new Color(0.18f, 0.15f, 0.12f, 1f)).gameObject; // warm fallback vignette; the approved Tavern backdrop remains the visible room art
            UISharedFoundation.StretchFull((RectTransform)_fallbackBackdrop.transform);

            // APPROVED-RUNTIME feature backdrop (docs/CC10_FRONTIER_RUNTIME_ASSET_HANDOFF_2026-09-27.md):
            // swapped per active section in Render(); decorative, full-bleed, always non-raycast, sits
            // above the flat fallback fill and below every real control. Systems this pack has no
            // approved backdrop for (Missions/NpcSpots) keep the flat fallback - never an invented asset.
            var featureBackdropGo = new GameObject("FeatureBackdrop", typeof(RectTransform), typeof(Image));
            featureBackdropGo.transform.SetParent(Root, false);
            UISharedFoundation.StretchFull((RectTransform)featureBackdropGo.transform);
            _featureBackdrop = featureBackdropGo.GetComponent<Image>();
            _featureBackdrop.raycastTarget = false;
            _featureBackdrop.preserveAspect = false;
            _featureBackdrop.enabled = false;

            _titleText = Label("Title", Root, 680, 42, 560, 56, "Frontier", 40, TextAnchor.MiddleCenter);      // CR-603: centred on (960, 70) like every screen title
            // CR-606: ONE kit panel fills the content area under the tab row for the Tavern family (shown by StyleTabs)
            DeckShellKit.AddPanel(Root, "TavernPanel", "C_DescriptionPanel_FrameRing", new Vector4(TavernPanelBox.x, TavernPanelBox.y, TavernPanelBox.z, TavernPanelBox.w));
            if (MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled)
                Label("ClosedTestData", Root, 232, HeaderY + 54f, 280f, 28f, StringTable.T("closedtest.data_tag", "CLOSED TEST DATA"), 18, TextAnchor.MiddleLeft);
            // The shared Back (48,32 160x96); the cross-pillar buttons right-anchor so a narrower (16:10) canvas never clips them.
            UiBackButton.Create(Root, HandleBack, "Btn_Back");
            // N2 (owner, 2026-10-07): the Guild / Home / Campaign cross-pillar header buttons are removed: Back is the only exit.

            // WH queue: the three Frontier destinations share the Chrome3DV1 trio strip.
            const float TabW = TavernTabW, TabH = 64f, TabGap = TavernTabGap;
            _tabs = ComputeTabs();
            GameObject trioGo = new GameObject("FrontierTabTrio", typeof(RectTransform), typeof(Image));
            trioGo.transform.SetParent(Root, false);
            Place((RectTransform)trioGo.transform, 220f, 80f, 744f, 72f);      // the three tab buttons (x 232 + 240 each, y 86-150) sit on the three segments of the strip
            Image trio = trioGo.GetComponent<Image>();
            // TabTrio supplies the individual tab states; its wide source plate is not a
            // background bar. Keep the header scene visible between standalone tabs.
            trio.sprite = null; trio.color = Color.clear; trio.raycastTarget = false;
            int tabCount = _tabs.Length, firstRow = tabCount; // the tabs fit one row
            for (int i = 0; i < tabCount; i++)
            {
                string captured = _tabs[i];
                bool top = i < firstRow;
                int idx = top ? i : i - firstRow;
                float x = TavernTabsX + idx * (TabW + TabGap), y = TavernTabsY;      // CR-606: equal plates in one row under the title, centred on the screen
                Button tab = AddButton("Tab_" + captured, Root, x, y, TabW, TabH,
                    TavernTabLabel(captured), () => SelectSection(captured), 16);
                ((RectTransform)tab.transform).sizeDelta = new Vector2(TabW, TabH);
                Text tabLabel = tab.transform.Find("Label")?.GetComponent<Text>();
                if (tabLabel != null)
                {
                    var lr = tabLabel.rectTransform;
                    lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one;
                    lr.offsetMin = new Vector2(12f, 4f); lr.offsetMax = new Vector2(-12f, -4f);
                    tabLabel.resizeTextForBestFit = true; tabLabel.resizeTextMinSize = 18; tabLabel.resizeTextMaxSize = 24;
                    tabLabel.fontSize = 24;
                    tabLabel.alignment = TextAnchor.MiddleCenter;
                    tabLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
                    tabLabel.verticalOverflow = VerticalWrapMode.Overflow;
                    tabLabel.font = GuildKit.Bold;
                }
                Image tabImage = tab.GetComponent<Image>();
                tabImage.color = new Color(1f, 1f, 1f, 0.004f);
                tabImage.sprite = null;
                tabImage.raycastTarget = true;
            }

            StyleTabs();

            Image bannerScrim = Panel("BannerScrim", Root, 48, 190, RefW - 96, 34, new Color(0.04f, 0.05f, 0.08f, 0.86f));
            _bannerScrim = bannerScrim;
            _bannerFrame = bannerScrim.gameObject.AddComponent<Outline>();
            _bannerFrame.effectColor = new Color(0.62f, 0.50f, 0.28f, 1f);
            _bannerFrame.effectDistance = new Vector2(3f, 3f);
            _bannerFrame.enabled = false;
            _banner = Label("Banner", Root, 48, 190, RefW - 96, 34, string.Empty, 24, TextAnchor.MiddleLeft);
            _banner.color = new Color(1f, 0.85f, 0.5f);
            Cc10TextScrim.Bind(_banner, bannerScrim);
            ApplyBannerLayout(false);

            _seasonBar = new GameObject("SeasonBar", typeof(RectTransform));
            _seasonBar.transform.SetParent(Root, false);
            Place((RectTransform)_seasonBar.transform, 48, 224, RefW - 96, 56);
            _seasonInput = UISharedFoundation.CreateInputField(_seasonBar.transform, "SeasonIdInput",
                "Season id", Color.white, new Vector2(360, 56));
            Place((RectTransform)_seasonInput.transform, 0, 0, 360, 56);
            AddButton("Btn_LoadSeason", (RectTransform)_seasonBar.transform, 372, 0, 220, 56, "Load Season",
                () => LoadRankingSeason(_active == Cc10SystemId.GuildRankings ? Cc10RankingScope.Guild : Cc10RankingScope.Individual,
                    _seasonInput.text));
            _seasonBar.SetActive(false);

            // D10: the nine-tab Guild Hall sub-nav is no longer built in the Frontier shell (it duplicated Guild Management). The section
            // code and Cc10SystemId.GuildHallManagement remain for any other caller; _guildHallSubTabBar stays null.

            var scrollGo = new GameObject("Scroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(Root, false);
            var scrollRt = (RectTransform)scrollGo.transform;
            PlaceStretchX(scrollRt, 48, 288, 48, 656);
            scrollGo.GetComponent<Image>().color = GuildKit.PanelFill;

            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(scrollRt, false);
            _content = (RectTransform)contentGo.transform;
            _content.anchorMin = new Vector2(0, 1);
            _content.anchorMax = new Vector2(1, 1);
            _content.pivot = new Vector2(0.5f, 1);
            _content.offsetMin = Vector2.zero;
            _content.offsetMax = Vector2.zero;
            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.content = _content;
            sr.viewport = scrollRt;
            BoundedScroll.Configure(sr, horizontal: false, vertical: true); // ordered server-node list: vertical, bounded, no inertia
            _scrollRt = scrollRt;

            // Fixed Place/Relocate band: never scrolls with the row list (World Map only; see ApplySurfaceLayout).
            var barGo = new GameObject("BaseActionBar", typeof(RectTransform));
            barGo.transform.SetParent(Root, false);
            _baseActionBar = (RectTransform)barGo.transform;
            Place(_baseActionBar, 48, WorldMapScrollBottom + 8f, RefW - 96, MinTouch);
            barGo.SetActive(false);

            Image statusScrim = Panel("StatusScrim", Root, 48, 960, RefW - 96, 56, new Color(0.04f, 0.05f, 0.08f, 0.86f));
            _status = Label("Status", Root, 48, 960, RefW - 96, 56, string.Empty, 26, TextAnchor.MiddleLeft);
            PlaceStretchX((RectTransform)statusScrim.transform, 48, 960, 48, 56);
            PlaceStretchX(_status.rectTransform, 48, 960, 48, 56);
            Cc10TextScrim.Bind(_status, statusScrim);
        }

        // ---- render --------------------------------------------------------------------

        private bool _rtWasOffline, _rtSeenOnline;

        private void ReconnectRankings()
        {
            _ = _client.RefreshRankingSeasonSourceAsync();
            if (!string.IsNullOrEmpty(_client.RankingViewSeasonId) && !string.IsNullOrEmpty(_client.RankingViewScope))
                LoadRankingSeason(_client.RankingViewScope, _client.RankingViewSeasonId);
        }

        private void ReconnectTerritory()
        {
            string guildId = _guildId?.Invoke();
            if (!string.IsNullOrEmpty(guildId)) _ = _client.RefreshGuildStateAsync(guildId);
        }

        /// <summary>WH-21: each tab is a kit row plate (dark fill + sliced ring, symmetrical so the centred label never touches an edge); the active
        /// tab takes the gold fill and ring tint.</summary>
        private bool PaintedMissionsPlate => (_active == Cc10SystemId.Missions && Resources.Load<Sprite>(MvFolder + "Missions_CleanPlate_1920x1080") != null)
            || _active == Cc10SystemId.IndividualRankings || _active == Cc10SystemId.GuildRankings || _active == Cc10SystemId.GuildResearch; // WH-62: the Rankings screen is its own kit board (no Frontier title / tab row)

        // ---- CR-606: the Tavern shell on the ScreenFrame grid: Back (48,32,160x96), title centred (960,70), three equal kit tab plates in one row under it, one panel under the tab row
        public const float TavernTabW = 320f, TavernTabGap = 24f, TavernTabsY = 112f;
        public static float TavernTabsX => (RefW - 3f * TavernTabW - 2f * TavernTabGap) * 0.5f;
        /// <summary>The panel under the tab row: the content area (64,160,1792x872) minus the tab row (y 112..176) and a 12 px gap: x, y, w, h.</summary>
        public static readonly Vector4 TavernPanelBox = new Vector4(64f, 188f, 1792f, 844f);
        /// <summary>CR-611: the three tab labels of the Tavern shell, bound to StringTable (other sections keep their section title).</summary>
        private static string TavernTabLabel(string id) =>
            id == Cc10SystemId.Missions ? StringTable.T("tavern.missions", "MISSIONS")
            : id == Cc10SystemId.WorldMap ? StringTable.T("tavern.world_map", "WORLD MAP")
            : id == Cc10SystemId.IndividualRankings ? StringTable.T("tavern.my_rankings", "MY RANKINGS")
            : Cc10ViewModels.SectionTitle(id);

        private bool TavernFamily => _active == Cc10SystemId.Tavern || _active == Cc10SystemId.Missions || _active == Cc10SystemId.NpcSpots || _active == Cc10SystemId.Journal;

        private void StyleTabs()
        {
            if (Root == null) return;
            // WH-64: the Back wears the 3D Close_Button on the Guild-kit sections (Rankings, Guild Research); every other section keeps the shared Back look
            Transform backT = Root.Find("Btn_Back");
            if (backT != null)
            {
                bool guildKit = _active == Cc10SystemId.IndividualRankings || _active == Cc10SystemId.GuildRankings || _active == Cc10SystemId.GuildResearch;
                if (guildKit) Guild3D.SkinBack(backT.GetComponent<Button>(), _active == Cc10SystemId.GuildResearch ? Guild3D.ResearchExpedition : Guild3D.Rankings,
                    _active == Cc10SystemId.GuildResearch ? "Research_Close_Button" : "Close_Button");
                else Guild3D.UnskinBack(backT.GetComponent<Button>());
                // CC13 item 11: the realm map draws its own 56 px Back (and Esc finds that one); every other section keeps the shell's Back visible
                backT.gameObject.SetActive(!(_active == Cc10SystemId.WorldMap && MyriadOfDragons.Metagame.WorldMapServices.UseRealmScreen && !MyriadOfDragons.UI.WorldMapReviewKit.ShowStatic));
            }
            // N-57: the header names the section; the six hub tabs read "Frontier", every other section reads its own name.
            // WH-81: Chrome3DV1's trio is the complete tab surface; no flat header bar sits behind it.
            if (_titleText != null) _titleText.gameObject.SetActive(!PaintedMissionsPlate && _active != Cc10SystemId.Minigame);      // Vein Relay's lobby has its own header plate
            if (_titleText != null)
                _titleText.text = TavernFamily ? StringTable.T("tavern.title", "TAVERN") : System.Array.IndexOf(SectionOrder, _active) >= 0 ? "Frontier" : Cc10ViewModels.SectionTitle(_active);
            { Transform tp1 = Root.Find("TavernPanelFill"), tp2 = Root.Find("TavernPanelRing"); bool on = TavernFamily && !PaintedMissionsPlate; if (tp1 != null) tp1.gameObject.SetActive(on); if (tp2 != null) tp2.gameObject.SetActive(on); }      // CR-606
            if (_bannerScrim != null) _bannerScrim.gameObject.SetActive(_active != Cc10SystemId.WorldMap);
            Transform trioTransform = Root.Find("FrontierTabTrio");
            if (trioTransform != null)
            {
                Image trio = trioTransform.GetComponent<Image>();
                if (trio != null)
                {
                    string state = _active == Cc10SystemId.WorldMap ? "Selected" : "Normal";
                    trio.sprite = Resources.Load<Sprite>("UI/Chrome3DV1/pieces/TabTrio_" + state);
                    trio.enabled = true;       // AD-77: render the shared TabTrio state plate.
                    trio.color = _active == Cc10SystemId.WorldMap ? Color.white : Color.clear;      // the World Map is drawn over the strip's background, so it wears the kit's plate (the other sections keep their flat header)
                }
            }
            foreach (string id in _tabs ?? SectionOrder)
            {
                Transform t = Root.Find("Tab_" + id);
                if (t == null) continue;
                // WH-47: Cargo and Vein Relay are full-screen painted boards of their own: the Missions / World Map / My Rankings tab bar is not drawn there
                t.gameObject.SetActive(_active != Cc10SystemId.Cargo && _active != Cc10SystemId.Minigame && !PaintedMissionsPlate);
                Image img = t.GetComponent<Image>();
                Button b = t.GetComponent<Button>();
                if (img == null) continue;
                bool sel = id == _active;
                if (b != null) b.transition = Selectable.Transition.None;
                // CR-606: real Events-kit plates: the selected tab is the gold plate, the others the dark plate
                Sprite plate = UtilityPieceKit.Get("Events", sel ? "EV_Button_Gold" : "EV_Plate_Long");
                img.sprite = plate; img.type = plate != null && plate.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple; img.preserveAspect = false;
                img.color = plate != null ? Color.white : new Color(0.1f, 0.12f, 0.18f, 0.95f);
                Transform ring = t.Find("Ring");
                if (ring != null) ring.gameObject.SetActive(false);
                Text label = t.Find("Label")?.GetComponent<Text>();
                if (label != null) label.color = sel ? new Color(0.18f, 0.10f, 0.03f, 1f) : GuildKit.Ivory;
            }
        }

        // ---- D66: Territory as a layer of the World Map --------------------------------------------------------------------

        private bool _territoryFromWorldMap;

        private void OpenTerritoryFromWorldMap()
        {
            _territoryFromWorldMap = true;
            SelectSection(Cc10SystemId.GuildTerritory);
        }

        /// <summary>Back leaves the shell, except from a Territory view that was opened from the World Map: that returns to the World Map.</summary>
        private void HandleBack()
        {
            if (_territoryFromWorldMap && _active == Cc10SystemId.GuildTerritory)
            {
                _territoryFromWorldMap = false;
                SelectSection(Cc10SystemId.WorldMap);
                return;
            }
            _territoryFromWorldMap = false;
            _onBack?.Invoke();
        }

        // ---- WH-24: Rankings board (UX59 layout guide) ---------------------------------------------------------------------

        private int _rankBoard;

        private bool RenderRankingBoard(Cc10SectionVm vm)
        {
            var entries = new List<KeyValuePair<int, Cc10Row>>();
            Cc10Row you = null;
            string season = null;
            foreach (Cc10Row row in vm.Rows)
            {
                string key = row.EntityKey ?? string.Empty;
                if (key == "rank:you") you = row;
                else if (key.StartsWith("rank:") && int.TryParse(key.Substring(5), out int rank)) entries.Add(new KeyValuePair<int, Cc10Row>(rank, row));
                else if (key.StartsWith("season:")) season = row.Title + (string.IsNullOrEmpty(row.Detail) ? string.Empty : "  -  " + row.Detail);
            }
            if (entries.Count == 0 && you == null) return false;
            bool demoData = false;
#if MOD_DEMO_DATA
            demoData = true;
#endif
            if (demoData && entries.Count > 1 && _rankBoard > 0)
            {
                int shift = _rankBoard % entries.Count;
                entries = entries.OrderBy(e => (e.Key - 1 + shift) % entries.Count).ToList();
            }
            EnsureBoardRoot();
            Transform root = _boardRoot;
            bool guild = _active == Cc10SystemId.GuildRankings;
            string K = guild ? "GuildPieces4DV2/Rankings" : Guild3D.Rankings;
            if (!guild && MyriadOfDragons.Metagame.ReviewBuild.IsOn) { MyriadOfDragons.UI.FrontierRankingsBoardKit.Build(root); return true; }      // CR-224: the UX74 board (demo rows, review build)
            string NameOf(Cc10Row r) { int i = r.Title.IndexOf("  ", System.StringComparison.Ordinal); return i >= 0 ? r.Title.Substring(i + 2) : r.Title; }
            // the points of a row as "12,340" (the server sends "12340 pts"); anything that is not a number is shown as it came
            string PointsOf(Cc10Row r)
            {
                string d = r.Detail ?? string.Empty;
                int sp = d.IndexOf(' ');
                string num = sp > 0 ? d.Substring(0, sp) : d;
                return long.TryParse(num, out long v) ? v.ToString("N0") : d;
            }

            // WH-65 / WH-73: ONE kit board (GuildRankings3DV1), every rect in 1920x1080 px (top-left origin), every piece at its native aspect. The list panel (Panel_Frame, 719:637) is on the right at height 800 with a small red title band
            // (the screen's short title) and a column-heads line at the top of its content field; the list draws ONLY inside that field (clipped, Chrome3DV1 scrollbar at its right edge). The podium (765:284) stands on the left: each
            // leader's NAME is on its plinth plate (one line, cut to the plate) and the POINTS are on their own line under the plinth, so the three captions can never touch. A heading plate sits top-left, the YOU strip under the list.
            string[] boards = { "EVENT", "CONTRIBUTION", "COMBAT", "BUILDER", "SCHOLAR" };
            string[] tabLabels = { "EVENT", "CONTRIB", "COMBAT", "BUILD", "SCHOLAR" };
            string[] tabPieces = { "Tab_Red_Swords", "Tab_Gold_Members", "Tab_Blue_Axes", "Tab_Green_Tower", "Tab_Purple_Book" };
            string[] measures =
            {
                "Capped event tasks completed and verified objective points.",
                "Valid donations, helps and cooperative objectives under daily caps.",
                "Eligible defeated units and enemies, weighted by difficulty, with the best results capped.",
                "Meaningful construction completed during the period, bracketed by Empire tier.",
                "Meaningful individual research completed during the period, bracketed by Academy tier.",
            };
            Rect panelR = new Rect(990f, 120f, 800f * 719f / 637f, 800f);
            Rect podiumR = guild ? new Rect(100f, 420f, 880f, 880f * 284f / 765f) : new Rect(100f, 560f, 815f, 815f * 284f / 765f);
            // the three plinth plates of Podiums_123_Fused as fractions of the piece (index 0 = rank 1, 1 = rank 2, 2 = rank 3)
            float[] plateX0 = { 0.395f, 0.107f, 0.752f }, plateX1 = { 0.584f, 0.255f, 0.902f }, plateY0 = { 0.792f, 0.820f, 0.827f }, plateY1 = { 0.968f, 0.943f, 0.951f };
            Rect content = new Rect(panelR.x + 46f, panelR.y + 152f, panelR.width - 112f, panelR.height - 198f);

            // heading plate (top-left) and the panel's title band
            Image headPlate = RankingPiece(root, "HeadingPlate", "GK_Title_Plate", 150f, 44f, 800f, 164f);
            Guild3D.Label(headPlate.transform, "Heading", guild ? "RANKINGS" : "FRONTIER RANKINGS", 50f, 22f, 700f, headPlate.rectTransform.sizeDelta.y - 44f, guild ? 58 : 50, Guild3D.Gold, true, TextAnchor.MiddleCenter);
            Image panel = RankingPiece(root, "RankPanel", "GK_List_Panel", panelR.x, panelR.y, panelR.width, panelR.height);
            Text panelTitle = Guild3D.Label(root, "PanelTitle", guild ? "TOP GUILDS" : "TOP PLAYERS", panelR.x + 44f, panelR.y + 42f, panelR.width - 88f, 58f, 26, Guild3D.Gold, true);
            panelTitle.horizontalOverflow = HorizontalWrapMode.Overflow; panelTitle.verticalOverflow = VerticalWrapMode.Overflow;
            _ = panel;

            if (!guild)
            {
                // the five board tabs at the kit tab's native aspect (171:87), each label in its plate's measured label field; the MEASURES sentence on a toast plate beneath
                const float tabW = 164f, tabH = tabW * 87f / 171f;
                for (int bi = 0; bi < boards.Length; bi++)
                {
                    int capturedBoard = bi;
                    Button tab = Guild3D.PieceButton(root, "Board_" + boards[bi], K, tabPieces[bi], 60f + bi * (tabW + 4f), 215f, tabW, tabH, () => { _rankBoard = capturedBoard; Render(); });
                    Image ti = tab.GetComponent<Image>();
                    if (bi != _rankBoard) ti.color = new Color(0.62f, 0.64f, 0.7f, 1f);
                    Text tl = Guild3D.FieldIn(ti.transform, new PlateField(0.08f, 0.5f, 0.92f, 0.88f), "label", tabLabels[bi], 20, bi == _rankBoard ? Guild3D.Gold : Guild3D.Ivory, true, TextAnchor.MiddleCenter);
                    tl.resizeTextForBestFit = false; tl.fontSize = tabLabels[bi].Length > 6 ? 17 : 20; tl.horizontalOverflow = HorizontalWrapMode.Overflow;
                    if (tl.GetComponent<CinzelScreenSkin.SmallTextFloor>() == null) tl.gameObject.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = 16;
                }
                Image toast = Guild3D.Piece(root, "MeasuresPlate", "Chrome3DV1", "Toast_Plate", 60f, 300f, 836f, 836f * 147f / 743f);
                Text meas = Guild3D.Label(toast.transform, "Measures", (string.IsNullOrEmpty(season) ? string.Empty : season + "\n") + boards[_rankBoard] + ": " + measures[_rankBoard], 70f, 28f, 696f, toast.rectTransform.sizeDelta.y - 56f, 20, Guild3D.Ivory, false, TextAnchor.MiddleCenter);
                meas.resizeTextForBestFit = false; meas.fontSize = 18; meas.horizontalOverflow = HorizontalWrapMode.Wrap;
                if (meas.GetComponent<CinzelScreenSkin.SmallTextFloor>() == null) meas.gameObject.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = 16;
            }

            // the list: ranks 4+ on kit rows in a scroll viewport clipped to the content field below a column-heads line
            const float barW = 66f, headH = 52f;
            Rect rowsR = new Rect(content.x, content.y + headH, content.width - barW - 10f, content.height - headH);
            float rowW = rowsR.width, rowH = rowW * 103f / 773f, pitch = rowH + 4f;
            rowsR.height = Mathf.Max(pitch, Mathf.Floor((rowsR.height + 4f) / pitch) * pitch - 4f);      // P2648: the viewport shows whole rows only (the last row was cut by the frame)
            // QA13 item 17: the name column takes everything up to the points block (names were cut to "IRON COVENAN..."), the points block is right-aligned and ends at the baked dragon banner (0.80 of the row)
            float nameX = rowW * 0.22f, nameW = rowW * 0.64f - nameX - 4f, ptsX = rowW * 0.68f, ptsW = rowW * 0.96f - ptsX;
            // one line sized DOWN to its width (16 px floor); only a name that still does not fit at 16 px is cut with an ellipsis
            Text FitName(Text t, string full, float w, int max)
            {
                int size = max;
                while (size > 16 && full.Length * size * 0.74f > w) size--;
                t.resizeTextForBestFit = false; t.fontSize = size;
                t.text = full.Length * size * 0.74f > w ? PlateTextField.TruncateWithEllipsis(full, w, size * 0.74f) : full;
                t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
                if (t.GetComponent<CinzelScreenSkin.SmallTextFloor>() == null) t.gameObject.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = 16;
                return t;
            }
            Text hn = Guild3D.Label(root, "Head_Name", guild ? "GUILD NAME" : "PLAYER", rowsR.x + nameX, content.y + 18f, nameW, 30f, 20, Guild3D.Gold, true, TextAnchor.MiddleLeft);
            hn.horizontalOverflow = HorizontalWrapMode.Overflow; hn.verticalOverflow = VerticalWrapMode.Overflow;
            Text hp = Guild3D.Label(root, "Head_Points", "POINTS", rowsR.x + ptsX, content.y + 18f, ptsW, 30f, 20, Guild3D.Gold, true, TextAnchor.MiddleRight);
            hp.horizontalOverflow = HorizontalWrapMode.Overflow; hp.verticalOverflow = VerticalWrapMode.Overflow;
            var scrollGo = new GameObject("RankScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(root, false);
            GuildKit.Place((RectTransform)scrollGo.transform, rowsR.x, rowsR.y, rowsR.width, rowsR.height);
            Image scrollImg = scrollGo.GetComponent<Image>(); scrollImg.color = new Color(0f, 0f, 0f, 0f); scrollImg.raycastTarget = true;
            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(scrollGo.transform, false);
            var contentRt = (RectTransform)contentGo.transform;
            contentRt.anchorMin = new Vector2(0, 1); contentRt.anchorMax = new Vector2(1, 1); contentRt.pivot = new Vector2(0, 1);
            contentRt.anchoredPosition = Vector2.zero;
            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.horizontal = false; sr.vertical = true; sr.content = contentRt; sr.viewport = (RectTransform)scrollGo.transform; sr.movementType = ScrollRect.MovementType.Clamped; sr.inertia = false;
            string[] crests = { "Badge_Helm_Silver", "Badge_Helm_Bronze", "Badge_Dragon_Gold", "Badge_Gem_Purple", "Badge_Gem_Teal" };
            int listed = 0;
            foreach (var e in entries)
            {
                if (e.Key <= 3) continue;
                Image rowPlate = RankingPiece(contentRt, "RankRow_" + e.Key, "GK_Rank_Row", 0f, listed * pitch, rowW, rowH);
                Text rankText = Guild3D.Label(rowPlate.transform, "Rank", e.Key.ToString(), 12f, 0f, 80f, rowH, 22, Guild3D.Gold, true);
                rankText.horizontalOverflow = HorizontalWrapMode.Overflow; rankText.verticalOverflow = VerticalWrapMode.Overflow;
                RankingPiece(rowPlate.transform, "Crest", "GK_Banner_Pole_1", rowW * 0.172f, (rowH - 42f) * 0.5f, 33f, 42f).preserveAspect = true;
                Text nm = Guild3D.Label(rowPlate.transform, "Name", NameOf(e.Value), nameX, 0f, nameW, rowH, 20, Guild3D.Ivory, true, TextAnchor.MiddleLeft);
                FitName(nm, NameOf(e.Value), nameW, 20);
                RankingPiece(rowPlate.transform, "PointsIcon", "GK_TimeChip", ptsX, (rowH - 26f) * 0.5f, 24f, 26f).preserveAspect = true;
                Text pt = Guild3D.Label(rowPlate.transform, "Points", PointsOf(e.Value), ptsX + 28f, 0f, ptsW - 28f, rowH, 20, Guild3D.Gold, true, TextAnchor.MiddleRight);
                FitName(pt, PointsOf(e.Value), ptsW - 28f, 20);
                listed++;
            }
            contentRt.sizeDelta = new Vector2(0f, Mathf.Max(10f, listed * pitch));
            if (listed == 0) Guild3D.Label(contentRt, "Empty", "No further entries.", 0f, 8f, rowW, 48f, 24, Guild3D.Ivory, false);
            Guild3D.AddScrollbar(root, sr, new Rect(content.xMax - barW, rowsR.y, barW, rowsR.height));

            // the podium (ranks 1-3 on the kit's three plinths)
            // R4-12 / FR-1b: the approved kit ships ONE fused 1-2-3 podium (Podiums_123_Fused): drawn once over the whole podium rect, not three copies of the trio.
            if (Resources.Load<Sprite>("UI/" + Guild3D.Rankings + "/pieces/Podiums_123_Fused") != null)      // P2648: the path lacked "UI/": the check failed and the fused piece was drawn three times
                RankingPiece(root, "Podium", "GK_Podium_1", podiumR.x, podiumR.y, podiumR.width, podiumR.height).preserveAspect = true;
            else
            {
                RankingPiece(root, "Podium", "GK_Podium_1", podiumR.x, podiumR.y, podiumR.width * 0.34f, podiumR.height).preserveAspect = true;
                RankingPiece(root, "Podium2", "GK_Podium_2", podiumR.x + podiumR.width * 0.33f, podiumR.y + 40f, podiumR.width * 0.34f, podiumR.height - 40f).preserveAspect = true;
                RankingPiece(root, "Podium3", "GK_Podium_3", podiumR.x + podiumR.width * 0.66f, podiumR.y + 55f, podiumR.width * 0.34f, podiumR.height - 55f).preserveAspect = true;
            }
            for (int rk = 1; rk <= 3; rk++)
            {
                Cc10Row r = null;
                foreach (var e in entries) if (e.Key == rk) { r = e.Value; break; }
                if (r == null) continue;
                int pi = rk - 1;
                Rect plate = new Rect(podiumR.x + plateX0[pi] * podiumR.width, podiumR.y + plateY0[pi] * podiumR.height, (plateX1[pi] - plateX0[pi]) * podiumR.width, (plateY1[pi] - plateY0[pi]) * podiumR.height);
                // the plinth name: one line sized down to 16 px; a longer name wraps to a second line (the plate is two 16 px lines high) and is cut with an ellipsis only past that
                Text pn = Guild3D.Label(root, "PodiumName_" + rk, NameOf(r), plate.x + 5f, plate.y, plate.width - 10f, plate.height, 18, Guild3D.Ivory, true);
                {
                    string pFull = NameOf(r); float pw = plate.width - 10f; int psz = 18;
                    while (psz > 16 && pFull.Length * psz * 0.74f > pw) psz--;
                    bool twoLines = pFull.Length * psz * 0.74f > pw;
                    pn.resizeTextForBestFit = false; pn.fontSize = psz; pn.verticalOverflow = VerticalWrapMode.Overflow;
                    pn.horizontalOverflow = twoLines ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
                    if (twoLines) pn.text = PlateTextField.TruncateWithEllipsis(pFull, pw * 2f - 12f, psz * 0.74f);
                    if (pn.GetComponent<CinzelScreenSkin.SmallTextFloor>() == null) pn.gameObject.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = 16;
                }
                Image ppBack = FlatRect(root, "PodiumPointsBack_" + rk, plate.center.x - 60f, plate.yMax + 4f, 120f, 30f, new Color(0.02f, 0.03f, 0.06f, 0.65f));
                Text pp = Guild3D.Label(root, "PodiumPoints_" + rk, PointsOf(r), plate.center.x - 100f, plate.yMax + 4f, 200f, 30f, 22, Guild3D.Gold, true);
                pp.resizeTextForBestFit = false; pp.fontSize = 22; pp.horizontalOverflow = HorizontalWrapMode.Overflow; pp.verticalOverflow = VerticalWrapMode.Overflow;
            }

            // YOU strip under the list: crown in the portrait well, "YOU: #3" left, the points right (inside the strip's measured text field)
            if (you != null)
            {
                float yw = 520f, yh = yw * 145f / 686f;
                Rect strip = new Rect(panelR.x + (panelR.width - yw) * 0.5f, panelR.yMax + 6f, yw, yh);
                Image foot = RankingPiece(root, "RankYou", "GK_YourGuild_Strip_Laurel", strip.x, strip.y, strip.width, strip.height);
                // QA13 item 17: the strip already carries its own crown in the round window (a second crown was drawn over it and the text started on the window's rim): text starts clear of the window (0.25) and stops at the baked banner (0.80)
                Rect tf = new Rect(0.25f * yw, 0.16f * yh, 0.55f * yw, 0.52f * yh);
                Text yl = Guild3D.Label(foot.transform, "YouRank", you.Title.ToUpperInvariant(), tf.x, tf.y, tf.width * 0.5f, tf.height, 22, Guild3D.Gold, true, TextAnchor.MiddleLeft);
                yl.horizontalOverflow = HorizontalWrapMode.Overflow; yl.verticalOverflow = VerticalWrapMode.Overflow;
                Text yp = Guild3D.Label(foot.transform, "YouPoints", PointsOf(you), tf.x + tf.width * 0.5f, tf.y, tf.width * 0.5f, tf.height, 22, Guild3D.Gold, true, TextAnchor.MiddleRight);
                yp.horizontalOverflow = HorizontalWrapMode.Overflow; yp.verticalOverflow = VerticalWrapMode.Overflow;
            }
            return true;
        }

        private static Sprite RankingSprite(string piece)
        {
            string bound = piece switch
            {
                "GK_Title_Plate" => "Panel_Frame",
                "GK_List_Panel" => "Panel_Frame",
                "GK_Rank_Row" => "Row_Rank_Normal",
                "GK_Podium_1" => "Podiums_123_Fused",
                "GK_Podium_2" => "Podiums_123_Fused",
                "GK_Podium_3" => "Podiums_123_Fused",
                "GK_Banner_Pole_1" => "Badge_Helm_Silver",
                "GK_TimeChip" => "Icon_Diamond_Gold",
                "GK_YourGuild_Strip_Laurel" => "Row_You_Green",
                _ => piece
            };
            Sprite primary = Resources.Load<Sprite>("UI/GuildRankings3DV1/pieces/" + bound);
            if (primary != null) return primary;
            primary = Resources.Load<Sprite>("UI/GuildPieces4DV2/Rankings/" + piece);
            if (primary != null) return primary;
            string fallback = piece switch
            {
                "GK_Back_Button" => "Close_Button",
                _ => null
            };
            return fallback == null ? null : Resources.Load<Sprite>(Guild3D.Rankings + "/" + fallback);
        }
        private static Image RankingPiece(Transform parent, string name, string piece, float x, float y, float w, float h)
        {
            Sprite sp = RankingSprite(piece); var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
            Guild3D.PlaceTopLeft((RectTransform)go.transform, x, y, w, h); Image img = go.GetComponent<Image>(); img.sprite = sp; img.type = Image.Type.Simple; img.preserveAspect = false; img.raycastTarget = false; return img;
        }

        private bool _worldMapWasOffline;
        private bool _worldMapSeenOnline;

        private void Render()
        {
            if (_content == null) return;
            StyleTabs();
            ClearBoardRoot();
            // Reconnect refresh: Offline -> Online while the World Map is open re-reads the server snapshot and region
            // once; nothing is replayed or assumed locally.
            bool offlineNow = _client.Connection != Cc10Connection.Online;
            if (_worldMapWasOffline && !offlineNow && _active == Cc10SystemId.WorldMap)
            {
                _worldMapWasOffline = false;
                _ = RefreshWorldMapDataAsync();
            }
            else if (offlineNow) _worldMapWasOffline = _worldMapSeenOnline; // only a real drop after being online counts as a reconnect
            else _worldMapSeenOnline = true;

            // Same reconnect rule for Rankings and Territory: re-read the server's season source, ranking view and
            // guild state once; nothing is replayed locally.
            if (offlineNow) _rtWasOffline = _rtSeenOnline;
            else
            {
                _rtSeenOnline = true;
                if (_rtWasOffline)
                {
                    _rtWasOffline = false;
                    if (_active == Cc10SystemId.IndividualRankings || _active == Cc10SystemId.GuildRankings) ReconnectRankings();
                    else if (_active == Cc10SystemId.GuildTerritory) ReconnectTerritory();
                }
            }
            ApplySurfaceLayout();
            if (_baseActionBar != null)
                for (int bi = _baseActionBar.childCount - 1; bi >= 0; bi--) DestroyImmediate(_baseActionBar.GetChild(bi).gameObject);
            RefreshFeatureBackdrop();
            bool isRanking = _active == Cc10SystemId.IndividualRankings || _active == Cc10SystemId.GuildRankings;
            if (_seasonBar != null) _seasonBar.SetActive(false);
            bool isGuildHall = _active == Cc10SystemId.GuildHallManagement;
            if (_guildHallSubTabBar != null) _guildHallSubTabBar.SetActive(isGuildHall);

            Cc10SectionVm vm;
            if (isRanking)
            {
                // Host gap closure: GetRankingView's season context comes from whatever the player
                // typed into SeasonBar via LoadRankingSeason - never invented here. Only render the
                // cached view when it actually matches the requested scope, so a Guild fetch never
                // silently appears under Individual (or vice versa).
                string wantScope = _active == Cc10SystemId.GuildRankings ? Cc10RankingScope.Guild : Cc10RankingScope.Individual;
                Cc10RankingViewDto view = _client.RankingViewScope == wantScope ? _client.RankingView : null;
                bool sandboxDemo = MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled && view == null;
                if (sandboxDemo) view = DemoCc10FrontierGateway.DemoRanking(wantScope);
                vm = Cc10ViewModels.BuildRanking(_client, _active, view);

                // MS-CC11-024/034: real, truthful ranking-season state (BE-CC11-005
                // GetRankingSeasonSource) - never a guessed/invented season. This is a client-side
                // gap closure only, never authors a season id/state itself; it just surfaces the
                // real server answer as one of loading/offline/closed/stale/current, ahead of
                // whatever ranking rows BuildRanking already renders above.
                if (sandboxDemo)
                {
                    Cc10RankingSeasonSourceDto season = DemoCc10FrontierGateway.DemoSeason();
                    vm.Rows.Insert(0, new Cc10Row { Title = "Season", Detail = "Current season: " + season.seasonId, EntityKey = "season-source" });
                }
                else if (_client.Connection != Cc10Connection.Online)
                {
                    vm.Rows.Insert(0, new Cc10Row { Title = "Season", Detail = Cc10Copy.Offline, EntityKey = "season-source" });
                }
                else if (_client.LastRankingSeasonSourceRefresh == Cc10ReadRefresh.NotAttempted)
                {
                    _ = _client.RefreshRankingSeasonSourceAsync();
                    vm.Rows.Insert(0, new Cc10Row { Title = "Season", Detail = "Loading...", EntityKey = "season-source" });
                }
                else if (_client.LastRankingSeasonSourceRefresh != Cc10ReadRefresh.Accepted)
                {
                    vm.Rows.Insert(0, new Cc10Row { Title = "Season", Detail = "Season details will appear here.", EntityKey = "season-source" });
                }
                else
                {
                    Cc10RankingSeasonSourceDto season = _client.RankingSeasonSource;
                    string detail = season == null ? "No season currently active."
                        : season.state == Cc10SeasonState.Archived ? "Season closed."
                        : season.state == Cc10SeasonState.Frozen || season.state == Cc10SeasonState.Created
                            ? "Season data may be stale (" + season.state + ")."
                        : "Current season: " + season.seasonId + " (" + season.state + ")";
                    vm.Rows.Insert(0, new Cc10Row { Title = "Season", Detail = detail, EntityKey = "season-source" });
                    string autoKey = wantScope + "|" + (season != null ? season.seasonId : string.Empty);
                    if (season != null && !string.IsNullOrEmpty(season.seasonId) && view == null && _autoRankingKey != autoKey)
                    {
                        _autoRankingKey = autoKey;
                        LoadRankingSeason(wantScope, season.seasonId);
                    }
                }
            }
            else if (isGuildHall)
            {
                // Same lazy-load-once shape as GuildTerritory's own GetGuildHallManagement fetch below -
                // GuildId is already resolved by the real Empire -> Frontier entry flow (WH 0e34c53b) before
                // this shell is even usable, so nothing is invented here, only read once known.
                if (!string.IsNullOrEmpty(_client.GuildId) && _client.LastGuildManagementRefresh == Cc10ReadRefresh.NotAttempted)
                    _ = _client.RefreshGuildHallManagementAsync();
                vm = Cc10ViewModels.BuildGuildHallSection(_client, _guildHallSubTab);
            }
            else if (_active == Cc10SystemId.GuildTerritory)
            {
                vm = Cc10ViewModels.Build(_client, _active, _cards?.Invoke());
                // Host gap closure: the per-guild contribution ledger (GetGuildState) is a separate
                // query from the main snapshot's contest districts - append it when the host has
                // supplied a guild id and it has been loaded, without touching the districts rows.
                string guildId = _guildId?.Invoke();
                if (!string.IsNullOrEmpty(guildId))
                {
                    if (_client.GuildSnapshot == null && !_guildStateRequested)
                    {
                        _guildStateRequested = true;
                        _ = _client.RefreshGuildStateAsync(guildId);
                    }
                    // The ledger VM also carries the truthful state (loading / offline / unavailable / stale / empty).
                    Cc10SectionVm ledger = Cc10ViewModels.BuildGuildTerritory(_client, _callerPseudonym?.Invoke() ?? string.Empty);
                    if (!string.IsNullOrEmpty(ledger.Banner))
                        vm.Rows.Add(new Cc10Row { Title = "Guild territory", Detail = ledger.Banner, EntityKey = "territory-state" });
                    vm.Rows.AddRange(ledger.Rows);
                }

                // MS/GUI-CC11-015: GetGuildHallManagement is consumed only when the client's own
                // real, identity-verified GuildId is known (Cc10FrontierClient.GuildId, set only
                // from GetCallerGuildIdentity/GetGuildState) - never the guildless case, and never
                // an invented id. A guildless player simply never triggers this fetch.
                if (!string.IsNullOrEmpty(_client.GuildId))
                {
                    if (_client.LastGuildManagementRefresh == Cc10ReadRefresh.NotAttempted)
                        _ = _client.RefreshGuildHallManagementAsync();
                    else if (_client.LastGuildManagementRefresh == Cc10ReadRefresh.Accepted && _client.GuildManagement != null)
                    {
                        vm.Rows.Add(new Cc10Row
                        {
                            Title = "Guild Hall",
                            Detail = _client.GuildManagement.members.Length + " member(s)",
                            EntityKey = "GuildHallManagement",
                        });
                    }
                }
            }
            else
            {
                vm = Cc10ViewModels.Build(_client, _active, _cards?.Invoke());
                // MS-EMPIRE-RESEARCH-BUILDINGS-001: Guild Research must stay read-only until a real
                // guild identity is wired in, same as GuildTerritory above - the client never assumes
                // membership. Only the not-yet-started "Start (guild)" rows are gated here; a row
                // reflecting an already-started server instance (Complete/Cancel) is left alone, since
                // its existence already implies the server accepted a prior, server-validated Start.
                if (_active == Cc10SystemId.GuildResearch && string.IsNullOrEmpty(_guildId?.Invoke()))
                {
                    foreach (Cc10Row row in vm.Rows)
                    {
                        if (row.ActionLabel != null && row.ActionLabel.StartsWith("Start"))
                        {
                            row.ActionEnabled = false;
                            row.DisabledReason = Cc10Copy.NoGuild;
                        }
                    }
                }

                if (_active == Cc10SystemId.IndividualResearch) // Guild Research shows its nodes directly as the UX62 tree (no domain hub)
                    ApplyResearchHubDrill(vm);
            }
            // Unavailable state (no server state / unsupported system): ONE framed panel with the one line, instead of a thin strip
            // over a large empty list. World Map uses the approved copy-deck line (docs/HOME_COPY_DECK_2026-10-07.md).
            bool compactUnavailable = vm.Rows.Count == 0 && vm.ReadOnly && !string.IsNullOrEmpty(vm.Banner)
                && (!_client.HasState || !Cc10ViewModels.HasQuerySupport(_active));
            string bannerLine = vm.Banner;
            if (compactUnavailable && _active == Cc10SystemId.WorldMap && vm.Banner != Cc10Copy.InFlight)
                bannerLine = WorldMapUnavailableLine;
            _banner.text = bannerLine;
            ApplyBannerLayout(compactUnavailable);
            if (_scrollRt != null) _scrollRt.GetComponent<Image>().enabled = !compactUnavailable;

            for (int c = _content.childCount - 1; c >= 0; c--)
                DestroyImmediate(_content.GetChild(c).gameObject);

            // WH-24: the ranking sections draw the approved UX59 Rankings layout (podium for the top three, kit row plates for the rest,
            // a "your" footer) from the same server rows; nothing is added or re-sorted.
            float boardHeight = 0f;
            bool rankingBoard = false;
            // WH-29: Cargo Mission on the approved selection shell (two windows + bottom bar), drawn outside the scroll; the generic rows and the
            // old selection panel are skipped only while this board is drawn (every gate stays: it draws only for an accepted, online, enabled catalogue).
            bool cargoBoard = !rankingBoard && (((_active == Cc10SystemId.IndividualRankings || _active == Cc10SystemId.GuildRankings) && RenderRankingBoard(vm))
                || (_active == Cc10SystemId.Cargo && RenderCargoBoard(vm))
                || (_active == Cc10SystemId.Missions && RenderMissionsScreen(vm))
                || (_active == Cc10SystemId.Minigame && RenderVeinRelayLobby(vm))
                || (_active == Cc10SystemId.GuildResearch && RenderResearchConstellation(vm)) // WH-46
                || (_active == Cc10SystemId.WorldMap && RenderWorldMapScreen(vm)));
            if (_scrollRt != null) _scrollRt.gameObject.SetActive(!cargoBoard);
            if (cargoBoard && (_active == Cc10SystemId.Missions || _active == Cc10SystemId.Cargo)) DropFeatureBackdrop();
            if (cargoBoard) rankingBoard = true;
            if (!rankingBoard) rankingBoard = RenderSectionBoard(vm, out boardHeight); // WH-26: UX62 / UX64 boards (research tree, tavern, missions, journal)
            float y = rankingBoard ? boardHeight : 0;
            foreach (Cc10Row row in rankingBoard ? (IEnumerable<Cc10Row>)System.Array.Empty<Cc10Row>() : vm.Rows)
            {
                Cc10Row captured = row;
                var rowGo = new GameObject("Row_" + row.EntityKey, typeof(RectTransform));
                rowGo.transform.SetParent(_content, false);
                var rt = (RectTransform)rowGo.transform;
                rt.anchorMin = new Vector2(0, 1);
                rt.anchorMax = new Vector2(1, 1);
                rt.pivot = new Vector2(0, 1);
                rt.offsetMin = new Vector2(8, -(y + RowH) + 4f);
                rt.offsetMax = new Vector2(-8, -y);
                // WH-21: every list row is a kit row plate.
                Image rowPlate = rowGo.AddComponent<Image>();
                rowPlate.raycastTarget = false;
                rowPlate.color = GuildKit.RowFill;
                GuildKit.AddRing(rowPlate, GuildKit.RowRing, GuildKit.RingDim);

                // ExplicitlyUnowned is a deliberate neutral state from the Frontier handoff:
                // it is not an enrollable/unclaimed district and must not inherit a guild token,
                // beacon, prompt, or action from the normal contest states.
                if (IsExplicitlyUnowned(row))
                {
                    rowPlate.color = new Color(0.12f, 0.13f, 0.15f, 1f);
                }

                float titleLeft = 40f;
                Sprite marker = RowStateSprite(_active, row) ?? RowMarkerSprite(_active);
                if (marker != null)
                {
                    Image markerImg = Panel("Marker", rt, titleLeft, (RowH - 48f) / 2f, 48f, 48f, Color.white);
                    markerImg.sprite = marker;
                    markerImg.type = Image.Type.Simple;
                    markerImg.preserveAspect = true;
                    markerImg.raycastTarget = false;
                    titleLeft += 56f;
                }
                Text rowTitle = Label("Title", rt, titleLeft, 8, 900 - titleLeft + 24f, 40, row.Title, 30, TextAnchor.MiddleLeft);
                rowTitle.font = GuildKit.Bold;
                rowTitle.color = GuildKit.Gold;
                rowTitle.resizeTextForBestFit = true;
                rowTitle.resizeTextMinSize = 18;
                rowTitle.resizeTextMaxSize = 30;
                if (!string.IsNullOrEmpty(row.GuildColorToken) && !IsExplicitlyUnowned(row))
                {
                    // Guild colour chip: the server's opaque token -> the client's fixed palette; an unknown or
                    // malformed token shows a neutral chip, never a guessed colour. Decorative, non-raycast.
                    int? chipIndex = GuildColorIndexFromToken(row.GuildColorToken);
                    Image chip = Panel("GuildChip", rt, 940f, (RowH - 32f) / 2f, 32f, 32f,
                        chipIndex.HasValue ? GuildPaletteColor(chipIndex.Value) : NeutralGuildChipColor);
                    chip.raycastTarget = false;
                }
                bool researchNodeRow = (_active == Cc10SystemId.IndividualResearch || _active == Cc10SystemId.GuildResearch)
                    && !string.IsNullOrEmpty(_researchDomainDrill) && string.IsNullOrEmpty(_researchNodeDrill)
                    && row.Payload.ContainsKey("nodeId");
                if (researchNodeRow)
                {
                    // Tapping the node's own title/detail area opens its detail; the Action button (created below, so on
                    // top) keeps its existing behavior untouched.
                    var openGo = new GameObject("Open", typeof(RectTransform), typeof(Image), typeof(Button));
                    openGo.transform.SetParent(rt, false);
                    Place((RectTransform)openGo.transform, 0, 0, 1824 - 24 - 240 - 16, RowH);
                    Image openImg = openGo.GetComponent<Image>();
                    openImg.color = new Color(1f, 1f, 1f, 0f);
                    string openNodeId = row.EntityKey;
                    openGo.GetComponent<Button>().onClick.AddListener(() => { _researchNodeDrill = openNodeId; Render(); });
                    // Visible cue (existing Label styling, muted gold like a link): the title area is a button that opens
                    // the node detail. The whole 96 px-tall title area is the hit region; the label is non-raycast.
                    Text detailsCue = Label("Label", (RectTransform)openGo.transform, 1824 - 24 - 240 - 16 - 196, (RowH - 40f) / 2f, 180, 40,
                        Cc10ViewModels.ResearchNodeDetailsLabel, 22, TextAnchor.MiddleRight);
                    detailsCue.color = new Color(0.95f, 0.8f, 0.45f, 1f);
                }
                string detail = row.Detail;
                if (row.HasAction && !row.ActionEnabled && !string.IsNullOrEmpty(row.DisabledReason))
                    detail = row.DisabledReason;
                Label("Detail", rt, titleLeft, 48, 1200, 40, detail, 22, TextAnchor.MiddleLeft).color = new Color(1, 1, 1, 0.7f);

                if (row.HasAction)
                {
                    // Research hub navigation rows are local drill-state changes, never a real
                    // server command - RunRow (the one place ExecuteAsync is ever called) is never
                    // reached for these two synthetic endpoints.
                    Action onClick = captured.Endpoint == ResearchHubOpenDomainEndpoint
                        ? (Action)(() => { _researchDomainDrill = captured.EntityKey; Render(); })
                        : captured.Endpoint == ResearchHubBackEndpoint
                            ? (Action)(() => { _researchDomainDrill = null; _researchNodeDrill = null; Render(); })
                            : captured.Endpoint == ResearchNodeBackEndpoint
                                ? (Action)(() => { _researchNodeDrill = null; Render(); })
                                : () => RunRow(captured);
                    Button b = AddButton("Action", rt, 1824 - 24 - 240, (RowH - MinTouch) / 2f, 240, MinTouch,
                        row.ActionLabel, onClick);
                    AnchorRight(b, 24f, (RowH - MinTouch) / 2f);
                    b.interactable = row.ActionEnabled;
                }
                y += RowH;
            }
            _content.sizeDelta = new Vector2(0, y);

            // Host gap closure: an Active session has no path from "Abandon" to actually submitting a
            // result - open the play surface, which is the only place a proof/score is produced, and
            // only from a real, live session the server created.
            Cc10MinigameSessionDto activeSession = _client.Snapshot?.minigame;
            bool sessionIsPlayable = activeSession != null
                && (activeSession.status == Cc10MinigameStatus.Started || activeSession.status == Cc10MinigameStatus.Active);
            if (_active == Cc10SystemId.Minigame && sessionIsPlayable && !vm.ReadOnly && _scrollRt != null && _scrollRt.gameObject.activeSelf)
            {
                float playY = Mathf.Min(y + 8f, RefH - 96f - MinTouch);
                AddButton("Btn_PlayMinigame", _content, RefW - 96 - 24 - 260, playY, 260, MinTouch, "Open Play Surface",
                    () => OpenMinigamePlaySurface(activeSession));
            }

            if (_active == Cc10SystemId.Missions && Application.isPlaying && Root != null) VanguardHowTo.Attach(Root, VanguardMode.Missions);      // CR-632 (C15): the Missions screen is the Expedition entry the Vanguard hub opens; its first-run card shows once (GOT IT records it), then only the "?" button
            if (_active == Cc10SystemId.Minigame && Application.isPlaying && Root != null) VanguardHowTo.AttachHelp(Root, VanguardMode.VeinRelay);      // CR-584: the "?" that reopens the Vein Relay card

            // CC12-MS-WORLDMAP-REOPEN-SHELL-107: explicit Product override - the 656c3c2b
            // deferral gate on the spatial (pan/zoom) view is superseded. World Map stays in beta
            // inspection scope; the spatial presentation shell is visible again.
            if (_active == Cc10SystemId.WorldMap && !cargoBoard)
            {
                RenderNpcMarkers(y + 8f); // D79: NPC spots are markers on the World Map
                // D66: Guild Territory is a layer of the World Map. This opens the existing GuildTerritory view; Back returns here.
                AddButton("Btn_TerritoryLayer", _content, RefW - 96 - 24 - 260 - 276, y + 8, 260, MinTouch, "Territory", OpenTerritoryFromWorldMap);
                if (vm.ReadOnly || _client.Snapshot == null) y += RowH;
            }
            if (_active == Cc10SystemId.WorldMap && !cargoBoard && !vm.ReadOnly && _client.Snapshot != null)
            {
                AddButton("Btn_OpenMap", _content, RefW - 96 - 24 - 260, y + 8, 260, MinTouch, "Open Map View",
                    OpenWorldMapSpatialView);
                y += RowH;
            }

            if (_active == Cc10SystemId.WorldMap && !cargoBoard) RenderWorldMapBasePanel(y);
            if (_active == Cc10SystemId.IndividualResearch) RenderAcademyResearchPanel(y);
            if (_active == Cc10SystemId.Cargo && !cargoBoard) RenderCargoSelectionPanel(y);
        }

        private void RenderWorldMapBasePanel(float y)
        {
            RenderWorldMapNpcDetailWell();
            if (!_baseSnapshotRequested && _client.LastBaseSnapshotRefresh == Cc10ReadRefresh.NotAttempted)
            {
                _baseSnapshotRequested = true;
                _ = RefreshWorldMapDataAsync();
                Render();
                return;
            }

            // CC12-MS-METAGAME-RUNTIME-018 (real build screenshot): the top-level banner
            // (Render()'s _banner.text = vm.Banner, set just above from Cc10ViewModels.Build's own
            // Connection/IsSystemDisabled check) already tells the player they're offline/disabled
            // for the WHOLE screen - this section used to print its own second, separate
            // "Your Base" + Offline/SystemDisabled line underneath, visibly duplicating the exact
            // same message the player already sees at the top. Skip this section entirely (not
            // even the "Your Base" title) rather than repeat it.
            if (_client.Connection != Cc10Connection.Online || _client.IsSystemDisabled(Cc10SystemId.WorldMap))
            {
                _content.sizeDelta = new Vector2(0, y);
                return;
            }

            Label("BaseSectionTitle", _content, 24, y + 12, 600, 40, "Your Base", 26, TextAnchor.MiddleLeft);
            y += 56;
            string mapNote = WorldMapRefreshNote(_client.LastWorldMapRefresh);
            if (mapNote != null)
            {
                Label("MapSnapshotNotice", _content, 24, y + 4, 900, 36, mapNote, 20, TextAnchor.MiddleLeft);
                y += 44;
            }
            if (_client.LastBaseSnapshotRefresh != Cc10ReadRefresh.Accepted)
            {
                Label("BaseStaleNotice", _content, 24, y + 8, 900, 40, "Open the World Map to refresh your base.", 22, TextAnchor.MiddleLeft);
                _content.sizeDelta = new Vector2(0, y + RowH);
                return;
            }

            if (_client.LastWorldMapRegionRefresh == Cc10ReadRefresh.NotAttempted)
            {
                _ = RefreshWorldMapRegionFromAuthoritativeBoundsAsync();
            }

            string status = _client.BasePlacement != null ? _client.BasePlacement.status : Cc10WorldMapBaseStatus.Unplaced;
            string statusLine = status == Cc10WorldMapBaseStatus.Placed ? "Base at " + _client.BasePlacement.baseNodeId
                : status == Cc10WorldMapBaseStatus.RelocationPending ? "Relocating to " + _client.BasePlacement.pendingNodeId + "..."
                : status == Cc10WorldMapBaseStatus.Relocated ? "Base relocated to " + _client.BasePlacement.baseNodeId
                : "No base placed yet.";
            Label("BaseStatus", _content, 24, y + 8, 900, 40, statusLine, 22, TextAnchor.MiddleLeft);
            y += RowH;

            y = RenderWorldMapMarkerNavigator(y);

            bool relocationPending = status == Cc10WorldMapBaseStatus.RelocationPending;
            bool hasBase = status == Cc10WorldMapBaseStatus.Placed
                || status == Cc10WorldMapBaseStatus.Relocated
                || relocationPending;
            if (hasBase)
            {
                // CC11-MS-NAV-001: a placed base's own real destination is Empire - the same
                // screen this whole Frontier shell already overlays (OpenCc10Frontier adds this
                // presenter onto EmpirePresenter's own GameObject), so this reuses the exact same
                // _onBack the header's Btn_Back already calls. Shown whenever a real base exists,
                // including during a relocation cooldown - the player still has a base to enter.
                // N2: no "Enter Base" while base placement is deferred; Back is the only way out of this shell.

                long cooldownMs = _client.BaseSnapshot != null && _client.BaseSnapshot.cooldownUntilUtc.HasValue
                    ? _client.Clock.RemainingMs(_client.BaseSnapshot.cooldownUntilUtc.Value)
                    : 0;
                if (cooldownMs > 0)
                {
                    Label("BaseCooldown", _content, 24, y + 8, 900, 40,
                        "Relocation cooldown: " + Cc10ServerClock.FormatRemaining(cooldownMs), 22, TextAnchor.MiddleLeft);
                    _content.sizeDelta = new Vector2(0, y + RowH);
                    return;
                }

                if (relocationPending)
                {
                    AddButton("Btn_RefreshBase", _content, 280, y - MinTouch - 16f, 240, MinTouch,
                        "Refresh", () => { _ = RetryActiveSection(); });
                    Label("BaseRelocationPendingNotice", _content, 24, y, 900, 40,
                        "Relocation is still pending on the server. Refresh to check its status.",
                        20, TextAnchor.MiddleLeft);
                    _content.sizeDelta = new Vector2(0, y + RowH);
                    return;
                }
            }

            if (!string.IsNullOrEmpty(_baseResultNote))
            {
                Label("BaseResultNote", _content, 24, y + 4, 1500, 36, _baseResultNote, 22, TextAnchor.MiddleLeft);
                y += 44f;
            }
            string eligibility = _client.BaseSnapshot != null ? _client.BaseSnapshot.eligibilityState : null;
            if (!string.IsNullOrEmpty(eligibility))
            {
                // Opaque server label, shown verbatim as context - never interpreted client-side.
                Label("BaseEligibility", _content, 24, y + 4, 1500, 32, "Eligibility: " + eligibility, 20, TextAnchor.MiddleLeft);
                y += 40f;
            }

            // CC12-MS-WORLDMAP-CONTRACT-BINDING-159: the blanket WorldMapPlacementMutationApproved
            // safety gate is replaced by real, canonical BE-backed checks - CanAttemptBasePlacement
            // below, derived only from accepted server snapshot/region fields. The region's
            // validPlacement and occupiedByYou flags, plus matching CAS versions, are the sole
            // candidate gate; no client coordinate or eligibility rule is invented here.
            // Cells wrap into rows inside the vertical scroll: nothing is ever pushed past the right edge, so every
            // server-provided cell stays reachable. Ids and order are the server's, verbatim.
            const float chipStep = 168f;
            int chipsPerRow = Mathf.Max(1, (int)((RefW - 96f - 24f) / chipStep));
            int chipIndex = 0;
            IEnumerable<string> cells = _client.WorldMapRegion != null && _client.WorldMapRegion.cells != null
                ? _client.WorldMapRegion.cells.Where(c => c != null && c.validPlacement && !c.occupiedByYou).Select(c => c.nodeId)
                : _client.BaseCells;
            foreach (string cell in cells.Where(c => !string.IsNullOrEmpty(c)).Distinct())
            {
                string captured = cell;
                bool selected = cell == _baseSelectedCellId;
                float cx = 24f + (chipIndex % chipsPerRow) * chipStep;
                float cy = y + (chipIndex / chipsPerRow) * (MinTouch + 8f);
                Button chip = AddButton("BaseCell_" + cell, _content, cx, cy, 160, MinTouch, cell,
                    () => { _baseSelectedCellId = captured; _baseConfirmPending = false; _baseResultNote = string.Empty; Render(); });
                chip.GetComponent<Image>().color = selected ? new Color(0.30f, 0.55f, 0.35f, 1f) : new Color(0.22f, 0.26f, 0.36f, 1f);
                chip.interactable = !_baseProcessing && !_baseConfirmPending;
                chipIndex++;
            }
            int chipRows = Mathf.Max(1, (chipIndex + chipsPerRow - 1) / chipsPerRow);
            y += chipRows * (MinTouch + 8f) + 8f;

            string opLabel = hasBase ? "Relocate" : "Place";
            // The action controls live in the FIXED BaseActionBar (below the scroll), so Place/Relocate/Confirm/Cancel never move
            // with the node list. Behavior, CAS and request ids are unchanged.
            if (_baseProcessing)
            {
                // Processing: the one action is locked and says so; nothing else on this panel is
                // tappable until the server answers (RunBaseAction restores state in every outcome).
                Button busy = AddButton("Btn_BaseAction", _baseActionBar, 0, 0, 240, MinTouch, "Processing...", () => { });
                busy.interactable = false;
            }
            else if (_baseConfirmPending && !string.IsNullOrEmpty(_baseSelectedCellId))
            {
                // Modal-local confirmation: Confirm runs the call, Cancel only dismisses this step
                // (never the screen's Back). The cell id is the server's opaque id, shown as-is.
                AddButton("Btn_BaseConfirm", _baseActionBar, 0, 0, 240, MinTouch, "Confirm", () => RunBaseAction(hasBase));
                AddButton("Btn_BaseCancel", _baseActionBar, 256, 0, 240, MinTouch, "Cancel",
                    () => { _baseConfirmPending = false; Render(); });
                Label("BaseConfirmPrompt", _baseActionBar, 520, 8, 1200, 40,
                    opLabel + " base at " + _baseSelectedCellId + "?", 24, TextAnchor.MiddleLeft);
            }
            else
            {
                Button actionBtn = AddButton("Btn_BaseAction", _baseActionBar, 0, 0, 240, MinTouch, opLabel,
                    () => { _baseConfirmPending = true; _baseResultNote = string.Empty; Render(); });
                actionBtn.interactable = CanAttemptBasePlacement && !string.IsNullOrEmpty(_baseSelectedCellId);
            }
            y += 24f;
            if (CanAttemptBasePlacement && (_client.WorldMapRegion == null || _client.WorldMapRegion.cells == null
                || !_client.WorldMapRegion.cells.Any(c => c != null && c.validPlacement && !c.occupiedByYou)))
            {
                // Real, data-driven: reached this far only when online/enabled/accepted (the
                // early returns above already ruled those out), so an empty real candidate list
                // is the one remaining truthful reason to show.
                Label("BaseNoCandidatesNotice", _content, 24, y, 1200, 32,
                    "No eligible locations available right now.", 18, TextAnchor.MiddleLeft);
                y += 40f;
            }

            _content.sizeDelta = new Vector2(0, y);
        }

        /// <summary>Ordered, non-spatial marker inspection. Marker ids, labels, status and
        /// actions are displayed only when the server supplied them; no screen position or
        /// mission route is inferred from a marker.</summary>
        private float RenderWorldMapMarkerNavigator(float y)
        {
            Cc10WorldMapMarkerDto[] markers = _client.WorldMapRegion != null && _client.WorldMapRegion.markers != null
                ? _client.WorldMapRegion.markers
                : _client.BaseSnapshot != null ? _client.BaseSnapshot.markers : null;
            if (markers == null || markers.Length == 0) return y;
            Label("WorldMapMarkersTitle", _content, 24, y + 8, 900, 36, "Server markers", 24, TextAnchor.MiddleLeft);
            y += 48f;
            foreach (Cc10WorldMapMarkerDto marker in markers.Where(m => m != null && !string.IsNullOrEmpty(m.id)))
            {
                string id = marker.id;
                string label = string.IsNullOrEmpty(marker.displayName) ? id : marker.displayName;
                string detail = string.IsNullOrEmpty(marker.status) ? label : label + " — " + marker.status;
                Button button = AddButton("WorldMapMarker_" + id, _content, 24, y, 720, MinTouch, detail,
                    () => { _worldMapSelectedMarkerId = id; Render(); });
                button.interactable = true;
                y += MinTouch + 8f;
                if (_worldMapSelectedMarkerId == id)
                {
                    string actions = marker.actions == null || marker.actions.Length == 0
                        ? "No supported action is available."
                        : "Available server actions: " + string.Join(", ", marker.actions);
                    Label("WorldMapMarkerDetail_" + id, _content, 40, y, 900, 40, actions, 18, TextAnchor.MiddleLeft);
                    y += 48f;
                }
            }
            return y + 8f;
        }

        /// <summary>Decorative NPC hotspot/detail well from the approved data-free handoff.
        /// It carries no label, coordinates, ownership or action; the existing row/navigator
        /// controls remain the sole interaction owners.</summary>
        private void RenderWorldMapNpcDetailWell()
        {
            const string name = "WorldMapNpcHotspotDetailWell";
            Transform existing = Root != null ? Root.Find(name) : null;
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing.gameObject);
            if (Root == null) return;

            Sprite sprite = Resources.Load<Sprite>("UI/EmpireWorldMapV1/WorldMap_NPC_Hotspot_DetailWell_512x512");
            if (sprite == null)
            {
                Debug.LogWarning("[WorldMap] Missing sprite at Resources/UI/EmpireWorldMapV1/WorldMap_NPC_Hotspot_DetailWell_512x512");
                return;
            }
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(Root, false);
            RectTransform rect = (RectTransform)go.transform;
            Place(rect, 1420f, 250f, 360f, 360f);
            Image image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        /// <summary>CC12-MS-WORLDMAP-CONTRACT-BINDING-159: real, canonical BE-backed permission
        /// check for Place/Relocate, replacing the prior artificial always-false safety gate.
        /// True only when the server connection is Online, the World Map system is not disabled,
        /// the base snapshot was actually Accepted (not stale/absent/offline), and the server
        /// returned at least one real placement-eligible cell. Every input is a real field already
        /// on Cc10FrontierClient/Cc10WorldMapBaseSnapshotResult - nothing here is invented.</summary>
        private bool CanAttemptBasePlacement =>
            _client.Connection == Cc10Connection.Online
            && !_client.IsSystemDisabled(Cc10SystemId.WorldMap)
            && _client.LastBaseSnapshotRefresh == Cc10ReadRefresh.Accepted
            && _client.LastWorldMapRegionRefresh == Cc10ReadRefresh.Accepted
            && _client.WorldMapRegion != null
            && string.Equals(_client.WorldMapRegion.mapVersion, _client.BaseMapVersion, StringComparison.Ordinal)
            && _client.WorldMapRegion.occupancyVersion == _client.BaseOccupancyVersion
            && _client.WorldMapRegion.cells != null
            && _client.WorldMapRegion.cells.Any(c => c != null && c.validPlacement && !c.occupiedByYou);

        // ---- Academy Research (server-authoritative) --------------------------------------
        // Every value below is read straight from Cc10FrontierClient.AcademyResearch (the server's
        // ResearchStateDto): phase, committed option, available options, prerequisites, progress,
        // completionUtcMs. The client mirror carries NO cost/reward fields, so none are shown or
        // invented. Commit/Complete/Cancel go through the bound client methods, which own the
        // stable request ids and the researchVersion/stateVersion CAS; nothing here assumes success.

        private static string AcademyPhaseKey(Cc10AcademyResearchStateDto st) =>
            (st != null && st.phase != null ? st.phase : string.Empty).Trim().ToLowerInvariant();

        /// <summary>Why a server rejection happened, from the server's own code - never guessed.</summary>
        public static string AcademyRejectionCopy(string code, string fallback)
        {
            switch (code)
            {
                case "RESEARCH_NOT_READY": return "This research is not ready to complete yet.";
                case "RESEARCH_NOT_IN_PROGRESS": return "No research is in progress.";
                case "RESEARCH_CAS_CONFLICT": return "Research changed elsewhere - it was refreshed. Review and try again.";
                default: return string.IsNullOrEmpty(fallback) ? Cc10Copy.Generic : fallback;
            }
        }

        private void RenderAcademyResearchPanel(float y)
        {
            // Offline / disabled are already stated by the screen's top banner - not repeated here.
            if (_client.Connection != Cc10Connection.Online || _client.IsSystemDisabled(Cc10SystemId.IndividualResearch))
            {
                _content.sizeDelta = new Vector2(0, y);
                return;
            }
            if (!_academyRequested && _client.LastAcademyResearchRefresh == Cc10ReadRefresh.NotAttempted)
            {
                _academyRequested = true;
                _ = _client.RefreshAcademyResearchAsync().ContinueWith(_ => { });
                Render();
                return;
            }

            Label("AcademyTitle", _content, 24, y + 12, 900, 40, "Academy Research", 26, TextAnchor.MiddleLeft);
            y += 56;
            Image academyPanel = GuildKit.Panel(_content, "AcademyResearchDetailPanel", 8f, y, RefW - 16f, 520f);
            academyPanel.transform.SetAsFirstSibling();

            if (_client.LastAcademyResearchRefresh == Cc10ReadRefresh.NotAttempted)
            {
                Label("AcademyLoading", _content, 24, y + 8, 900, 40, "Loading Academy research...", 22, TextAnchor.MiddleLeft);
                _content.sizeDelta = new Vector2(0, y + RowH);
                return;
            }
            Cc10AcademyResearchStateDto st = _client.AcademyResearch;
            if (_client.LastAcademyResearchRefresh != Cc10ReadRefresh.Accepted || st == null)
            {
                Label("AcademyUnavailable", _content, 24, y + 8, 1200, 40, "Open Academy Research to begin.", 22, TextAnchor.MiddleLeft);
                y += RowH;
                AddButton("Btn_AcademyRetry", _content, 24, y, 240, MinTouch, "Retry",
                    () => { _ = RetryActiveSection(); });
                _content.sizeDelta = new Vector2(0, y + MinTouch + 24f);
                return;
            }

            if (!string.IsNullOrEmpty(_academyNote))
            {
                Label("AcademyNote", _content, 24, y + 4, 1600, 36, _academyNote, 22, TextAnchor.MiddleLeft);
                y += 44f;
            }

            string phase = AcademyPhaseKey(st);
            if (phase == "inprogress")
            {
                long left = _client.Clock.RemainingMs(st.completionUtcMs);
                bool ready = left <= 0;
                Label("AcademyActive", _content, 24, y + 8, 1600, 40,
                    "In progress: " + (string.IsNullOrEmpty(st.committedOptionId) ? "(unnamed option)" : st.committedOptionId), 24, TextAnchor.MiddleLeft);
                y += RowH;
                Label("AcademyProgress", _content, 24, y + 4, 1600, 36,
                    "Progress: " + st.progress + (ready ? " - ready to complete" : " - ready in " + Cc10ServerClock.FormatRemaining(left)), 22, TextAnchor.MiddleLeft);
                y += 44f;
                Button complete = AddButton("Btn_AcademyComplete", _content, 24, y, 240, MinTouch,
                    _academyProcessing ? "Processing..." : "Complete", () =>
                    {
                        // Re-checked at call time (not just render time): never send Complete before the
                        // server clock says the research is ready, whatever invoked this handler.
                        if (_client.AcademyResearch != null && _client.Clock.RemainingMs(_client.AcademyResearch.completionUtcMs) > 0) return;
                        RunAcademyAction(() => _client.CompleteAcademyResearchAsync());
                    });
                complete.interactable = ready && !_academyProcessing;
                Button cancel = AddButton("Btn_AcademyCancel", _content, 280, y, 240, MinTouch,
                    _academyProcessing ? "Processing..." : "Cancel", () => RunAcademyAction(() => _client.CancelAcademyResearchAsync()));
                cancel.interactable = !_academyProcessing;
                y += MinTouch + 8f;
                if (!ready)
                {
                    Label("AcademyNotReady", _content, 24, y, 1600, 32, "Not ready yet - Complete unlocks when the server timer ends.", 20, TextAnchor.MiddleLeft);
                    y += 40f;
                }
                _content.sizeDelta = new Vector2(0, y + 16f);
                return;
            }

            if (phase == "complete" || phase == "collected")
            {
                Label("AcademyDone", _content, 24, y + 8, 1600, 40,
                    "Research complete" + (string.IsNullOrEmpty(st.committedOptionId) ? "." : ": " + st.committedOptionId), 24, TextAnchor.MiddleLeft);
                _content.sizeDelta = new Vector2(0, y + RowH);
                return;
            }

            if (phase != "available" && phase != "idle")
            {
                Label("AcademyUnknown", _content, 24, y + 8, 1600, 40, "Research state will appear here.", 22, TextAnchor.MiddleLeft);
                _content.sizeDelta = new Vector2(0, y + RowH);
                return;
            }

            Cc10AcademyResearchOptionDto[] options = st.availableOptions ?? Array.Empty<Cc10AcademyResearchOptionDto>();
            if (options.Length == 0)
            {
                Label("AcademyNoOptions", _content, 24, y + 8, 1600, 40, "No research options are available right now.", 22, TextAnchor.MiddleLeft);
                _content.sizeDelta = new Vector2(0, y + RowH);
                return;
            }

            if (string.IsNullOrEmpty(_academyCategory))
            {
                RenderAcademyTechnologyTree(options, st, y);
                return;
            }

            AddButton("Btn_AcademyBack", _content, 24, y, 300, MinTouch, "< Back to Academy", () => { _academyCategory = null; Render(); });
            y += MinTouch + 12f;
            foreach (Cc10AcademyResearchOptionDto opt in options.Where(o => (o.category ?? string.Empty) == _academyCategory))
            {
                Cc10AcademyResearchOptionDto capturedOption = opt;
                string prereq = opt.prerequisites != null && opt.prerequisites.Length > 0
                    ? "Requires: " + string.Join(", ", opt.prerequisites) : "No prerequisites";
                Label("AcademyOption_" + opt.optionId, _content, 24, y + 4, 1100, 36, opt.optionId, 24, TextAnchor.MiddleLeft);
                Label("AcademyOptionDetail_" + opt.optionId, _content, 24, y + 40, 1100, 32,
                    prereq + " - " + Cc10ServerClock.FormatRemaining(opt.durationMs) + " - View costs in Academy", 20, TextAnchor.MiddleLeft);
                Button start = AddButton("Btn_AcademyStart_" + opt.optionId, _content, RefW - 96 - 24 - 240, y + 8, 240, MinTouch,
                    _academyProcessing ? "Processing..." : "Start", () => RunAcademyAction(() => _client.CommitAcademyResearchAsync(capturedOption.optionId)));
                start.interactable = !_academyProcessing;
                y += RowH + 24f;
            }
            _content.sizeDelta = new Vector2(0, y + 16f);
        }

        private void RenderAcademyTechnologyTree(Cc10AcademyResearchOptionDto[] options, Cc10AcademyResearchStateDto state, float y)
        {
            const float left = 72f, top = 8f, cardW = 360f, cardH = 170f, gapX = 38f, gapY = 34f;
            var ordered = options.Where(o => o != null).ToList();
            int columns = 3;
            for (int i = 0; i < ordered.Count; i++)
            {
                Cc10AcademyResearchOptionDto option = ordered[i];
                int col = i % columns, row = i / columns;
                float x = left + col * (cardW + gapX), cy = y + top + row * (cardH + gapY);
                if (col > 0) Panel("AcademyConnectorH_" + i, _content, x - gapX, cy + cardH * 0.5f - 2f, gapX, 4f, new Color(0.68f, 0.73f, 0.8f, 0.8f));
                if (row > 0) Panel("AcademyConnectorV_" + i, _content, x + cardW * 0.5f - 2f, cy - gapY, 4f, gapY, new Color(0.68f, 0.73f, 0.8f, 0.8f));
                Image card = Panel("AcademyTechCard_" + option.optionId, _content, x, cy, cardW, cardH, new Color(0.88f, 0.86f, 0.77f, 1f));
                card.raycastTarget = true;
                string captured = option.category ?? string.Empty;
                Button hit = card.gameObject.AddComponent<Button>();
                hit.targetGraphic = card; hit.transition = Selectable.Transition.ColorTint;
                hit.onClick.AddListener(() => { _academyCategory = captured; _academyNote = string.Empty; Render(); });
                Image icon = GuildKit.Icon(card.transform, "Icon", GuildKit.Landing("Guild_Tile_Research_Medallion"), 18f, 26f, 82f, 82f);
                GuildKit.Label(card.transform, "Category", string.IsNullOrEmpty(captured) ? "GENERAL" : captured.ToUpperInvariant(), 116f, 24f, cardW - 134f, 28f, 18, TextAnchor.MiddleLeft, new Color(0.38f, 0.43f, 0.52f, 1f), true);
                Text name = GuildKit.Label(card.transform, "Name", option.optionId, 116f, 52f, cardW - 134f, 48f, 24, TextAnchor.MiddleLeft, new Color(0.12f, 0.16f, 0.22f, 1f), true);
                name.resizeTextForBestFit = true; name.resizeTextMinSize = 18; name.resizeTextMaxSize = 24; name.horizontalOverflow = HorizontalWrapMode.Overflow;
                GuildKit.Label(card.transform, "ProgressText", state != null && state.committedOptionId == option.optionId ? "RESEARCHING" : "AVAILABLE", 18f, 112f, 324f, 26f, 18, TextAnchor.MiddleLeft, new Color(0.25f, 0.31f, 0.38f, 1f), false);
                Image track = Panel("ProgressTrack_" + option.optionId, (RectTransform)card.transform, 18f, 146f, 324f, 8f, new Color(0.64f, 0.68f, 0.74f, 1f)); track.raycastTarget = false;
                Image fill = Panel("ProgressFill_" + option.optionId, (RectTransform)card.transform, 18f, 146f, state != null && state.committedOptionId == option.optionId ? 162f : 0f, 8f, new Color(0.28f, 0.62f, 0.42f, 1f)); fill.raycastTarget = false;
            }
            float rows = Mathf.CeilToInt(ordered.Count / (float)columns);
            _content.sizeDelta = new Vector2(0f, y + top + rows * cardH + Mathf.Max(0f, rows - 1f) * gapY + 32f);
        }

        private async void RunAcademyAction(Func<Task<Cc10BaseCommandOutcome>> call)
        {
            if (_academyProcessing) return;
            _academyProcessing = true;
            _academyNote = string.Empty;
            Render();
            Cc10BaseCommandOutcome outcome;
            try { outcome = await call(); }
            finally { _academyProcessing = false; }
            if (_status == null) return; // destroyed while awaiting
            switch (outcome.Outcome)
            {
                case Cc10Outcome.Applied:
                case Cc10Outcome.Replayed:
                    // Only the server's own answer reaches here; the panel re-renders from the new state it returned.
                    _academyNote = "Academy research updated.";
                    _academyCategory = null;
                    break;
                case Cc10Outcome.Conflict:
                    _academyNote = AcademyRejectionCopy("RESEARCH_CAS_CONFLICT", null);
                    break;
                case Cc10Outcome.Offline:
                    _academyNote = Cc10Copy.Offline;
                    break;
                case Cc10Outcome.Disabled:
                    _academyNote = Cc10Copy.SystemDisabled;
                    break;
                case Cc10Outcome.InFlight:
                    _academyNote = Cc10Copy.InFlight;
                    break;
                case Cc10Outcome.Rejected:
                    _academyNote = AcademyRejectionCopy(_client.LastAcademyRejectionCode, outcome.Message);
                    _ = _client.RefreshAcademyResearchAsync(); // resync so a stale phase cannot linger
                    break;
                default:
                    _academyNote = string.IsNullOrEmpty(outcome.Message) ? Cc10Copy.Generic : outcome.Message;
                    break;
            }
            Render();
        }

        private async void RunBaseAction(bool relocate)
        {
            string nodeId = _baseSelectedCellId;
            if (string.IsNullOrEmpty(nodeId)) return;
            if (!CanAttemptBasePlacement)
            {
                // Re-checked at call time, not just render time - state (offline, disabled, a
                // snapshot refresh racing in) can change between the button's last render and this
                // tap. Truthful, not fabricated: reflects whichever real condition actually failed.
                if (_status != null)
                {
                    _status.text = _client.Connection != Cc10Connection.Online ? Cc10Copy.Offline
                        : _client.IsSystemDisabled(Cc10SystemId.WorldMap) ? Cc10Copy.SystemDisabled
                        : _client.LastBaseSnapshotRefresh != Cc10ReadRefresh.Accepted ? "Open the World Map to refresh your base."
                        : "No eligible locations available right now.";
                }
                _baseSelectedCellId = null;
                _baseConfirmPending = false;
                Render();
                return;
            }
            if (_baseProcessing) return; // duplicate Confirm while a call is already in flight
            _baseProcessing = true;
            _baseConfirmPending = false;
            Render();
            Cc10BaseCommandOutcome outcome;
            try
            {
                outcome = relocate
                    ? await _client.RelocateWorldMapBaseAsync(nodeId)
                    : await _client.PlaceWorldMapBaseAsync(nodeId);
            }
            finally
            {
                _baseProcessing = false;
            }
            if (_status == null) return; // destroyed while awaiting
            _status.text = string.Empty;
            // Truthful per-outcome copy; only the server's own answer decides success. Enter Base
            // (rendered whenever a real base exists) is what follows a successful placement.
            switch (outcome.Outcome)
            {
                case Cc10Outcome.Applied:
                case Cc10Outcome.Replayed:
                    _baseResultNote = relocate ? "Base relocated. You can enter your base." : "Base placed. You can enter your base.";
                    break;
                case Cc10Outcome.Conflict:
                    _baseResultNote = "The map changed before your request landed - it was refreshed. Choose a location again.";
                    break;
                case Cc10Outcome.Offline:
                    _baseResultNote = Cc10Copy.Offline;
                    break;
                case Cc10Outcome.Disabled:
                    _baseResultNote = Cc10Copy.SystemDisabled;
                    break;
                default:
                    _baseResultNote = string.IsNullOrEmpty(outcome.Message) ? "That location could not be used." : outcome.Message;
                    break;
            }
            _baseSelectedCellId = null;
            Render();
        }

        /// <summary>MS/GUI-CC11-015: Cargo mission/Avatar/formation participant selection.
        /// Renders only the real, server-provided eligible lists from client.CargoCatalog -
        /// never an invented mission/avatar/formation. Confirm requires both an eligible avatar
        /// and an eligible formation selected (mission too, since AcceptCargoParticipants
        /// requires one) before it is enabled. Additive only, below the existing per-cargo rows
        /// (Accepted/Scouting/Active/Delivered/Claim) built above; those, and their existing
        /// route/Claim behavior, are untouched.</summary>
        private void RenderCargoSelectionPanel(float y)
        {
            if (!_cargoCatalogRequested && _client.LastCargoCatalogRefresh == Cc10ReadRefresh.NotAttempted)
            {
                _cargoCatalogRequested = true;
                _ = _client.RefreshCargoSelectionCatalogAsync().ContinueWith(_ => { });
                Render();
                return;
            }

            Label("CargoSelectionTitle", _content, 24, y + 12, 700, 40, "New Cargo Run", 26, TextAnchor.MiddleLeft);
            y += 56;
            if (!_client.CargoAuthorityConfigured)
            {
                Label("CargoAuthorityNotice", _content, 24, y, 1500, 36, "", 22, TextAnchor.MiddleLeft);
                y += 44;
            }

            if (_client.Connection != Cc10Connection.Online)
            {
                Label("CargoSelectionOffline", _content, 24, y + 8, 900, 40, Cc10Copy.Offline, 22, TextAnchor.MiddleLeft);
                _content.sizeDelta = new Vector2(0, y + RowH);
                return;
            }
            if (_client.IsSystemDisabled(Cc10SystemId.Cargo))
            {
                Label("CargoSelectionDisabled", _content, 24, y + 8, 900, 40, Cc10Copy.SystemDisabled, 22, TextAnchor.MiddleLeft);
                _content.sizeDelta = new Vector2(0, y + RowH);
                return;
            }
            if (_client.LastCargoCatalogRefresh == Cc10ReadRefresh.NotAttempted && _client.CargoCatalog == null)
            {
                Label("CargoSelectionLoading", _content, 24, y + 8, 900, 40, "Loading cargo selection...", 22, TextAnchor.MiddleLeft);
                _content.sizeDelta = new Vector2(0, y + RowH);
                return;
            }
            if (_client.LastCargoCatalogRefresh != Cc10ReadRefresh.Accepted || _client.CargoCatalog == null)
            {
                Label("CargoSelectionStale", _content, 24, y + 8, 900, 40, "Start a convoy at the Tavern", 22, TextAnchor.MiddleLeft);
                y += RowH;
                AddButton("Btn_CargoRetry", _content, 24, y, 240, MinTouch, "Retry", () => { _ = RetryActiveSection(); });
                _content.sizeDelta = new Vector2(0, y + MinTouch + 24f);
                return;
            }

            // MS-CC11-036: only cargo-backed missions are ever offered here - a mission with no
            // real server cargoId yet is not a valid Cargo participant-selection target. The real
            // cargoId is captured alongside missionId at selection time, never derived from it.
            Cc10MissionDto[] cargoBackedMissions = _client.CargoCatalog.missions.Where(m => !string.IsNullOrEmpty(m.cargoId)).ToArray();

            // Stale selections: anything the server no longer offers is dropped (never silently kept), and the player is told.
            bool pruned = false;
            if (_cargoSelectedMissionId != null && !cargoBackedMissions.Any(m => m.missionId == _cargoSelectedMissionId))
            { _cargoSelectedMissionId = null; _cargoSelectedCargoId = null; pruned = true; }
            if (_cargoSelectedAvatarId != null && Array.IndexOf(_client.CargoCatalog.avatars, _cargoSelectedAvatarId) < 0)
            { _cargoSelectedAvatarId = null; pruned = true; }
            if (_cargoSelectedFormationId != null && Array.IndexOf(_client.CargoCatalog.formations, _cargoSelectedFormationId) < 0)
            { _cargoSelectedFormationId = null; pruned = true; }
            if (pruned) _cargoNote = "Your selection changed on the server. Choose again.";
            if (!string.IsNullOrEmpty(_cargoNote))
            {
                Label("CargoNote", _content, 24, y, 1500, 36, _cargoNote, 22, TextAnchor.MiddleLeft);
                y += 44f;
            }

            // Accepted-empty: the server answered and has no cargo mission to offer. Said plainly, no invented rows.
            // (An empty avatar or formation list is said in its own row below.)
            if (cargoBackedMissions.Length == 0)
            {
                Label("CargoSelectionEmpty", _content, 24, y + 8, 1500, 40, "Start a convoy at the Tavern", 22, TextAnchor.MiddleLeft);
                _content.sizeDelta = new Vector2(0, y + RowH);
                return;
            }

            y = RenderCargoChipRow("Mission", y, cargoBackedMissions.Select(m => m.missionId).ToArray(),
                _cargoSelectedMissionId, id =>
                {
                    _cargoSelectedMissionId = id;
                    _cargoSelectedCargoId = cargoBackedMissions.FirstOrDefault(m => m.missionId == id)?.cargoId;
                    Render();
                });
            y = RenderCargoChipRow("Avatar", y, _client.CargoCatalog.avatars,
                _cargoSelectedAvatarId, id => { _cargoSelectedAvatarId = id; Render(); });
            y = RenderCargoChipRow("Formation", y, _client.CargoCatalog.formations,
                _cargoSelectedFormationId, id => { _cargoSelectedFormationId = id; Render(); });

            bool basicsChosen = !string.IsNullOrEmpty(_cargoSelectedMissionId) && !string.IsNullOrEmpty(_cargoSelectedCargoId)
                && !string.IsNullOrEmpty(_cargoSelectedAvatarId) && !string.IsNullOrEmpty(_cargoSelectedFormationId);
#if MOD_DEMO_DATA
            // Demo only: nothing real ever asks for the army/formation eligibility, so the demo asks its in-memory authority once
            // per selection (army id "demo-army"), which makes Confirm available. Not compiled without MOD_DEMO_DATA.
            if (_client.IsDemoData && basicsChosen && string.IsNullOrEmpty(CargoArmyIdFromServer()) && !_demoEligibilityInFlight)
            {
                _demoEligibilityInFlight = true;
                string demoCargo = _cargoSelectedCargoId, demoFormation = _cargoSelectedFormationId;
                _ = DemoRefreshCargoEligibility(demoCargo, demoFormation);
            }
#endif
            // The army is whatever the SERVER eligibility answer names for this cargo/formation - never chosen or
            // defaulted here. Confirm is available only when that answer says Eligible and no lock blocks it.
            Cc10CargoGateVerdict verdict = basicsChosen
                ? _client.EvaluateCargoSelection(_cargoSelectedCargoId, CargoArmyIdFromServer(), _cargoSelectedFormationId)
                : new Cc10CargoGateVerdict(Cc10CargoGate.Missing, Cc10CargoEligibilityGate.ChooseArmy);
            Button confirm = AddButton("Btn_ConfirmCargoParticipants", _content, 24, y, 240, MinTouch,
                _cargoProcessing ? "Processing..." : "Confirm", RunConfirmCargoParticipants);
            // No authoritative army/formation source or Cargo authority is configured yet: Confirm stays closed no matter
            // what else is selected.
            confirm.interactable = _client.CargoAuthorityConfigured && basicsChosen && verdict.Allowed && !_cargoProcessing;
            y += MinTouch + 8f;

            // Participant-lock state, from the server's lock record only (processing, held by you / another,
            // expired, released, available, unknown). A held, expired or unrecognised lock also closes Confirm
            // through the gate above.
            Cc10CargoLockProjection lockView = Cc10CargoLockProjector.Describe(_client.CargoParticipantLock, _cargoProcessing,
                _client.Clock.DisplayNowUtcMs, _client.CallerAccountId,
                _client.CargoParticipantLock != null ? Cc10ServerClock.FormatRemaining(_client.Clock.RemainingMs(_client.CargoParticipantLock.expiresUtcMs)) : string.Empty);
            if (lockView.View != Cc10CargoLockView.None)
            {
                Label("CargoLockStatus", _content, 24, y, 1500, 36, lockView.Text, 22, TextAnchor.MiddleLeft);
                y += 44f;
            }
            if (basicsChosen && !verdict.Allowed && !_cargoProcessing && _client.CargoAuthorityConfigured)
            {
                Label("CargoConfirmUnavailable", _content, 24, y, 1500, 36, verdict.Message, 22, TextAnchor.MiddleLeft);
                y += 44f;
            }
            y += 16f;

            _content.sizeDelta = new Vector2(0, y);
        }

        private float RenderCargoChipRow(string label, float y, string[] ids, string selectedId, Action<string> onSelect)
        {
            Label("CargoLabel_" + label, _content, 24, y + 8, 200, 40, label, 22, TextAnchor.MiddleLeft);
            // Chips wrap into rows inside the vertical scroll: every server id stays reachable, none is pushed off-screen.
            if (ids.Length == 0)
            {
                Label("CargoRowEmpty_" + label, _content, 232, y + 8, 1200, 40, "None available right now.", 22, TextAnchor.MiddleLeft);
                return y + MinTouch + 16f;
            }
            const float firstX = 232f, step = 208f;
            int perRow = Mathf.Max(1, (int)((RefW - 96f - firstX) / step));
            int n = 0;
            foreach (string id in ids)
            {
                string captured = id;
                bool selected = id == selectedId;
                int col = n % perRow, row = n / perRow;
                Button chip = AddButton("CargoChip_" + label + "_" + id, _content, firstX + col * step, y + row * (MinTouch + 8f), 200, MinTouch, id, () => onSelect(captured));
                chip.GetComponent<Image>().color = selected ? new Color(0.30f, 0.55f, 0.35f, 1f) : new Color(0.22f, 0.26f, 0.36f, 1f);
                n++;
            }
            int rows = Mathf.Max(1, (n + perRow - 1) / perRow);
            return y + rows * (MinTouch + 8f) + 8f;
        }

        /// <summary>Locks the selected avatar/formation onto the selected mission's cargo run.
        /// MS-CC11-036 correction: sends the mission's own real, server-owned Cc10MissionDto.cargoId
        /// - never missionId used as a substitute. missionId, cargoId, avatarId and formationId are
        /// four distinct real ids, each sent as itself. armyId is left blank -
        /// AcceptCargoParticipantsAsync's own guard only requires cargoId/avatarId/formationId/
        /// missionId, and no army-eligibility list exists in this catalog to select one from.</summary>
        /// <summary>The army id the server eligibility snapshot names for the selected cargo and formation, or empty.</summary>
        private string CargoArmyIdFromServer()
        {
            Cc10CargoArmyEligibilitySnapshotDto e = _client.CargoArmyEligibility;
            return e != null && e.cargoId == _cargoSelectedCargoId && e.formationId == _cargoSelectedFormationId
                ? e.armyId : string.Empty;
        }

        private bool _cargoProcessing;
        private string _cargoNote = string.Empty;

        public bool CargoProcessingForTests => _cargoProcessing;

#if MOD_DEMO_DATA
        private bool _demoEligibilityInFlight;

        private async System.Threading.Tasks.Task DemoRefreshCargoEligibility(string cargoId, string formationId)
        {
            try { await _client.RefreshCargoArmyEligibilityAsync(cargoId, "demo-army", formationId); }
            finally { _demoEligibilityInFlight = false; }
        }
#endif

        private async void RunConfirmCargoParticipants()
        {
            if (_cargoProcessing) return; // a second tap while the first is in flight is ignored
#if MOD_DEMO_DATA
            if (_client.IsDemoData)
            {
                // Demo Confirm: a toast only. Nothing is credited, written or sent; no lock is requested.
                if (_status != null) _status.text = "Preview only: no effect";
                return;
            }
#endif
            string missionId = _cargoSelectedMissionId;
            string cargoId = _cargoSelectedCargoId;
            string avatarId = _cargoSelectedAvatarId;
            string formationId = _cargoSelectedFormationId;
            if (string.IsNullOrEmpty(missionId) || string.IsNullOrEmpty(cargoId)
                || string.IsNullOrEmpty(avatarId) || string.IsNullOrEmpty(formationId)) return;
            _cargoProcessing = true;
            Render();
            Cc10CargoLockOutcome outcome;
            try
            {
                outcome = await _client.AcquireCargoParticipantLockAsync(cargoId, CargoArmyIdFromServer(), formationId);
            }
            finally { _cargoProcessing = false; }
            if (_status == null) return; // destroyed while awaiting
            _status.text = FailureLine(outcome.Outcome, outcome.Message);
            // Only an applied lock clears the selection; a rejected, stale or unavailable answer keeps it so the
            // player sees why (and a lost response replays the same request on retry).
            if (outcome.Outcome == Cc10Outcome.Applied)
            {
                _cargoSelectedMissionId = null;
                _cargoSelectedCargoId = null;
                _cargoSelectedAvatarId = null;
                _cargoSelectedFormationId = null;
                _cargoNote = string.Empty;
            }
            Render();
        }

        // ---- minigame play surface (presentation/input only; BE verifies, never this layer) ----

        /// <summary>Vein Relay, the approved beta minigame (see Cc10VeinRelaySession's own doc comment
        /// for the full authority and the documented BE submit-contract gap). Presents the real
        /// server-issued session (seed, expiry) and lets the player record one real lane selection per
        /// round; the server alone decides correctness, success and score. Offline/disabled gates input
        /// the same way every other row already does; Reduced Motion changes nothing here since this
        /// surface has no animation to reduce in the first place.</summary>
        private void OpenMinigamePlaySurface(Cc10MinigameSessionDto session)
        {
            if (_minigamePlaySurface != null) UnityEngine.Object.DestroyImmediate(_minigamePlaySurface);
            _veinRelaySession = new Cc10VeinRelaySession(session.sessionId, session.seed, session.rulesetVersion);
            bool timed = Application.isPlaying && VeinRelayTimedRounds;
            if (_veinRelayResult != null) { UnityEngine.Object.DestroyImmediate(_veinRelayResult); _veinRelayResult = null; }

            _minigamePlaySurface = new GameObject("MinigamePlaySurface", typeof(RectTransform), typeof(Image));
            _minigamePlaySurface.transform.SetParent(Root, false);
            // UX76: the play surface covers the screen (title plate top-left, round pips top-centre, timer top-right, three lane pedestals below).
            Place((RectTransform)_minigamePlaySurface.transform, 0, 0, RefW, RefH);
            Image relayBackdrop = _minigamePlaySurface.GetComponent<Image>();
            relayBackdrop.sprite = Resources.Load<Sprite>("UI/VeinRelay3DV1/pieces/Backdrop_Hall_Clean");
            relayBackdrop.preserveAspect = true;
            relayBackdrop.color = Color.white;
            _minigamePlaySurface.transform.SetAsLastSibling();
            RectTransform surface = (RectTransform)_minigamePlaySurface.transform;
            Rect headRect = new Rect(40f, 24f, 560f, 560f * 181f / 651f);
            Image titlePlate = Guild3D.Piece(surface, "TitlePlate", "VeinRelay3DV1", "Header_Primary", headRect.x, headRect.y, headRect.width, headRect.height);
            Rect headField = Guild3D.FieldRect(new Rect(0f, 0f, headRect.width, headRect.height), "VeinRelay3DV1", "Header_Primary", "title");
            Guild3D.Label(titlePlate.transform, "Title", "VEIN RELAY", headField.x + 48f, headField.y, headField.width, headField.height * 0.58f, 38, GuildKit.Gold, true, TextAnchor.MiddleLeft);
            Text relaySubtitle = Guild3D.Label(titlePlate.transform, "RelaySubtitle", "Channel the flow through all three lanes", headField.x + 48f, headField.y + headField.height * 0.58f, headField.width - 48f, headField.height * 0.42f, 20, GuildKit.Ivory, false, TextAnchor.MiddleLeft);
            relaySubtitle.horizontalOverflow = HorizontalWrapMode.Overflow;

            // round counter and one pip per real round (Cc10VeinRelaySession.RoundCount)
            Image roundPill = Panel("RoundPill", surface, 690f, 20f, 540f, 120f, Color.white);
            roundPill.sprite = Resources.Load<Sprite>("UI/VeinRelay3DV1/pieces/Frame_Modal"); roundPill.raycastTarget = false;
            _veinRelayPips = new List<Image>();
            if (!timed)      // the timed play shows its own "Round n / 5"; the 12 session pips belong to the straight-through play only
            {
                int pipCount = Cc10VeinRelaySession.RoundCount;
                float pipStep = 480f / pipCount;
                for (int pi = 0; pi < pipCount; pi++)
                {
                    Image pip = Panel("Pip_" + pi, surface, 720f + pi * pipStep + (pipStep - 30f) * 0.5f, 84f, 30f, 30f, Color.white);
                    pip.sprite = Resources.Load<Sprite>("UI/VeinRelay3DV1/pieces/Badge_Star_Compass"); pip.preserveAspect = true;
                    _veinRelayPips.Add(pip);
                }
            }
            _veinRelayRoundLabel = Label("RoundProgress", surface, 720, timed ? 50 : 36, 480, 56, "Round 2 / 5", 24, TextAnchor.MiddleCenter);      // last sibling of the pill: nothing draws over it
            _veinRelayRoundLabel.font = GuildKit.Bold;
            _veinRelayRoundLabel.color = GuildKit.Gold;
            _veinRelayRoundLabel.horizontalOverflow = HorizontalWrapMode.Overflow; _veinRelayRoundLabel.verticalOverflow = VerticalWrapMode.Overflow;
            _veinRelayRoundLabel.raycastTarget = false;

            bool interactable = _client.Connection == Cc10Connection.Online && !_client.IsSystemDisabled(Cc10SystemId.Minigame);
            Image timerPanel = GuildKit.Panel(surface, "TimerPanel", 1480f, 24f, 392f, 120f);
            timerPanel.sprite = Resources.Load<Sprite>("UI/VeinRelay3DV1/pieces/Frame_Modal");
            timerPanel.type = Image.Type.Sliced;
            timerPanel.color = Color.white;
            timerPanel.raycastTarget = false;
            Image hourglass = new GameObject("TimerHourglass", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            hourglass.transform.SetParent(surface, false); hourglass.sprite = Resources.Load<Sprite>("UI/VeinRelay3DV1/pieces/Row_Timer_Hourglass"); hourglass.preserveAspect = true; hourglass.raycastTarget = false;
            Place(hourglass.rectTransform, 1510, 52, 38, 38);
            _veinRelayCountdownLabel = Label("Countdown", surface, 1556, 48, 280, 44, "00:18", 26, TextAnchor.MiddleCenter);
            _veinRelayCountdownLabel.color = new Color(1f, 0.8f, 0.4f);
            Sprite timerBar = Resources.Load<Sprite>("UI/VeinRelay3DV1/pieces/Bar_Progress_Gold");
            Image barTrack = Panel("TimerTrack", surface, 1510f, 96f, 352f, 36f, new Color(0.25f, 0.27f, 0.32f, 1f));
            barTrack.sprite = timerBar; barTrack.preserveAspect = false; barTrack.raycastTarget = false;
            var fillGo = new GameObject("TimerFill", typeof(RectTransform), typeof(RectMask2D));
            fillGo.transform.SetParent(surface, false);
            Place((RectTransform)fillGo.transform, 1510f, 96f, 352f, 36f);
            var fillArt = new GameObject("Art", typeof(RectTransform), typeof(Image));
            fillArt.transform.SetParent(fillGo.transform, false);
            Guild3D.PlaceTopLeft((RectTransform)fillArt.transform, 0f, 0f, 352f, 36f);
            Image fillImg = fillArt.GetComponent<Image>(); fillImg.sprite = timerBar; fillImg.preserveAspect = false; fillImg.raycastTarget = false;
            _veinRelayBarFill = (RectTransform)fillGo.transform;      // the mask's width is the remaining time: the bar art is cut, never squashed

            _veinRelayPedestals = new List<Image>();
            for (int li = 0; li < Cc10VeinRelaySession.Lanes.Length; li++)
            {
                float x = 130f + li * 560f;
                float pedY = timed ? 250f : 330f, pedH = timed ? 310f : 360f;
                Image pedestal = GuildKit.Panel(surface, "LanePedestal_" + li, x, pedY, 460f, pedH, false);
                string lane = Cc10VeinRelaySession.Lanes[li];
                string colour = li == 0 ? "Blue" : li == 1 ? "Gold" : "Violet";
                Sprite idle = Resources.Load<Sprite>("UI/VeinRelay3DV1/pieces/Pedestal_" + colour + "_Idle");
                for (int ci = pedestal.transform.childCount - 1; ci >= 0; ci--) DestroyImmediate(pedestal.transform.GetChild(ci).gameObject);
                pedestal.sprite = idle; pedestal.preserveAspect = true; pedestal.color = Color.white;
                _veinRelayPedestals.Add(pedestal);
                Image laneBack = Panel("LaneLabelBack_" + li, surface, x + 120f, timed ? 560f : 698f, 220f, 46f, Color.white); laneBack.sprite = Resources.Load<Sprite>("UI/VeinRelay3DV1/pieces/Frame_Modal"); laneBack.raycastTarget = false;      // the kit frame as a pill
                GuildKit.Label(surface, "LaneLabel_" + li, lane.ToUpperInvariant(), x, timed ? 566f : 704f, 460f, 34f, 22, TextAnchor.MiddleCenter, GuildKit.Gold, true);
                Image progress = GuildKit.Panel(surface, "LaneProgress_" + li, x + 34f, timed ? 606f : 750f, 392f, 28f, false);
                progress.sprite = Resources.Load<Sprite>("UI/VeinRelay3DV1/pieces/Bar_Progress_" + (colour == "Violet" ? "Purple" : colour));
                progress.preserveAspect = false; progress.color = Color.white;
            }

            _veinRelayLaneButtons = new List<Button>();
            _veinRelayLaneIcons = new List<Image>();      // kept for the public test accessor; the superseded CC10 lane atlas is no longer bound, so it stays empty
            for (int i = 0; i < Cc10VeinRelaySession.Lanes.Length; i++)
            {
                string lane = Cc10VeinRelaySession.Lanes[i];
                // MT-71: in the timed play each lane is a big 220 px plate under its pedestal with its shape and name; the old straight-through play keeps the invisible full-pedestal target.
                Button laneBtn = timed
                    ? AddButton("Btn_Lane_" + lane, (RectTransform)_minigamePlaySurface.transform, 130 + i * 560 + 120, 660, 220, 220, string.Empty, () => OnLaneSelected(lane))
                    : AddButton("Btn_Lane_" + lane, (RectTransform)_minigamePlaySurface.transform, 130 + i * 560, 330, 460, 360, string.Empty, () => OnLaneSelected(lane));
                laneBtn.interactable = interactable;
                Image laneSurface = laneBtn.GetComponent<Image>();
                if (timed && laneSurface != null)
                {
                    laneSurface.sprite = Resources.Load<Sprite>("UI/VeinRelay3DV1/pieces/Badge_Orb_" + (i == 0 ? "Blue" : i == 1 ? "Gold" : "Purple"));      // CR-584: the kit's orb, not a flat tinted square
                    laneSurface.preserveAspect = true; laneSurface.color = Color.white;
                    foreach (Transform old in laneBtn.transform) { Text oldLabel = old.GetComponent<Text>(); if (oldLabel != null) oldLabel.text = string.Empty; }
                    var shapeGo = new GameObject("Shape", typeof(RectTransform), typeof(Image));
                    shapeGo.transform.SetParent(laneBtn.transform, false);
                    Place((RectTransform)shapeGo.transform, 68, 36, 84, 84);
                    Image shapeImg = shapeGo.GetComponent<Image>();
                    shapeImg.sprite = VeinRelayShapes.IconOf(i); shapeImg.color = Color.white; shapeImg.preserveAspect = true; shapeImg.raycastTarget = false;
                    Text nameText = Label("LaneName", (RectTransform)laneBtn.transform, 0, 140, 220, 60, VeinRelayRules.LabelOf(i), 28, TextAnchor.MiddleCenter);
                    nameText.font = GuildKit.Bold; nameText.color = Color.white;
                }
                else if (laneSurface != null) { laneSurface.sprite = null; laneSurface.color = new Color(1f, 1f, 1f, 0.001f); }
                _veinRelayLaneButtons.Add(laneBtn);
            }
            Image goodFlow = GuildKit.Panel(surface, "GoodFlow", 1480f, 840f, 392f, 92f, false);
            goodFlow.sprite = Resources.Load<Sprite>("UI/VeinRelay3DV1/pieces/Frame_Modal");
            goodFlow.preserveAspect = false; goodFlow.color = Color.white;
            GuildKit.Label(goodFlow.transform, "Label", "GOOD FLOW", 24f, 16f, 344f, 56f, 26, TextAnchor.MiddleCenter, GuildKit.Gold, true);
            Image flowSun = new GameObject("GoodFlowSun", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            flowSun.transform.SetParent(goodFlow.transform, false); flowSun.sprite = Resources.Load<Sprite>("UI/VeinRelay3DV1/pieces/Icon_Sun"); flowSun.preserveAspect = true; flowSun.raycastTarget = false;
            Place(flowSun.rectTransform, 18, 22, 44, 44);

            var progressGo = new GameObject("RoundProgressOrnament", typeof(RectTransform), typeof(Image));
            progressGo.transform.SetParent(_minigamePlaySurface.transform, false);
            Place((RectTransform)progressGo.transform, 1236, 44, 72, 72);
            _veinRelayProgressOrnament = progressGo.GetComponent<Image>();
            _veinRelayProgressOrnament.raycastTarget = false;
            _veinRelayProgressOrnament.preserveAspect = true;
            RefreshVeinRelayProgressOrnament();

            var timeoutGo = new GameObject("TimeoutOverlay", typeof(RectTransform), typeof(Image));
            timeoutGo.transform.SetParent(_minigamePlaySurface.transform, false);
            Place((RectTransform)timeoutGo.transform, 880, 380, 160, 160);
            _veinRelayTimeoutOverlay = timeoutGo.GetComponent<Image>();
            _veinRelayTimeoutOverlay.raycastTarget = false;
            _veinRelayTimeoutOverlay.preserveAspect = false;
            _veinRelayTimeoutOverlay.enabled = false;
            Place((RectTransform)timeoutGo.transform, 750, 400, 420, 214);
            Text timeoutText = Label("TimeoutLabel", (RectTransform)_minigamePlaySurface.transform, 750, 400, 420, 214, "TIME UP", 40, TextAnchor.MiddleCenter);
            timeoutText.font = GuildKit.Bold; timeoutText.color = GuildKit.Gold; timeoutText.raycastTarget = false; timeoutText.gameObject.SetActive(false);

            Button abandonBtn = RelayButton((RectTransform)_minigamePlaySurface.transform, "Btn_AbandonMinigame", "Abandon", 48f, 930f, () => AbandonMinigameSession());
            abandonBtn.interactable = interactable;

            // inside the 32..1048 safe frame: 250 x 91 kit button, 22 px label
            RelayButton((RectTransform)_minigamePlaySurface.transform, "Btn_CloseMinigamePlaySurface", "Close", RefW - 48f - 250f, 957f, () => CloseMinigamePlaySurface());

            // Countdown display only - the real 30s deadline is server-issued (session.expiresUtcMs);
            // this MonoBehaviour never decides Expired itself, it only shows the server's own clock and
            // locks further input once it visibly runs out (Play mode only - EditMode never ticks it,
            // matching every other timed MonoBehaviour in this codebase per the project's Update() rule).
            if (timed)
            {
                // MT-71: the run keeps its own 30 s from the first cue; the server replays the same cues from the seed, so the deadline it issued is not what is shown.
                RectTransform sr = (RectTransform)_minigamePlaySurface.transform;
                Image beam = Panel("CueBeam", sr, 0, 0, 10, 10, Color.white); beam.sprite = CombatFx.Glow(); beam.raycastTarget = false; beam.gameObject.SetActive(false);
                Image shape = Panel("CueShape", sr, 0, 0, 160, 160, Color.white); shape.gameObject.SetActive(false);
                Text cueLabel = Label("CueLabel", sr, 0, 0, 400, 50, string.Empty, 40, TextAnchor.MiddleCenter);
                cueLabel.font = GuildKit.Bold; cueLabel.gameObject.SetActive(false);
                Text hint = Label("Hint", sr, 360, 190, 1200, 52, string.Empty, 36, TextAnchor.MiddleCenter);      // CR-584: under the title plate (ends y 180) and the round pill (ends y 140), no longer over them
                hint.font = GuildKit.Bold; hint.color = GuildKit.Ivory;
                Text combo = Label("Combo", sr, 1480, 800, 392, 70, string.Empty, 36, TextAnchor.MiddleCenter);
                combo.font = GuildKit.Bold; combo.color = GuildKit.Gold;
                var driver = _minigamePlaySurface.AddComponent<Cc10VeinRelayRoundDriver>();
                driver.Session = _veinRelaySession;
                driver.Run = new VeinRelayRun(session.seed, session.rulesetVersion, session.sessionId);
                driver.Beam = beam; driver.CueShape = shape; driver.CueLabel = cueLabel; driver.Hint = hint; driver.Combo = combo;
                driver.Timer = _veinRelayCountdownLabel; driver.Round = _veinRelayRoundLabel; driver.BarFill = _veinRelayBarFill; driver.BarWidth = 352f;
                for (int di = 0; di < Cc10VeinRelaySession.Lanes.Length; di++)
                {
                    driver.PedestalRects.Add(new Rect(130f + di * 560f, 250f, 460f, 310f));
                    driver.Buttons.Add(_veinRelayLaneButtons[di]);
                    driver.ButtonPlates.Add(_veinRelayLaneButtons[di].GetComponent<Image>());
                }
                driver.OnFinished = FinishVeinRelayRun;
                _veinRelayDriver = driver;
                driver.Begin();
            }
            else if (Application.isPlaying)
            {
                var timer = _minigamePlaySurface.AddComponent<Cc10VeinRelayCountdownTimer>();
                timer.Initialize(_client.Clock, session.expiresUtcMs, _veinRelayCountdownLabel, _veinRelayLaneButtons, interactable);
                timer.BarFill = _veinRelayBarFill; timer.BarWidth = 352f; timer.StartedUtcMs = session.startedUtcMs;
                timer.OnExpired = ShowVeinRelayTimeoutOverlay;
            }
        }

        /// <summary>A play-surface button on the VeinRelay3DV1 secondary plate: 250 x 91, 22 px label in the plate's measured field.</summary>
        private Button RelayButton(RectTransform parent, string name, string label, float x, float y, UnityEngine.Events.UnityAction onClick)
        {
            const string K = "VeinRelay3DV1", Piece = "Button_Secondary_Normal";
            Button b = Guild3D.PieceButton(parent, name, K, Piece, x, y, 250f, 250f * 101f / 277f, onClick);
            Text t = Guild3D.Field(b.GetComponent<Image>(), K, Piece, "label", label, 22, Color.white, true, TextAnchor.MiddleCenter, "Text");
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return b;
        }

        private List<Image> _veinRelayPips;
        private List<Image> _veinRelayPedestals;
        private RectTransform _veinRelayBarFill;

        private string RoundLabelText() =>
            "Round " + Mathf.Min(_veinRelaySession.CurrentRound + 1, Cc10VeinRelaySession.RoundCount) + " / " + Cc10VeinRelaySession.RoundCount;

        private void OnLaneSelected(string lane)
        {
            if (_veinRelayDriver != null) { _veinRelayDriver.Tap(System.Array.IndexOf(Cc10VeinRelaySession.Lanes, lane)); RefreshVeinRelayProgressOrnament(); return; }
            if (_veinRelaySession == null || _veinRelaySession.IsComplete) return;
            _veinRelaySession.SelectLane(lane, (long)(Time.unscaledTime * 1000f));
            if (_veinRelayRoundLabel != null) _veinRelayRoundLabel.text = string.Empty;
            RefreshVeinRelayPedestals();
            RefreshVeinRelayProgressOrnament();
            if (_veinRelaySession.IsComplete) SubmitVeinRelayResult();
        }

        private void RefreshVeinRelayPedestals()
        {
            if (_veinRelayPedestals == null || _veinRelaySession == null) return;
            for (int i = 0; i < _veinRelayPedestals.Count; i++)
            {
                string lane = Cc10VeinRelaySession.Lanes[i];
                bool charged = _veinRelaySession.Actions.Any(a => a.SelectedLane == lane);
                string colour = i == 0 ? "Blue" : i == 1 ? "Gold" : "Violet";
                _veinRelayPedestals[i].sprite = Resources.Load<Sprite>("UI/VeinRelay3DV1/pieces/Pedestal_" + colour + (charged ? "_Charged" : "_Idle"));
            }
        }

        /// <summary>Round progress ornament (VeinRelay3DV1 orbs: idle, active, complete, expired) - purely decorative status, never interactive, never a client-decided verdict.</summary>
        private void RefreshVeinRelayProgressOrnament()
        {
            if (_veinRelayPips != null && _veinRelaySession != null)
                for (int pi = 0; pi < _veinRelayPips.Count; pi++)
                    if (_veinRelayPips[pi] != null) _veinRelayPips[pi].color = pi < _veinRelaySession.CurrentRound ? GuildKit.Gold : new Color(0.50f, 0.55f, 0.66f, 1f);
            if (_veinRelayProgressOrnament == null || _veinRelaySession == null) return;
            string piece = _veinRelaySession.IsComplete ? "Badge_Orb_Gold" : _veinRelaySession.CurrentRound > 0 ? "Badge_Orb_Blue" : "Badge_Star_Compass";
            Sprite cell = Resources.Load<Sprite>("UI/VeinRelay3DV1/pieces/" + piece);
            if (cell != null) _veinRelayProgressOrnament.sprite = cell;
        }

        private void ShowVeinRelayTimeoutOverlay()
        {
            if (_veinRelayTimeoutOverlay == null) return;
            Sprite panel = Resources.Load<Sprite>("UI/VeinRelay3DV1/pieces/Frame_Modal");
            _veinRelayTimeoutOverlay.sprite = panel;
            _veinRelayTimeoutOverlay.enabled = panel != null;
            Transform label = _minigamePlaySurface != null ? _minigamePlaySurface.transform.Find("TimeoutLabel") : null;
            if (label != null) label.gameObject.SetActive(true);
            if (_veinRelayProgressOrnament != null)
            {
                Sprite expired = Resources.Load<Sprite>("UI/VeinRelay3DV1/pieces/Badge_Orb_Purple");
                if (expired != null) _veinRelayProgressOrnament.sprite = expired;
            }
        }

        // ---- MT-71: START, the finish, the claim ----

        public const string LocalSessionPrefix = "local-";

        /// <summary>START: the cooldown, the 3-a-day cap and 1 Stamina are checked first (a plain line, never an error); then the server session is made and started. If the server gives no live session (offline, the fake gateway) a local one with its own seed runs the same rules, so opening never shows "That didn't go through".</summary>
        private async Task StartVeinRelayAsync()
        {
            MyriadOfDragons.Save.PlayerProfile profile = MyriadOfDragons.Data.SaveManager.SaveData;
            long now = VeinRelayLocal.NowMs();
            VeinRelayRules.StartBlock block = VeinRelayRules.CanStart(now, VeinRelayLocal.CooldownUntilMs(), VeinRelayLocal.ClaimsToday(DateTime.UtcNow), profile != null ? profile.stamina : 0);
            if (block != VeinRelayRules.StartBlock.None)
            {
                if (_status != null) _status.text = VeinRelayLocal.BlockLine(block, now, VeinRelayLocal.CooldownUntilMs());
                return;
            }
            if (Application.isPlaying && !VanguardHowTo.Seen(VanguardMode.VeinRelay) && Root != null)
            {
                VanguardHowTo.Show(Root, VanguardMode.VeinRelay);      // CR-584: the first START shows the card; GOT IT closes it and START is pressed again (no stamina is spent yet)
                return;
            }
            Cc10MinigameSessionDto live = _client.Snapshot?.minigame;
            if (live == null || !Cc10MinigameStatus.IsPlayable(live.status))
            {
                try
                {
                    if (live == null || live.status != Cc10MinigameStatus.Available)
                        await _client.ExecuteAsync(Cc10SystemId.Minigame, Cc10Endpoints.CreateMinigameSession, new Dictionary<string, object>(), "minigame");
                    Cc10MinigameSessionDto made = _client.Snapshot?.minigame;
                    if (made != null && made.status == Cc10MinigameStatus.Available)
                        await _client.ExecuteAsync(Cc10SystemId.Minigame, Cc10Endpoints.StartMinigameSession, new Dictionary<string, object> { { "sessionId", made.sessionId } }, "minigame");
                }
                catch (Exception) { }
                live = _client.Snapshot?.minigame;
            }
            if (_status == null) return;      // closed while waiting
            if (live == null || !Cc10MinigameStatus.IsPlayable(live.status) || string.IsNullOrEmpty(live.seed))
                live = new Cc10MinigameSessionDto
                {
                    sessionId = LocalSessionPrefix + Guid.NewGuid().ToString("N"),
                    seed = Guid.NewGuid().ToString("N"),
                    rulesetVersion = "rv1",
                    status = Cc10MinigameStatus.Active,
                    startedUtcMs = now,
                    expiresUtcMs = now + (long)(VeinRelayRules.TotalSeconds * 1000f),
                };
            if (!MyriadOfDragons.Economy.CurrencyManager.SpendStamina(profile, VeinRelayRules.StaminaCost))
            {
                _status.text = VeinRelayLocal.BlockLine(VeinRelayRules.StartBlock.NoStamina, now, 0);
                return;
            }
            _status.text = string.Empty;
            OpenMinigamePlaySurface(live);
        }

        private async void FinishVeinRelayRun(VeinRelayRun run)
        {
            Cc10VeinRelaySession session = _veinRelaySession;
            if (session == null || run == null) return;
            bool passed = run.Passed;
            int correct = run.Correct, best = run.BestCombo;
            ShowVeinRelayResult(passed, correct, best, StringTable.T("veinrelay.checking", "Checking your run..."));
            if (!session.SessionId.StartsWith(LocalSessionPrefix))
            {
                try { await _client.ExecuteAsync(Cc10SystemId.Minigame, Cc10Endpoints.SubmitMinigameResult, session.BuildSubmitPayload(), "minigame"); }
                catch (Exception) { }
            }
            string line;
            if (passed)
            {
                var res = await MyriadOfDragons.Realm.GrantFlow.ClaimVeinRelayAsync(MyriadOfDragons.Realm.GrantServices.Gateway(), MyriadOfDragons.Data.SaveManager.SaveData, session.SessionId, new MyriadOfDragons.Realm.AppliedGrantStore());
                if (res.outcome == MyriadOfDragons.Realm.GrantOutcome.Claimed) { VeinRelayLocal.RecordClaim(DateTime.UtcNow); line = MyriadOfDragons.Realm.GrantFlow.Copy(res.outcome, res.applied); }
                else line = res.outcome == MyriadOfDragons.Realm.GrantOutcome.Failed ? VeinRelayLocal.BlockLine(VeinRelayRules.StartBlock.DailyLimit, 0, 0) : StringTable.T("veinrelay.claim_later", "Your reward is saved. Open Vein Relay again once you are online.");
            }
            else
            {
                VeinRelayLocal.StartCooldown(VeinRelayLocal.NowMs());
                line = VeinRelayLocal.BlockLine(VeinRelayRules.StartBlock.Cooldown, VeinRelayLocal.NowMs(), VeinRelayLocal.CooldownUntilMs());
            }
            if (_veinRelayResult != null) { Text d = _veinRelayResult.transform.Find("Detail")?.GetComponent<Text>(); if (d != null) d.text = line; }
        }

        private void ShowVeinRelayResult(bool passed, int correct, int bestCombo, string detail)
        {
            if (_minigamePlaySurface == null) return;
            RectTransform surface = (RectTransform)_minigamePlaySurface.transform;
            if (_veinRelayResult != null) UnityEngine.Object.DestroyImmediate(_veinRelayResult);
            Image panel = Panel("VeinResult", surface, 560, 300, 800, 460, new Color(0.04f, 0.06f, 0.11f, 0.96f));
            panel.raycastTarget = true;
            _veinRelayResult = panel.gameObject;
            RectTransform pr = panel.rectTransform;
            Text title = Label("Title", pr, 20, 24, 760, 70, passed ? StringTable.T("veinrelay.passed", "RELAY COMPLETE") : StringTable.T("veinrelay.failed", "NOT THIS TIME"), 48, TextAnchor.MiddleCenter);
            title.font = GuildKit.Bold; title.color = GuildKit.Gold;
            Text score = Label("Score", pr, 20, 110, 760, 70, correct + " / " + VeinRelayRules.Rounds, 56, TextAnchor.MiddleCenter);
            score.font = GuildKit.Bold;
            Label("Need", pr, 20, 186, 760, 40, StringTable.F("veinrelay.need", "Hit {0} to pass. Best combo x{1}", VeinRelayRules.PassMark.ToString(), bestCombo.ToString()), 24, TextAnchor.MiddleCenter).color = GuildKit.Ivory;
            Label("Detail", pr, 40, 238, 720, 80, detail, 28, TextAnchor.MiddleCenter).color = GuildKit.Gold;
            AddButton("Btn_VeinResultClose", pr, 290, 350, 220, MinTouch, StringTable.T("veinrelay.close", "CLOSE"), CloseMinigamePlaySurface);
        }

        /// <summary>MT-58: the status line names a failure only. An applied, replayed (the server already had it) or in-flight answer is not a failure, so no "That didn't go through." appears after a call that went through.</summary>
        public static string FailureLine(Cc10Outcome outcome, string message)
        {
            switch (outcome)
            {
                case Cc10Outcome.Applied: case Cc10Outcome.Replayed: case Cc10Outcome.InFlight: return string.Empty;
                default: return message ?? string.Empty;
            }
        }

        private void AbandonMinigameSession()
        {
            if (_veinRelaySession == null) return;
            string sessionId = _veinRelaySession.SessionId;
            bool timedRun = _veinRelayDriver != null;
            CloseMinigamePlaySurface();
            if (timedRun) VeinRelayLocal.StartCooldown(VeinRelayLocal.NowMs());      // MT-71: leaving a run counts as a fail
            if (!sessionId.StartsWith(LocalSessionPrefix)) _ = RunAbandon(sessionId);
        }

        private async System.Threading.Tasks.Task RunAbandon(string sessionId)
        {
            Cc10CommandOutcome result = await _client.ExecuteAsync(Cc10SystemId.Minigame, Cc10Endpoints.AbandonMinigameSession,
                new Dictionary<string, object> { { "sessionId", sessionId } }, "minigame");
            if (_status != null) _status.text = FailureLine(result.Outcome, result.Message);
        }

        private void SubmitVeinRelayResult()
        {
            if (_veinRelaySession == null) return;
            Cc10VeinRelaySession session = _veinRelaySession;
            CloseMinigamePlaySurface();
            _ = SubmitMinigameResult(session);
        }

        public Cc10VeinRelaySession VeinRelaySessionForTests => _veinRelaySession;
        public Text VeinRelayRoundLabelForTests => _veinRelayRoundLabel;
        public List<Button> VeinRelayLaneButtonsForTests => _veinRelayLaneButtons;
        public Text VeinRelayCountdownLabelForTests => _veinRelayCountdownLabel;

        // ---- World Map two-scale spatial view (docs/CC10_FRONTIER_RUNTIME_ASSET_HANDOFF_2026-09-27.md,
        // "World Map runtime behavior clarification - v5"). Every marker/well/mask position and state
        // comes from a real server field (Cc10MapNodeDto/Cc10PhaseDto/Cc10NpcSpotDto/Cc10ContestDistrictDto)
        // via Cc10WorldMapLayout's pure, testable placement math - never an invented node, adjacency,
        // owner or hotspot. KNOWN GAP, stated plainly: the published contract carries no per-node
        // owner-guild identity or other players' base positions, so a genuine multi-guild-colored
        // strategic view (many bases across the realm) cannot be built honestly yet - this view shows
        // only the caller's own real nodes/wells with the approved neutral placement-well states, never
        // a fabricated guild color. ----

        private RectTransform _scrollRt;
        private RectTransform _baseActionBar;
        private const float ScrollTop = 288f, ScrollBottom = 944f;
        private const float WorldMapBandTop = 224f, WorldMapScrollBottom = 880f;

        /// <summary>Row scroll surface geometry. The World Map spatial view is a static decorative band ABOVE the row list (never
        /// over it) and Place/Relocate live in a fixed bar BELOW it; other sections keep the full-height scroll.</summary>
        private void ApplySurfaceLayout()
        {
            if (_scrollRt == null) return;
            bool wm = _active == Cc10SystemId.WorldMap;
            float top = ScrollTop, bottom = ScrollBottom;
            if (wm)
            {
                bottom = WorldMapScrollBottom;
                if (_worldMapView != null) top = WorldMapBandTop + MapViewportH + 8f;
            }
            if (TavernFamily && !PaintedMissionsPlate) { top = TavernPanelBox.y + 24f; bottom = TavernPanelBox.y + TavernPanelBox.w - 24f; PlaceStretchX(_scrollRt, TavernPanelBox.x + 24f, top, RefW - TavernPanelBox.x - TavernPanelBox.z + 24f, bottom - top); }      // CR-606: inside the panel
            else PlaceStretchX(_scrollRt, 48, top, 48, bottom - top);
            if (_baseActionBar != null) _baseActionBar.gameObject.SetActive(wm);
            if (_worldMapView != null) _worldMapView.SetActive(wm);
        }

        public RectTransform ScrollRectForTests => _scrollRt;
        public RectTransform BaseActionBarForTests => _baseActionBar;

        private GameObject _worldMapView;
        private RectTransform _worldMapTerrain;
        private Transform _worldMapMarkers;
        private float _worldMapScale = Cc10WorldMapLayout.PlacementScale;
        private float _worldMapPanX;
        private float _worldMapPanY;
        private const float MapViewportW = 1824f, MapViewportH = 240f; // a static band above the row list; inside the safe area (48,32,1824,1016)

        public GameObject WorldMapViewForTests => _worldMapView;
        public float WorldMapScaleForTests => _worldMapScale;
        public float PanXForTests => _worldMapPanX;
        public float PanYForTests => _worldMapPanY;

        private void OpenWorldMapSpatialView()
        {
            if (_worldMapView != null) UnityEngine.Object.DestroyImmediate(_worldMapView);
            if (_featureBackdrop != null) _featureBackdrop.gameObject.SetActive(false);
            _worldMapView = new GameObject("WorldMapSpatialView", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            _worldMapView.transform.SetParent(Root, false);
            RectTransform viewRect = (RectTransform)_worldMapView.transform;
            viewRect.anchorMin = Vector2.zero; viewRect.anchorMax = Vector2.one; viewRect.offsetMin = Vector2.zero; viewRect.offsetMax = Vector2.zero;
            _worldMapView.GetComponent<Image>().color = new Color(0.03f, 0.04f, 0.06f, 1f);
            if (MyriadOfDragons.Metagame.WorldMapServices.UseRealmScreen)      // MT-56: the realm map on the gateway state (CR-240: full-bleed)
            {
                Action rebuild = null;
                rebuild = () =>
                {
                    Transform old = _worldMapView.transform.Find("WorldMapReviewKit");
                    if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                    MyriadOfDragons.UI.WorldMapReviewKit.Build(_worldMapView.transform, rebuild, () => SelectSection(Cc10SystemId.Missions), () => SelectSection(Cc10SystemId.IndividualRankings));
                    Transform close = _worldMapView.transform.Find("Btn_MapClose"); if (close != null) close.SetAsLastSibling();
                };
                rebuild();
                AddButton("Btn_MapClose", (RectTransform)_worldMapView.transform, RefW - 220, 12, 200, MinTouch, "Close", CloseWorldMapSpatialView);
                ApplySurfaceLayout();
                return;
            }

            _worldMapTerrain = new GameObject("Terrain", typeof(RectTransform)).GetComponent<RectTransform>();
            _worldMapTerrain.SetParent(_worldMapView.transform, false);
            _worldMapTerrain.anchorMin = Vector2.zero;
            _worldMapTerrain.anchorMax = Vector2.one;
            _worldMapTerrain.offsetMin = Vector2.zero;
            _worldMapTerrain.offsetMax = Vector2.zero;
            _worldMapTerrain.pivot = new Vector2(0.5f, 0.5f);

            bool reduced = MotionPolicy.ReduceMotion;
            Image cleanBackdrop = AddWorldMapLayer("Backdrop_WorldClean", "UI/WorldMap3DV1/pieces/" + (reduced ? "Backdrop_World_Clean_ReducedMotion" : "Backdrop_World_Clean"), RefW, RefH);
            if (cleanBackdrop != null)
            {
                RectTransform cleanRect = cleanBackdrop.rectTransform;
                cleanRect.anchorMin = Vector2.zero; cleanRect.anchorMax = Vector2.one; cleanRect.offsetMin = Vector2.zero; cleanRect.offsetMax = Vector2.zero;
            }
            Cc10FrontierSnapshot snap = _client.Snapshot;
            foreach (Cc10PhaseDto p in snap?.phases ?? Array.Empty<Cc10PhaseDto>())
            {
                string file = PhaseMaskFile(p.phase, reduced);
                if (file == null) continue;
                Image mask = AddWorldMapLayer("PhaseMask_" + p.phase, "UI/CC10/WorldMap/" + file);
                if (mask != null) mask.color = new Color(1f, 1f, 1f, p.unlocked ? 1f : 0.35f); // presenter dims a locked phase; art carries no rule
            }
            if (snap != null && snap.contestDistricts != null && snap.contestDistricts.Length > 0)
            {
                Image contest = AddWorldMapLayer("CentralContest",
                    "UI/CC10/WorldMap/" + (reduced ? "CentralContestTreatment_v2_ReducedMotion" : "CentralContestTreatment_v2_Normal"), 720f, 420f);
                if (contest != null) PositionWorldLayer(contest.rectTransform, WorldWidth / 2f - 360f, WorldHeight / 2f - 210f, 720f, 420f);
            }

            // CC12-MS-WORLDMAP-OPTION-C-ALIGNMENT-190: BS/AD Option C - the interactive spatial
            // presentation (pan, the Placement/Strategic scale toggle, and per-node/per-spot
            // markers placed via Cc10WorldMapLayout's computed world positions, which are
            // presenter-side layout math rather than real server-supplied coordinates) is
            // disabled. The real, server-driven placement flow stays the ordered, non-drag cell
            // chip navigator in RenderWorldMapBasePanel (opaque BaseCells strings, real
            // nodeId/mapVersion/occupancyVersion CAS placement via PlaceWorldMapBaseAsync/
            // RelocateWorldMapBaseAsync, untouched by this change). Only the decorative backdrop/
            // phase-mask/contest-treatment art layers above remain - already non-raycast, already
            // real-data-driven (dimming only, from snap.phases[].unlocked) - so the World Map
            // button still opens a real, non-empty, non-deferral view instead of a dead end.
            GameObject markerRoot = new GameObject("WorldMapMarkers", typeof(RectTransform));
            markerRoot.transform.SetParent(_worldMapView.transform, false);
            _worldMapMarkers = markerRoot.transform;
            RenderWorldMapMarkers();
            AddButton("Btn_MapClose", (RectTransform)_worldMapView.transform, RefW - 220, 10, 200, MinTouch, "Close", CloseWorldMapSpatialView);

            _worldMapPanX = 0f; _worldMapPanY = 0f;
            ApplyWorldMapTransform();
            ApplySurfaceLayout();
        }

        private const int WorldWidth = Cc10WorldMapLayout.WorldWidth, WorldHeight = Cc10WorldMapLayout.WorldHeight;

        private static string PhaseMaskFile(string phase, bool reduced)
        {
            string suffix = reduced ? "ReducedMotion" : "Normal";
            switch (phase)
            {
                case Cc10MapPhase.HomeOutpost: return "PhaseMask_Phase1_Outer_" + suffix;
                case Cc10MapPhase.OuterMarches: return "PhaseMask_Phase2_Middle_" + suffix;
                case Cc10MapPhase.InnerReach: return "PhaseMask_Phase3_Inner_" + suffix;
                case Cc10MapPhase.CentralRealm: return "PhaseMask_Phase4_CentralContest_" + suffix;
                default: return null;
            }
        }

        private Image AddWorldMapLayer(string name, string resourcePath, float w = WorldWidth, float h = WorldHeight)
        {
            Sprite sprite = Resources.Load<Sprite>(resourcePath);
            if (sprite == null) return null;
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_worldMapTerrain, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = Vector2.zero;
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Simple;
            img.preserveAspect = false;
            img.raycastTarget = false;
            return img;
        }

        private static void PositionWorldLayer(RectTransform rt, float worldX, float worldY, float w, float h)
        {
            rt.anchoredPosition = new Vector2(worldX, -worldY);
            rt.sizeDelta = new Vector2(w, h);
        }

        /// <summary>Rebuilds every real node well and NPC hotspot marker at its stable world position.
        /// Markers are siblings of the scaled/panned terrain (not children of it), sized as a fixed
        /// MinHitRegionPx regardless of zoom - Cc10WorldMapLayout.WorldToScreen places their centre;
        /// their own RectTransform size never shrinks, so the hit region is always >= 56x56.</summary>
        private void RenderWorldMapMarkers()
        {
            if (_worldMapMarkers == null) return;
            for (int i = _worldMapMarkers.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(_worldMapMarkers.GetChild(i).gameObject);

            Cc10FrontierSnapshot snap = _client.Snapshot;
            if (snap == null) snap = new Cc10FrontierSnapshot();
            RenderUx74DemoNodes();
            if (snap.nodes == null || snap.nodes.Length == 0) return;
            bool reduced = MotionPolicy.ReduceMotion;
            Sprite wellAtlas = Resources.Load<Sprite>("UI/CC10/WorldMap/" + (reduced ? "PlacementWellStates_128px_4State_ReducedMotion" : "PlacementWellStates_128px_4State_Normal"));
            Sprite hotspotAtlas = Resources.Load<Sprite>("UI/CC10/WorldMap/" + (reduced ? "HotspotAtlas_ThreatTiers_ReducedMotion" : "HotspotAtlas_ThreatTiers_Normal"));

            foreach (Cc10MapNodeDto node in snap.nodes ?? Array.Empty<Cc10MapNodeDto>())
            {
                bool adjacentToOwned = Cc10WorldMapLayout.IsAdjacentToOwned(snap.nodes, node.nodeId);
                int cell = Cc10WorldMapLayout.PlacementWellCellIndex(node.owned, node.phaseUnlocked, adjacentToOwned, node.discovered);
                (float wx, float wy) = Cc10WorldMapLayout.WorldPositionForNode(node);
                Sprite crop = CropAtlasCell(wellAtlas, cell, 128, 128, 4);
                GameObject marker = CreateWorldMapMarker("Well_" + node.nodeId, wx, wy, crop, () => RunWorldMapNodeAction(node, adjacentToOwned));
            }
            foreach (Cc10NpcSpotDto spot in snap.spots ?? Array.Empty<Cc10NpcSpotDto>())
            {
                Cc10MapNodeDto ownerNode = (snap.nodes ?? Array.Empty<Cc10MapNodeDto>()).FirstOrDefault(n => n.nodeId == spot.nodeId);
                int tier = Cc10WorldMapLayout.ThreatTierForBand(ownerNode?.phase);
                (float wx, float wy) = Cc10WorldMapLayout.WorldPositionFor(spot.spotId);
                Sprite crop = CropAtlasCell(hotspotAtlas, tier, 64, 128, 12);
                CreateWorldMapMarker("Hotspot_" + spot.spotId, wx, wy, crop, null);
            }
            RenderContestDistrictMarkers(snap);
        }

        /// <summary>The UX74 review page (full-bleed map, tab bar, legend, zoom, node detail with reward icons) is drawn by WorldMapReviewKit so this fallback has no second, hand-placed copy of it.</summary>
        private void RenderUx74DemoNodes()
        {
            if (_worldMapView == null) return;
            Action rebuild = null;
            rebuild = () =>
            {
                Transform old = _worldMapView.transform.Find("WorldMapReviewKit");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                MyriadOfDragons.UI.WorldMapReviewKit.BuildStaticPage(_worldMapView.transform, rebuild, () => SelectSection(Cc10SystemId.Missions), () => SelectSection(Cc10SystemId.IndividualRankings), false);
                Transform kit = _worldMapView.transform.Find("WorldMapReviewKit"); if (kit != null) kit.SetSiblingIndex(_worldMapTerrain != null ? _worldMapTerrain.GetSiblingIndex() + 1 : 0);
                Transform close = _worldMapView.transform.Find("Btn_MapClose"); if (close != null) close.SetAsLastSibling();
            };
            rebuild();
        }

        /// <summary>BE fe0a2f5d - each Central Realm contest district gets a small color swatch
        /// using the server's own deterministic palette-index (OwnerGuildColorKey when Owned,
        /// EnrolledGuildColorKey otherwise). Null stays neutral (no swatch) - never a fabricated
        /// color for a district with no resolved guild. districtId carries no server layout
        /// coordinate, so the three fixed districts are laid out evenly inside the already-rendered
        /// CentralContest treatment rect, never at an invented per-district world position.</summary>
        private void RenderContestDistrictMarkers(Cc10FrontierSnapshot snap)
        {
            // Canonical snapshot first (GetWorldMapSnapshot centralContest, token only when GuildOwned);
            // otherwise the frontier state's district tokens. Legacy pseudonym/*ColorKey fields are never read.
            var swatches = new List<(string districtId, int index)>();
            Cc10WorldMapContestDto[] canonical = _client.WorldMap != null ? _client.WorldMap.centralContest : null;
            if (canonical != null && canonical.Length > 0)
            {
                foreach (Cc10WorldMapContestDto row in canonical)
                {
                    if (row == null || row.ownershipState != Cc10ContestOwnershipState.GuildOwned) continue;
                    int? idx = GuildColorIndexFromToken(row.guildColorToken);
                    if (idx.HasValue) swatches.Add((row.districtId, idx.Value));
                }
            }
            else
            {
                foreach (Cc10ContestDistrictDto d in snap.contestDistricts ?? Array.Empty<Cc10ContestDistrictDto>())
                {
                    if (d == null || IsExplicitlyUnowned(d)) continue;
                    string token = d.status == Cc10ContestStatus.Owned ? d.ownerGuildColorToken : d.enrolledGuildColorToken;
                    int? idx = GuildColorIndexFromToken(token);
                    if (idx.HasValue) swatches.Add((d.districtId, idx.Value));
                }
            }
            float centerX = WorldWidth / 2f, centerY = WorldHeight / 2f;
            for (int i = 0; i < swatches.Count; i++)
            {
                float wx = centerX - 200f + i * 200f;
                float wy = centerY;
                var go = new GameObject("District_" + swatches[i].districtId, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(_worldMapMarkers, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(40f, 40f);
                Image img = go.GetComponent<Image>();
                img.color = GuildPaletteColor(swatches[i].index);
                img.raycastTarget = false;
                var holder = go.AddComponent<Cc10WorldMapMarkerHolder>();
                holder.WorldX = wx; holder.WorldY = wy;
            }
        }

        /// <summary>"GC01".."GC12" -> palette index 0..11; anything else (null, malformed, out of range) is
        /// null so the district stays neutral - a colour is never guessed.</summary>
        public static int? GuildColorIndexFromToken(string token)
        {
            if (string.IsNullOrEmpty(token) || token.Length != 4 || token[0] != 'G' || token[1] != 'C') return null;
            if (!char.IsDigit(token[2]) || !char.IsDigit(token[3])) return null;
            int n = (token[2] - '0') * 10 + (token[3] - '0');
            return n >= 1 && n <= Cc10Rules.GuildColorPaletteSize ? n - 1 : (int?)null;
        }

        private static bool IsExplicitlyUnowned(Cc10ContestDistrictDto district) =>
            district != null && string.Equals(district.status, "ExplicitlyUnowned", StringComparison.Ordinal);

        private static bool IsExplicitlyUnowned(Cc10Row row) =>
            row != null && string.Equals(row.Detail, "ExplicitlyUnowned", StringComparison.Ordinal);

        /// <summary>The client's own fixed 12-color display palette (Cc10Rules.GuildColorPaletteSize)
        /// - the server names only an index (0..11) into this, never an RGB/hex value.</summary>
        private static readonly Color[] GuildPalette = BuildGuildPalette();

        private static Color[] BuildGuildPalette()
        {
            var palette = new Color[Cc10Rules.GuildColorPaletteSize];
            for (int i = 0; i < palette.Length; i++)
                palette[i] = Color.HSVToRGB((float)i / palette.Length, 0.65f, 0.95f);
            return palette;
        }

        private static readonly Color NeutralGuildChipColor = new Color(0.5f, 0.52f, 0.56f, 1f);

        private static Color GuildPaletteColor(int colorKey) =>
            GuildPalette[Mathf.Clamp(colorKey, 0, GuildPalette.Length - 1)];

        private static readonly Dictionary<string, Sprite> WorldMapCellCache = new Dictionary<string, Sprite>();

        private static Sprite CropAtlasCell(Sprite atlas, int cellIndex, int cellW, int cellH, int cellCount)
        {
            if (atlas == null) return null;
            cellIndex = Mathf.Clamp(cellIndex, 0, cellCount - 1);
            string key = atlas.name + "#" + cellIndex;
            if (WorldMapCellCache.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            Rect cell = new Rect(cellIndex * cellW, 0, cellW, cellH);
            Sprite crop = Sprite.Create(atlas.texture, cell, new Vector2(0.5f, 0.5f), atlas.pixelsPerUnit);
            crop.name = key;
            WorldMapCellCache[key] = crop;
            return crop;
        }

        private GameObject CreateWorldMapMarker(string name, float worldX, float worldY, Sprite sprite, Action onClick)
        {
            var go = new GameObject(name, onClick != null ? new[] { typeof(RectTransform), typeof(Image), typeof(Button) } : new[] { typeof(RectTransform), typeof(Image) });
            go.transform.SetParent(_worldMapMarkers, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(Cc10WorldMapLayout.MinHitRegionPx, Cc10WorldMapLayout.MinHitRegionPx);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            Button btn = go.GetComponent<Button>();
            if (btn != null)
            {
                btn.targetGraphic = img;
                btn.transition = Selectable.Transition.None;
                if (onClick != null) btn.onClick.AddListener(() => onClick());
            }
            else
            {
                img.raycastTarget = false;
            }
            var holder = go.AddComponent<Cc10WorldMapMarkerHolder>();
            holder.WorldX = worldX; holder.WorldY = worldY;
            return go;
        }

        private async void RunWorldMapNodeAction(Cc10MapNodeDto node, bool adjacentToOwned)
        {
            string endpoint = node.owned ? null : node.discovered ? Cc10Endpoints.ExpandNode : Cc10Endpoints.DiscoverNode;
            if (endpoint == null) return;
            Cc10CommandOutcome result = await _client.ExecuteAsync(Cc10SystemId.WorldMap, endpoint,
                new Dictionary<string, object> { { "nodeId", node.nodeId } }, node.nodeId);
            if (_status != null) _status.text = FailureLine(result.Outcome, result.Message);
            RenderWorldMapMarkers();
        }

        private void SetWorldMapScale(float scale)
        {
            _worldMapScale = scale;
            (_worldMapPanX, _worldMapPanY) = Cc10WorldMapLayout.ClampPan(_worldMapPanX, _worldMapPanY, _worldMapScale, MapViewportW, MapViewportH);
            ApplyWorldMapTransform();
        }

        /// <summary>Pans the map by a screen-space delta, clamped to the realm bounds (never past the
        /// safe-area viewport edge) - called by the drag handler, presentation-only.</summary>
        public void PanWorldMapForTests(float dx, float dy)
        {
            _worldMapPanX += dx; _worldMapPanY += dy;
            (_worldMapPanX, _worldMapPanY) = Cc10WorldMapLayout.ClampPan(_worldMapPanX, _worldMapPanY, _worldMapScale, MapViewportW, MapViewportH);
            ApplyWorldMapTransform();
        }

        private void ApplyWorldMapTransform()
        {
            if (_worldMapTerrain != null)
            {
                _worldMapTerrain.localScale = new Vector3(_worldMapScale, _worldMapScale, 1f);
                _worldMapTerrain.anchoredPosition = new Vector2(_worldMapPanX, -_worldMapPanY);
            }
            if (_worldMapMarkers != null)
            {
                foreach (Cc10WorldMapMarkerHolder holder in _worldMapMarkers.GetComponentsInChildren<Cc10WorldMapMarkerHolder>(true))
                {
                    (float sx, float sy) = Cc10WorldMapLayout.WorldToScreen(holder.WorldX, holder.WorldY, _worldMapPanX, _worldMapPanY, _worldMapScale);
                    var rt = (RectTransform)holder.transform;
                    rt.anchoredPosition = new Vector2(sx, -sy);
                }
            }
        }

        private void CloseWorldMapSpatialView()
        {
            if (_worldMapView == null) return;
            UnityEngine.Object.DestroyImmediate(_worldMapView);
            _worldMapView = null;
            _worldMapTerrain = null;
            _worldMapMarkers = null;
            ApplySurfaceLayout();
        }

        private void CloseMinigamePlaySurface()
        {
            _veinRelayDriver = null;
            if (_veinRelayResult != null) { UnityEngine.Object.DestroyImmediate(_veinRelayResult); _veinRelayResult = null; }
            _veinRelaySession = null;
            _veinRelayRoundLabel = null;
            _veinRelayCountdownLabel = null;
            _veinRelayLaneButtons = null;
            _veinRelayLaneIcons = null;
            _veinRelayProgressOrnament = null;
            _veinRelayTimeoutOverlay = null;
            if (_minigamePlaySurface == null) return;
            UnityEngine.Object.DestroyImmediate(_minigamePlaySurface);
            _minigamePlaySurface = null;
        }

        /// <summary>Submits the real recorded transcript (see Cc10VeinRelaySession.BuildSubmitPayload's
        /// own doc comment for exactly what is and isn't sent and why). Never computes or asserts
        /// success/failure/score itself - the next RefreshAsync (SettleAsync already calls it on any
        /// successful command) shows whatever the server actually decided.</summary>
        private async System.Threading.Tasks.Task SubmitMinigameResult(Cc10VeinRelaySession session)
        {
            Cc10CommandOutcome result = await _client.ExecuteAsync(Cc10SystemId.Minigame, Cc10Endpoints.SubmitMinigameResult,
                session.BuildSubmitPayload(), "minigame");
            if (_status != null) _status.text = FailureLine(result.Outcome, result.Message);
        }

        public GameObject MinigamePlaySurfaceForTests => _minigamePlaySurface;
        public GameObject SeasonBarForTests => _seasonBar;
        public GameObject GuildHallSubTabBarForTests => _guildHallSubTabBar;
        public string GuildHallSubTabForTests => _guildHallSubTab;

        // ---- widgets (top-left rects) --------------------------------------------------

        public const string WorldMapUnavailableLine = "World Map features open later.";
        private Image _bannerScrim;
        private Outline _bannerFrame;

        /// <summary>Normal: the thin banner strip. Compact: one framed, centred panel (no large empty areas around it).</summary>
        private void ApplyBannerLayout(bool compact)
        {
            if (_banner == null || _bannerScrim == null) return;
            float y = compact ? 232f : 190f, h = compact ? 160f : 34f;
            PlaceStretchX((RectTransform)_bannerScrim.transform, 48, y, 48, h);
            PlaceStretchX(_banner.rectTransform, compact ? 80 : 48, y, compact ? 80 : 48, h);
            _banner.alignment = compact ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            _banner.fontSize = compact ? 32 : 24;
            if (_bannerFrame != null) _bannerFrame.enabled = compact;
        }

        /// <summary>Full-width placement that follows the canvas width: fixed left/right insets, fixed top and height.</summary>
        private static void PlaceStretchX(RectTransform rt, float left, float y, float right, float h)
        {
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0, 1);
            rt.offsetMin = new Vector2(left, -(y + h));
            rt.offsetMax = new Vector2(-right, -y);
        }

        /// <summary>Re-anchors a top-left placed button to the top-right, <paramref name="fromRight"/> px in from the right edge
        /// (keeping its width, height and top).</summary>
        private static void AnchorRight(Button b, float fromRight, float? top = null)
        {
            var rt = (RectTransform)b.transform;
            float y = top ?? -rt.anchoredPosition.y;
            rt.anchorMin = new Vector2(1, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(1, 1);
            rt.anchoredPosition = new Vector2(-fromRight, -y);
        }

        private static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static Image Panel(string name, RectTransform parent, float x, float y, float w, float h, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, x, y, w, h);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private Text Label(string name, RectTransform parent, float x, float y, float w, float h,
            string text, int size, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, x, y, w, h);
            var t = go.GetComponent<Text>();
            t.font = _font;
            t.text = text;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = Color.white;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.raycastTarget = false;
            return t;
        }

        private Button AddButton(string name, RectTransform parent, float x, float y, float w, float h,
            string label, Action onClick, int fontSize = 26)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, x, y, Mathf.Max(w, MinTouch), Mathf.Max(h, MinTouch));
            var img = go.GetComponent<Image>();
            img.color = new Color(0.22f, 0.26f, 0.36f, 1f);
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick());
            HomeV3UiLibrary.ApplyNavTileButton(btn, img);
            bool longLabel = label.Length > 12;
            int labelSize = longLabel ? 12 : Mathf.Min(fontSize, 20);
            float inset = longLabel ? 10f : 18f;
            Text t = Label("Label", (RectTransform)go.transform, inset, 0, Mathf.Max(w, MinTouch) - 2f * inset, Mathf.Max(h, MinTouch),
                label, labelSize, TextAnchor.MiddleCenter);
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 10;
            t.resizeTextMaxSize = labelSize;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            TouchTarget.Expand(btn);      // CR-658 (P658): every Frontier button (the section tabs, Close, the actions) has an 88 px hit area
            return btn;
        }

        internal sealed class Cc10TextScrim : MonoBehaviour
        {
            private Text _text;
            private Image _scrim;

            public static void Bind(Text text, Image scrim)
            {
                if (text == null || scrim == null) return;
                var c = text.gameObject.AddComponent<Cc10TextScrim>();
                c._text = text;
                c._scrim = scrim;
                scrim.enabled = !string.IsNullOrEmpty(text.text);
            }

            private void LateUpdate()
            {
                if (_text != null && _scrim != null) _scrim.enabled = !string.IsNullOrEmpty(_text.text);
            }
        }
    }
    /// <summary>Display-only countdown for the server-issued Vein Relay deadline (session.expiresUtcMs,
    /// read through the same Cc10ServerClock every other timer in this shell uses - device clock
    /// rollback/advance cannot move it). Never decides Expired itself; it only shows the remaining time
    /// and locks the lane/abandon buttons once it visibly runs out, so a real Submit cannot race past a
    /// deadline the player can see has already passed. The server is the only authority on the actual
    /// terminal state, seen on the next refresh.</summary>
    public sealed class Cc10VeinRelayCountdownTimer : MonoBehaviour
    {
        private Cc10ServerClock _clock;
        private long _expiresUtcMs;
        private Text _label;
        private List<Button> _lockOnExpiry;
        private bool _wasInteractable;
        private bool _locked;

        /// <summary>Fired once, the first frame the countdown visibly runs out - lets the presenter
        /// show the approved timeout overlay. Display only; the real Expired transition is still
        /// server-decided on the next refresh.</summary>
        public Action OnExpired;

        /// <summary>Optional timer bar (UX76): its fill width follows the server clock between the session's started and expiry times.</summary>
        public RectTransform BarFill;
        public float BarWidth;
        public long StartedUtcMs;

        public void Initialize(Cc10ServerClock clock, long expiresUtcMs, Text label, List<Button> lockOnExpiry, bool wasInteractable)
        {
            _clock = clock;
            _expiresUtcMs = expiresUtcMs;
            _label = label;
            _lockOnExpiry = lockOnExpiry;
            _wasInteractable = wasInteractable;
        }

        private void Update()
        {
            if (_clock == null || _label == null) return;
            long remainingMs = _clock.RemainingMs(_expiresUtcMs);
            if (BarFill != null && _expiresUtcMs > StartedUtcMs)
                BarFill.sizeDelta = new Vector2(BarWidth * Mathf.Clamp01((float)remainingMs / (_expiresUtcMs - StartedUtcMs)), BarFill.sizeDelta.y);
            if (remainingMs <= 0)
            {
                if (!_locked)
                {
                    _locked = true;
                    if (_lockOnExpiry != null)
                        foreach (Button b in _lockOnExpiry) if (b != null) b.interactable = false;
                    OnExpired?.Invoke();
                }
                _label.text = StringTable.T("cc10frontierpresenter.time_s_up_waiting_for_server", "Time's up - waiting for server");
                return;
            }
            if (_wasInteractable) _label.text = Mathf.CeilToInt(remainingMs / 1000f) + "s remaining";
        }
    }

    /// <summary>Plain data holder pinning a World Map marker's stable real-world position (see
    /// Cc10WorldMapLayout.WorldPositionFor) - the marker's own RectTransform never changes size, only
    /// ApplyWorldMapTransform's anchoredPosition, so its hit region never shrinks below 56x56.</summary>
    public sealed class Cc10WorldMapMarkerHolder : MonoBehaviour
    {
        public float WorldX;
        public float WorldY;
    }
}

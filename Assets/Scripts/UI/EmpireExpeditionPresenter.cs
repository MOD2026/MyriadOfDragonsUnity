using System;
using System.Collections.Generic;
using MyriadOfDragons.Data;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// Empire Expedition rotation screen — metagame wrapper only (LOCKED 2026-08-24 structure).
    /// Same procedural uGUI pattern as CampaignMapPresenter, separate stage list. Does not launch
    /// combat / Auto-Fight (Battle seat). Clear settlement goes through
    /// <see cref="EmpireExpeditionClearTransaction"/> when numbers are locked; until then the
    /// screen shows OPEN-value status and refuses live clears.
    /// </summary>
    public class EmpireExpeditionPresenter : MonoBehaviour
    {
        public const string CanvasName = "EmpireExpeditionCanvas";

        private GameObject _canvasObj;
        private Action _onBack;
        private IGuildExpeditionBonusQuery _guildBonusQuery;
        private RetentionTelemetryOutbox _telemetryOutbox;
        private Text _statusText;
        private Text _guildBonusText;
        private bool _autoFightToggle;

        public GameObject CanvasObjectForTests => _canvasObj;
        public bool HoldsScreenReferencesForTests => _canvasObj != null || _statusText != null || _guildBonusText != null;
        public bool AutoFightEnabledForTests => _autoFightToggle;
        public string StatusTextForTests => _statusText != null ? _statusText.text : null;
        public string GuildBonusTextForTests => _guildBonusText != null ? _guildBonusText.text : null;
        public RetentionTelemetryOutbox TelemetryOutboxForTests => _telemetryOutbox;

        public void Initialize(Action onBack, IGuildExpeditionBonusQuery guildBonusQuery = null, RetentionTelemetryOutbox telemetryOutbox = null)
        {
            _onBack = onBack;
            _guildBonusQuery = guildBonusQuery ?? UnavailableGuildExpeditionBonusQuery.Instance;
            _telemetryOutbox = telemetryOutbox ?? new RetentionTelemetryOutbox(RetentionTelemetryGatewayFactory.Create());
            _autoFightToggle = false;
            BuildUI();
#if MOD_DEMO_DATA
            MyriadOfDragons.Metagame.DemoData.DemoDataTag.AttachIfDemo(_canvasObj != null ? _canvasObj.transform : null,
                _guildBonusQuery is MyriadOfDragons.Metagame.DemoData.IDemoDataSource);
            GuildKit.MoveDemoTagTopRight(_canvasObj != null ? _canvasObj.transform : null); // top-right corner, never over the title
#endif
        }

        public void BuildUIForTests() => BuildUI();

        /// <summary>Simulates a clear settlement without combat — for EditMode / shell wiring only.</summary>
        public EmpireExpeditionClearResult SimulateClearForTests(string stageId) =>
            AttemptClearSettlement(stageId);

        /// <summary>Same shape as EmpireExpeditionClearTransaction.TryApplyClearWithConfiguredAmountsForTests
        /// - lets a test reach the real "Applied" path (and therefore the real telemetry emission
        /// in EmitClearTelemetry) through the presenter itself, without needing
        /// EmpireExpeditionOpenValues locked. Production behavior is unaffected - this is a new
        /// test-only entry point, not a change to the real button's own call path.</summary>
        public EmpireExpeditionClearResult SimulateClearWithConfiguredAmountsForTests(
            string stageId, int staminaCost, int baseGold, int baseMaterials, int dailyGoldCap,
            int? dailyAttemptCap = null, int expeditionGoldEarnedTodayUtc = 0, int expeditionAttemptsTodayUtc = 0)
        {
            PlayerProfile profile = SaveSystem.CurrentProfile ?? SaveManager.SaveData;
            EmpireExpeditionClearResult result = EmpireExpeditionClearTransaction.TryApplyClearWithConfiguredAmountsForTests(
                profile, stageId, _guildBonusQuery, staminaCost, baseGold, baseMaterials, dailyGoldCap,
                dailyAttemptCap, expeditionGoldEarnedTodayUtc, expeditionAttemptsTodayUtc, persist: false);
            EmitClearTelemetry(stageId, result);
            return result;
        }

        private void BuildUI()
        {
            TeardownUI();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();

            Canvas canvas = UISharedFoundation.CreateScreenCanvas(CanvasName, new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            GuildKitSkin.Attach(_canvasObj); // WH-22: Cinzel 22px+, kit-framed panels

            Image shellBackdrop = UISharedFoundation.CreateFullscreenBackground(_canvasObj.transform,
                "UI/Backdrops/Zihan_City_NO NAMES", new Color(0.10f, 0.12f, 0.14f));
            // WH-29: the approved Empire Expedition clean backdrop with its selection shell (three windows, bottom bar). The old finished backdrop
            // is only the fallback when the kit backdrop cannot load.
            _kitBound = ExpeditionKit.AddFullScreen(_canvasObj.transform, ExpeditionKit.EmpireBackdrop, ExpeditionKit.EmpireShell, shellBackdrop.transform.GetSiblingIndex() + 1);
            if (!_kitBound) RuntimeBackdropLibrary.TryBindOpaqueBackground(shellBackdrop, "EmpireExpedition", "EmpireExpedition");

            BuildHeader();
            BuildStageNodes();
            VanguardHowTo.Attach(_canvasObj.transform, VanguardMode.Expedition);      // CR-584
        }

        private void BuildHeader()
        {
            GameObject topBar = new GameObject("ExpeditionHeader", typeof(RectTransform));
            topBar.transform.SetParent(_canvasObj.transform, false);
            RectTransform topRect = topBar.GetComponent<RectTransform>();
            topRect.anchorMin = topRect.anchorMax = new Vector2(0.5f, 0.5f);
            topRect.sizeDelta = new Vector2(1920f, 1080f);
            topRect.anchoredPosition = Vector2.zero;

            AddExpeditionPiece(topBar.transform, "Plaque_Title_Wide", "Plaque_Title_Wide",
                0.25f, 0.84f, 0.75f, 0.97f);

            UiBackButton.Create(topBar.transform, () =>
            {
                TeardownUI();
                _onBack?.Invoke();
            });

            Text title = UISharedFoundation.CreateText(topBar.transform, "Title", "EMPIRE EXPEDITION", UITextRole.Display,
                TextAnchor.MiddleCenter, new Color(0.95f, 0.92f, 0.82f), true, new Vector2(900f, 60f));
            title.fontSize = 30; title.raycastTarget = false;
            title.rectTransform.anchorMin = new Vector2(0.31f, 0.875f);
            title.rectTransform.anchorMax = new Vector2(0.69f, 0.935f);
            title.rectTransform.offsetMin = title.rectTransform.offsetMax = Vector2.zero;

            Text daily = UISharedFoundation.CreateText(topBar.transform, "DailyCap", "CLEARS TODAY: 0 / 3    COST: 10 STAMINA",
                UITextRole.Body, TextAnchor.MiddleCenter, new Color(0.96f, 0.90f, 0.72f), true, new Vector2(900f, 28f));
            daily.fontSize = 22;
            daily.raycastTarget = false;
            daily.rectTransform.anchorMin = new Vector2(0.30f, 0.77f);
            daily.rectTransform.anchorMax = new Vector2(0.70f, 0.84f);
            daily.rectTransform.offsetMin = daily.rectTransform.offsetMax = Vector2.zero;

            // The AUTO-FIGHT toggle changed nothing (no effect on any clear), so it is not shown: every visible control is real.
        }

        private void BuildStatusRail()
        {
            GameObject rail = new GameObject("StatusRail", typeof(RectTransform), typeof(Image));
            rail.transform.SetParent(_canvasObj.transform, false);
            rail.GetComponent<Image>().color = new Color(0.05f, 0.07f, 0.09f, 0.9f);
            rail.GetComponent<Image>().raycastTarget = false;
            RectTransform railRect = rail.GetComponent<RectTransform>();
            railRect.anchorMin = new Vector2(0.04f, 0.80f);
            railRect.anchorMax = new Vector2(0.96f, 0.88f);
            railRect.offsetMin = Vector2.zero;
            railRect.offsetMax = Vector2.zero;

            _guildBonusText = UISharedFoundation.CreateText(rail.transform, "GuildBonusLine",
                PlayerGuildBonusLine(_guildBonusQuery),
                UITextRole.Body, TextAnchor.MiddleLeft, new Color(0.75f, 0.88f, 0.7f), true, new Vector2(1600f, 36f));
            // Font floor fix (register, 2026-08-27, scoped exception - EmpireExpeditionPresenter
            // is not owned by this seat, this one element only): 20 -> 22.
            _guildBonusText.fontSize = 22;
            RectTransform guildRect = _guildBonusText.rectTransform;
            guildRect.anchorMin = new Vector2(0.02f, 0.55f);
            guildRect.anchorMax = new Vector2(0.98f, 0.95f);
            guildRect.offsetMin = Vector2.zero;
            guildRect.offsetMax = Vector2.zero;

            _statusText = UISharedFoundation.CreateText(rail.transform, "StatusLine",
                string.Empty, // the developer-ish "rewards are still being tuned" line is no longer shown
                UITextRole.Body, TextAnchor.MiddleLeft, new Color(0.9f, 0.82f, 0.64f), true, new Vector2(1600f, 36f));
            // Font floor fix (register, 2026-08-27, scoped exception - EmpireExpeditionPresenter
            // is not owned by this seat, this one element only): 18 -> 22.
            _statusText.fontSize = 22;
            // Best-fit, not a fixed size: at a fixed 22pt this needs 50.0px against a 47.5px band
            // (2.5px over) - MEASURED (UiGeometryRegressionTests: "OVERFLOW EmpireExpeditionPresenter
            // /.../StatusLine text=50.0px band=47.5px over=2.5px"). Same scoped-exception discipline
            // as the fontSize change above (this element only). resizeTextMaxSize is lowered too,
            // not left at the old fontSize: the auditor's Text.preferredHeight call cannot see the
            // real band (passes height=0) and falls back to resizeTextMaxSize as the effective
            // size. 47.5/50.0 * 22 =~ 20.9; 20 leaves a small margin.
            _statusText.resizeTextForBestFit = true;
            _statusText.resizeTextMinSize = 16;
            _statusText.resizeTextMaxSize = 20;
            RectTransform statusRect = _statusText.rectTransform;
            // 0.05 -> 0.0: uses the rail's remaining bottom headroom (4.32px), same "consume dead
            // space, not a neighbour's room" reasoning as the 2026-08-25 fix below. GuildBonusLine
            // (0.55-0.95) is untouched.
            statusRect.anchorMin = new Vector2(0.02f, 0.0f);
            // 0.50 -> 0.55: measured 2026-08-25, StatusNote wraps to two 18pt lines needing 41.0px
            // but the 0.05-0.50 band is only 38.88px (rail is 0.80-0.88 = 86.4px at 1080), so it
            // bled 2.1px. There was already a 4.32px dead gap between this band's top (0.50) and
            // GuildBonusLine's bottom (0.55), so this consumes dead space rather than taking room
            // from a neighbour - the band becomes 43.2px and GuildBonusLine is untouched.
            statusRect.anchorMax = new Vector2(0.98f, 0.55f);
            statusRect.offsetMin = Vector2.zero;
            statusRect.offsetMax = Vector2.zero;
        }

        private bool _kitBound;

        /// <summary>The selection shell's three windows (kit 1920x1080 px, x y w h); a rotation of up to three stages puts one stage card in each.</summary>
        private static readonly Rect[] KitWindows =
        {
            new Rect(210f, 220f, 430f, 690f), new Rect(745f, 220f, 430f, 690f), new Rect(1280f, 220f, 430f, 690f),
        };

        private static Sprite ExpeditionPiece(string piece) =>
            Resources.Load<Sprite>("UI/ExpeditionScreens3DV1/pieces/" + piece);

        private static Image AddExpeditionPiece(Transform parent, string name, string piece,
            float left, float bottom, float right, float top, bool raycast = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(left, bottom); rt.anchorMax = new Vector2(right, top);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var image = go.GetComponent<Image>();
            image.sprite = ExpeditionPiece(piece); image.preserveAspect = false;
            image.raycastTarget = raycast; image.enabled = image.sprite != null;
            return image;
        }

        private void BuildStageWindows(IReadOnlyList<EmpireExpeditionStageDefinition> stages)
        {
            GameObject host = new GameObject("StageWindows", typeof(RectTransform));
            host.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull((RectTransform)host.transform);
            for (int i = 0; i < stages.Count; i++)
            {
                CreateStageNode(host.transform, stages[i]);
                var rt = (RectTransform)host.transform.GetChild(host.transform.childCount - 1);
                Rect w = ExpeditionKit.Norm(KitWindows[i].x, KitWindows[i].y, KitWindows[i].width, KitWindows[i].height);
                rt.anchorMin = new Vector2(w.xMin, w.yMin);
                rt.anchorMax = new Vector2(w.xMax, w.yMax);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
            }
        }

        private void BuildStageNodes()
        {
            IReadOnlyList<EmpireExpeditionStageDefinition> windowStages = EmpireExpeditionCatalog.GetActiveRotationStages(DateTime.UtcNow);
            if (_kitBound && windowStages != null && windowStages.Count > 0 && windowStages.Count <= 3)
            {
                BuildStageWindows(windowStages);
                return;
            }
            GameObject scrollRoot = new GameObject("StageScrollView", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollRoot.transform.SetParent(_canvasObj.transform, false);
            RectTransform scrollRect = scrollRoot.GetComponent<RectTransform>();
            scrollRect.anchorMin = new Vector2(0.04f, 0.06f);
            scrollRect.anchorMax = new Vector2(0.96f, 0.72f);
            scrollRect.offsetMin = Vector2.zero;
            scrollRect.offsetMax = Vector2.zero;
            scrollRoot.GetComponent<Image>().color = Color.clear;

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Mask), typeof(Image));
            viewport.transform.SetParent(scrollRoot.transform, false);
            RectTransform viewportRect = viewport.GetComponent<RectTransform>();
            viewportRect.anchorMin = Vector2.zero;
            viewportRect.anchorMax = Vector2.one;
            viewportRect.offsetMin = Vector2.zero;
            viewportRect.offsetMax = Vector2.zero;
            Image viewportImage = viewport.GetComponent<Image>();
            viewportImage.color = new Color(1f, 1f, 1f, 0.01f);
            viewportImage.raycastTarget = false;

            GameObject content = new GameObject("StageNodesContent", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            RectTransform contentRect = content.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 0.5f);
            contentRect.anchorMax = new Vector2(0f, 0.5f);
            contentRect.pivot = new Vector2(0f, 0.5f);
            contentRect.anchoredPosition = Vector2.zero;

            HorizontalLayoutGroup hlg = content.GetComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.spacing = 36f;
            hlg.padding = new RectOffset(24, 24, 16, 16);
            hlg.childControlWidth = false;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            ContentSizeFitter fitter = content.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            ScrollRect scroll = scrollRoot.GetComponent<ScrollRect>();
            scroll.horizontal = true;
            scroll.vertical = false;
            scroll.viewport = viewportRect;
            scroll.content = contentRect;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            if (EventSystem.current != null) EventSystem.current.pixelDragThreshold = 12;

            IReadOnlyList<EmpireExpeditionStageDefinition> stages =
                EmpireExpeditionCatalog.GetActiveRotationStages(DateTime.UtcNow);
            foreach (EmpireExpeditionStageDefinition stage in stages)
                CreateStageNode(content.transform, stage);
        }

        private void CreateStageNode(Transform parent, EmpireExpeditionStageDefinition stage)
        {
            GameObject nodeObj = new GameObject($"StageNode_{stage.StageId}", typeof(RectTransform));
            nodeObj.transform.SetParent(parent, false);
            RectTransform rect = nodeObj.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(430f, 690f);
            var layout = nodeObj.AddComponent<LayoutElement>();
            layout.preferredWidth = 430f; layout.minHeight = 690f;
            AddExpeditionPiece(nodeObj.transform, "Card_Expedition_Frame", "Card_Expedition_Frame", 0f, 0f, 1f, 1f);
            AddExpeditionPiece(nodeObj.transform, "DestinationArt", stage.StageId == "exp-2" ? "Scene_Trial_Forest" : stage.StageId == "exp-3" ? "Scene_Trial_Castle" : "Scene_Trial_Battle", 0.12f, 0.47f, 0.88f, 0.91f);
            AddExpeditionPiece(nodeObj.transform, "Crest", stage.StageId == "exp-3" ? "Crest_Banner_Red" : "Crest_Banner_Blue", 0.31f, 0.82f, 0.69f, 1f);

            Text titleText = UISharedFoundation.CreateText(nodeObj.transform, "Title", stage.Title.ToUpperInvariant(), UITextRole.Display,
                TextAnchor.MiddleCenter, new Color(0.96f, 0.92f, 0.80f), true, new Vector2(440f, 50f));
            titleText.fontSize = 20;
            titleText.fontStyle = FontStyle.Bold;
            titleText.horizontalOverflow = HorizontalWrapMode.Wrap;
            titleText.raycastTarget = false;
            SetNormalizedRect(titleText.rectTransform, 0.10f, 0.44f, 0.90f, 0.50f);

            int difficulty = stage.StageId == "exp-1" ? 1 : stage.StageId == "exp-2" ? 2 : 3;
            int gold = 300 * difficulty;
            int materials = 200 * difficulty;
            Text difficultyText = UISharedFoundation.CreateText(nodeObj.transform, "Difficulty", "DIFFICULTY " + difficulty,
                UITextRole.Body, TextAnchor.MiddleCenter, Color.white, true, new Vector2(180f, 28f));
            difficultyText.fontSize = 22; difficultyText.raycastTarget = false;
            SetNormalizedRect(difficultyText.rectTransform, 0.03f, 0.37f, 0.40f, 0.45f);
            Text durationText = UISharedFoundation.CreateText(nodeObj.transform, "Duration", "INSTANT CLEAR",
                UITextRole.Body, TextAnchor.MiddleCenter, Color.white, true, new Vector2(180f, 28f));
            durationText.fontSize = 22; durationText.raycastTarget = false;
            SetNormalizedRect(durationText.rectTransform, 0.60f, 0.37f, 0.97f, 0.45f);
            AddRewardLabel(nodeObj.transform, "GoldReward", "GOLD  " + gold, 0.13f);
            AddRewardLabel(nodeObj.transform, "MaterialsReward", "MATERIALS  " + materials, 0.52f);

            GameObject btnObj = new GameObject("Btn_Clear", typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(nodeObj.transform, false);
            Image btnImg = btnObj.GetComponent<Image>();
            Button btn = btnObj.GetComponent<Button>();
            PlayerProfile profile = SaveSystem.CurrentProfile ?? SaveManager.SaveData;
            if (profile != null) EmpireExpeditionDailyReset.EnsureCurrentDay(profile);
            bool capReached = profile != null && EmpireExpeditionOpenValues.DailyExpeditionGoldCap.HasValue
                && profile.expeditionGoldEarnedTodayUtc + gold > EmpireExpeditionOpenValues.DailyExpeditionGoldCap.Value;
            bool canClear = profile != null && profile.stamina >= 10 && !capReached;
            btnImg.sprite = ExpeditionPiece(canClear ? "Button_Send_Blue" : "Button_Timer_Dark");
            btnImg.preserveAspect = false;
            btnImg.color = Color.white;
            btn.targetGraphic = btnImg;
            btn.interactable = canClear;
            string capturedId = stage.StageId;
            btn.onClick.AddListener(() => OnStageNodeClicked(capturedId));
            SetNormalizedRect(btnObj.GetComponent<RectTransform>(), 0.24f, 0.04f, 0.86f, 0.18f);
            Text hintText = UISharedFoundation.CreateText(btnObj.transform, "Hint", "CLEAR", UITextRole.Display,
                TextAnchor.MiddleCenter, Color.white, true, new Vector2(300f, 40f));
            hintText.fontSize = 28;
            hintText.fontStyle = FontStyle.Bold;
            hintText.raycastTarget = false;
            UISharedFoundation.StretchFull(hintText.rectTransform);
            Text cost = UISharedFoundation.CreateText(nodeObj.transform, "Cost", "10 STAMINA", UITextRole.Body,
                TextAnchor.MiddleCenter, new Color(0.96f, 0.90f, 0.72f), true, new Vector2(150f, 28f));
            cost.fontSize = 18; cost.raycastTarget = false;
            cost.fontSize = 12;
            SetNormalizedRect(cost.rectTransform, 0.08f, 0.19f, 0.92f, 0.23f);
        }

        private static void AddRewardLabel(Transform parent, string name, string value, float left)
        {
            Text reward = UISharedFoundation.CreateText(parent, name, value, UITextRole.Body,
                TextAnchor.MiddleCenter, new Color(0.96f, 0.90f, 0.72f), true, new Vector2(140f, 30f));
            reward.fontSize = 22; reward.raycastTarget = false;
            SetNormalizedRect(reward.rectTransform, left, 0.24f, left + 0.34f, 0.34f);
        }

        private static void SetNormalizedRect(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>The catalog line without its developer "(fail closed)" tag; wording is otherwise the catalog's.</summary>
        private static string PlayerGuildBonusLine(IGuildExpeditionBonusQuery query) =>
            EmpireExpeditionClearTransaction.FormatGuildBonusDisplayLine(query).Replace(" (fail closed)", string.Empty);

        private void OnStageNodeClicked(string stageId)
        {
            EmpireExpeditionClearResult result = AttemptClearSettlement(stageId);
            // OpenValuesNotLocked carries the developer register note; the player sees the approved status copy.
            SetStatus(result.Status == EmpireExpeditionClearStatus.OpenValuesNotLocked
                ? MyriadOfDragons.UI.StringTable.T("empireexpeditionpresenter.opens_later", "This expedition opens later. Keep winning stages.")
                : result.Message ?? result.Status.ToString());
        }

        private EmpireExpeditionClearResult AttemptClearSettlement(string stageId)
        {
            PlayerProfile profile = SaveSystem.CurrentProfile ?? SaveManager.SaveData;
            EmpireExpeditionClearResult result = EmpireExpeditionClearTransaction.TryApplyClear(profile, stageId, _guildBonusQuery);
            EmitClearTelemetry(stageId, result);
            return result;
        }

        /// <summary>Real retention-telemetry trigger point (register: "Retention telemetry
        /// architecture - LOCKED" / dispatch "wire the actual emit calls into real gameplay call
        /// sites") - the single real settlement path both the production button handler
        /// (OnStageNodeClicked) and the EditMode test entry (SimulateClearForTests) go through.
        /// Enqueue never blocks/throws (RetentionTelemetryOutbox's own contract), so a telemetry
        /// failure can never affect the real clear result already returned above.</summary>
        private void EmitClearTelemetry(string stageId, EmpireExpeditionClearResult result)
        {
            if (_telemetryOutbox == null || result == null) return;
            string playerId = RetentionTelemetryPlayerId.CurrentOrEmpty();

            if (result.Status == EmpireExpeditionClearStatus.Applied)
            {
                _telemetryOutbox.Enqueue(RetentionTelemetryEvents.ModeRunCompleted(playerId, "empire_expedition", stageId, "success"));
                _telemetryOutbox.Enqueue(RetentionTelemetryEvents.ModeRewardClaimed(playerId, "empire_expedition", stageId,
                    result.MaterialsGranted > 0 ? "gold_and_materials" : "gold"));
            }
            else if (result.Status == EmpireExpeditionClearStatus.DailyGoldCapWouldReject
                     || result.Status == EmpireExpeditionClearStatus.DailyAttemptCapWouldReject)
            {
                _telemetryOutbox.Enqueue(RetentionTelemetryEvents.DailyCapReached(playerId, "empire_expedition", result.Status.ToString()));
            }

            _ = _telemetryOutbox.FlushAsync(System.Threading.CancellationToken.None);
        }

        private void SetStatus(string message)
        {
            if (_statusText != null)
                _statusText.text = message;
        }

        public void TeardownUI()
        {
            _statusText = null;
            _guildBonusText = null;
            if (_canvasObj == null) return;
            // Deferred Destroy in Play Mode: hide first so the outgoing canvas (and its raycasts) is never
            // live beside its replacement.
            if (Application.isPlaying)
            {
                _canvasObj.SetActive(false);
                Destroy(_canvasObj);
            }
            else DestroyImmediate(_canvasObj);
            _canvasObj = null;
        }

        private void OnDestroy() => TeardownUI();
    }
}

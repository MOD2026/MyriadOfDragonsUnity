using System.Collections.Generic;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    public enum ChapterGo { CampaignMap, BuildMode }

    /// <summary>CR-113 (D363, amended by D367): one row of the chapter chain.</summary>
    public sealed class ChapterRow
    {
        public string Id, Title;
        public bool Done;
        public int Count, Total;
        public ChapterGo Go;
    }

    /// <summary>
    /// CR-113: the Chapter 1 chain as PLAIN logic, derived from existing state only (cleared stages in <c>claimedStageRewardIds</c>, building placement records, the Castle level). No new save field, nothing granted.
    /// Rows (D367): Win Stage 1-1 (includes forming the first line); Place your Barracks (includes returning to the Empire); Continue the campaign (the next unlocked stage); Build your first support structure (Quarry first,
    /// then Storage, per the D313 unlocks); Clear Chapter 1 (the LAST sub-stage of big stage 6, read from the campaign data); Review the chapter record.
    /// </summary>
    public static class EmpireChapterModel
    {
        public const string Title = "CHAPTER PROGRESS";
        public const string CollectLabelReady = "Collect Progress Reward";
        public const string CollectLabelCampaign = "Campaign Reward Ready - Collect";
        public const string StepDoneLabel = "Progress Complete - Continue";
        public const string NoExtraReward = "Uses existing campaign reward. No additional reward.";

        /// <summary>The Chapter 1 sub-stages in the campaign's own order (ids starting "1-").</summary>
        public static List<CampaignStageData> Chapter1(IEnumerable<CampaignStageData> all)
        {
            var list = new List<CampaignStageData>();
            if (all != null) foreach (CampaignStageData s in all) if (s != null && s.stageId != null && s.stageId.StartsWith("1-")) list.Add(s);
            return list;
        }

        /// <summary>The LAST sub-stage of big stage 6 of the chapter, read from the data (never hardcoded); null when the chapter has no stages.</summary>
        public static CampaignStageData ChapterFinale(List<CampaignStageData> chapterStages)
        {
            List<List<CampaignStageData>> groups = CampaignBigStages.Group(chapterStages);
            if (groups.Count == 0) return null;
            List<CampaignStageData> last = groups[groups.Count - 1];
            return last.Count > 0 ? last[last.Count - 1] : null;
        }

        private static bool Cleared(PlayerProfile p, string stageId) => p?.claimedStageRewardIds != null && p.claimedStageRewardIds.Contains(stageId);
        private static bool Placed(PlayerProfile p, EmpireBuildingKind k) => EmpireBuildingPlacements.TryGet(p, k, out _, out _);

        /// <summary>D313 eligibility from existing state: Quarry needs Castle level 2 and Stage 1-1 cleared; Storage needs Castle level 3 and Stage 1-3 cleared.</summary>
        public static bool QuarryEligible(PlayerProfile p) => p != null && EmpireBuildingLevels.LevelOf(p, EmpireBuildingKind.Castle) >= 2 && Cleared(p, "1-1");
        public static bool StorageEligible(PlayerProfile p) => p != null && EmpireBuildingLevels.LevelOf(p, EmpireBuildingKind.Castle) >= 3 && Cleared(p, "1-3");

        public static List<ChapterRow> Build(PlayerProfile p, List<CampaignStageData> chapter)
        {
            var rows = new List<ChapterRow>();
            int clearedCount = 0; string nextStage = null;
            if (chapter != null)
                foreach (CampaignStageData s in chapter)
                {
                    if (Cleared(p, s.stageId)) clearedCount++;
                    else if (nextStage == null && s.stageId != "1-1") nextStage = s.stageId;
                }
            bool first = Cleared(p, "1-1");
            rows.Add(new ChapterRow { Id = "win_1_1", Title = "Win Stage 1-1", Done = first, Count = first ? 1 : 0, Total = 1, Go = ChapterGo.CampaignMap });
            bool barracks = Placed(p, EmpireBuildingKind.Barracks);
            rows.Add(new ChapterRow { Id = "place_barracks", Title = "Place your Barracks", Done = barracks, Count = barracks ? 1 : 0, Total = 1, Go = ChapterGo.BuildMode });
            bool cont = clearedCount >= 2;
            rows.Add(new ChapterRow { Id = "continue", Title = nextStage != null && !cont ? "Win Stage " + nextStage : "Continue the campaign", Done = cont, Count = cont ? 1 : 0, Total = 1, Go = ChapterGo.CampaignMap });
            bool support = Placed(p, EmpireBuildingKind.Quarry) || Placed(p, EmpireBuildingKind.Storage);
            string supportName = !QuarryEligible(p) && StorageEligible(p) ? "Storage" : "Quarry";            // Quarry first, then Storage
            rows.Add(new ChapterRow { Id = "support", Title = "Build your " + supportName, Done = support, Count = support ? 1 : 0, Total = 1, Go = ChapterGo.BuildMode });
            CampaignStageData finale = ChapterFinale(chapter);
            bool clear = finale != null && Cleared(p, finale.stageId);
            rows.Add(new ChapterRow { Id = "clear_chapter", Title = "Clear Chapter 1", Done = clear, Count = clearedCount, Total = chapter != null ? chapter.Count : 0, Go = ChapterGo.CampaignMap });
            rows.Add(new ChapterRow { Id = "review", Title = "Review the chapter record", Done = false, Count = clear ? 1 : 0, Total = 1, Go = ChapterGo.CampaignMap });   // a record to open, not a state: stays the last objective
            return rows;
        }

        /// <summary>CR-207: the chapter the card is about: the first chapter whose finale (the last stage of its last big stage) is not cleared yet; once every chapter is cleared, the last one.</summary>
        public static int ActiveChapter(PlayerProfile p, IEnumerable<CampaignStageData> all)
        {
            var finaleByChapter = new SortedDictionary<int, CampaignStageData>();
            if (all != null)
                foreach (CampaignStageData s in all)
                {
                    int dash = s?.stageId == null ? -1 : s.stageId.IndexOf('-');
                    if (dash > 0 && int.TryParse(s.stageId.Substring(0, dash), out int ch)) finaleByChapter[ch] = s;      // later stages overwrite earlier: the chapter's last listed stage
                }
            int last = 1;
            foreach (var kv in finaleByChapter)
            {
                last = kv.Key;
                CampaignStageData finale = ChapterFinale(StagesOfChapter(all, kv.Key));
                if (finale != null && !Cleared(p, finale.stageId)) return kv.Key;
            }
            return last;
        }

        public static List<CampaignStageData> StagesOfChapter(IEnumerable<CampaignStageData> all, int chapter)
        {
            var list = new List<CampaignStageData>();
            if (all != null) foreach (CampaignStageData s in all) if (s != null && s.stageId != null && s.stageId.StartsWith(chapter + "-")) list.Add(s);
            return list;
        }

        /// <summary>The rows for any chapter. Chapter 1 keeps its authored chain (building rows included); a later chapter has three rows read only from the campaign data and the cleared stages: win the next open stage, clear the chapter, review the record.</summary>
        public static List<ChapterRow> BuildFor(PlayerProfile p, List<CampaignStageData> chapter, int chapterNumber)
        {
            if (chapterNumber <= 1) return Build(p, chapter);
            var rows = new List<ChapterRow>();
            int clearedCount = 0; string nextStage = null;
            if (chapter != null)
                foreach (CampaignStageData s in chapter)
                {
                    if (Cleared(p, s.stageId)) clearedCount++;
                    else if (nextStage == null) nextStage = s.stageId;
                }
            int total = chapter != null ? chapter.Count : 0;
            rows.Add(new ChapterRow { Id = "next_stage", Title = nextStage != null ? "Win Stage " + nextStage : "Continue the campaign", Done = nextStage == null, Count = nextStage == null ? 1 : 0, Total = 1, Go = ChapterGo.CampaignMap });      // CR-507b: the stage row counts ITS OWN win (0/1, 1/1 once cleared); the chapter-wide count is on the Clear Chapter row
            CampaignStageData finale = ChapterFinale(chapter);
            bool clear = finale != null && Cleared(p, finale.stageId);
            rows.Add(new ChapterRow { Id = "clear_chapter", Title = "Clear Chapter " + chapterNumber, Done = clear, Count = clearedCount, Total = total, Go = ChapterGo.CampaignMap });
            rows.Add(new ChapterRow { Id = "review", Title = "Review the chapter record", Done = false, Count = clear ? 1 : 0, Total = 1, Go = ChapterGo.CampaignMap });
            return rows;
        }

        public static ChapterRow Current(List<ChapterRow> rows) { foreach (ChapterRow r in rows) if (!r.Done) return r; return rows.Count > 0 ? rows[rows.Count - 1] : null; }
        public static int DoneCount(List<ChapterRow> rows) { int n = 0; foreach (ChapterRow r in rows) if (r.Done) n++; return n; }
        public static string ProgressText(ChapterRow r) => r.Title + " - " + r.Count + "/" + r.Total;
    }

    /// <summary>
    /// CR-113: the CHAPTER PROGRESS panel on the left of the Empire Home: the chapter name, ONE highlighted next objective with its count, a GO button, a collapsed history of completed rows, and (only when a campaign result is waiting)
    /// the collect button with its "no additional reward" line. It grants nothing. The highlight pulses; Reduced Motion shows a steady glow. Built from the existing UI kit (the bronze frame), min text 22 px, one text per rect.
    /// </summary>
    public sealed class EmpireChapterPanel : MonoBehaviour
    {
        public System.Func<bool> PendingResult;          // true when a campaign result is waiting to be collected (no such state exists in the profile today: null = never)
        public System.Action OpenResult;                 // opens the existing result / claim surface
        public System.Action<ChapterGo> OnGo;
        private Text _title, _chapterName, _objective, _history, _goLabel, _collectLabel, _collectNote;
        private Image _glow; private GameObject _collectRoot, _noteGo, _historyList;
        private QuestChainPanel _questChain;
        private readonly List<Text> _historyRows = new List<Text>();
        private bool _expanded; private ChapterRow _current;

        private static Text MakeText(Transform parent, string name, Font font, int size, Rect rect, TextAnchor anchor, Color c, bool bestFit = false, int minSize = 22)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f); r.sizeDelta = rect.size; r.anchoredPosition = new Vector2(rect.x, -rect.y);
            Text t = go.GetComponent<Text>(); t.font = font; t.fontSize = size; t.fontStyle = FontStyle.Bold; t.alignment = anchor; t.color = c; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            if (bestFit) { t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Min(minSize, size); t.resizeTextMaxSize = size; }
            var ol = go.AddComponent<Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.9f); ol.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        private static GameObject MakeButton(Transform parent, string name, Font font, Rect rect, string label, UnityEngine.Events.UnityAction onClick, out Text text)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f); r.sizeDelta = rect.size; r.anchoredPosition = new Vector2(rect.x, -rect.y);
            Image bg = go.GetComponent<Image>(); HomeArtBoundLayout.ApplyBronzeFrame(bg); bg.raycastTarget = true;
            Button b = go.GetComponent<Button>(); b.targetGraphic = bg; b.transition = Selectable.Transition.None; b.onClick.AddListener(onClick);
            text = MakeText(go.transform, "Label", font, 26, new Rect(8f, 0f, rect.width - 16f, rect.height), TextAnchor.MiddleCenter, new Color(0.98f, 0.92f, 0.7f), true);
            ((RectTransform)text.transform).anchorMin = Vector2.zero; ((RectTransform)text.transform).anchorMax = Vector2.one; ((RectTransform)text.transform).offsetMin = new Vector2(8f, 0f); ((RectTransform)text.transform).offsetMax = new Vector2(-8f, 0f);
            text.text = label;
            return go;
        }

        /// <summary>Builds the panel under <paramref name="canvas"/> at the left of the Empire (right of the rail, x 196-526).</summary>
        public static EmpireChapterPanel Build(Transform canvas, Font font)
        {
            var root = new GameObject("ChapterPanel", typeof(RectTransform), typeof(Image));
            root.transform.SetParent(canvas, false);
            var rt = (RectTransform)root.transform; rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f); rt.sizeDelta = new Vector2(540f, 64f); rt.anchoredPosition = new Vector2(24f, -984f);      // CR-167: lower-left clear terrain: it covered the Castle at y 215-510
            Image bg = root.GetComponent<Image>(); bg.raycastTarget = false;
            bg.color = new Color(0f, 0f, 0f, 0f);      // CR-383: a text line with a thin underline: no box behind it
            var underline = new GameObject("Underline", typeof(RectTransform), typeof(Image)); underline.transform.SetParent(root.transform, false);
            var ur = (RectTransform)underline.transform; ur.anchorMin = new Vector2(0f, 0f); ur.anchorMax = new Vector2(1f, 0f); ur.pivot = new Vector2(0.5f, 0f); ur.sizeDelta = new Vector2(-28f, 2f); ur.anchoredPosition = new Vector2(0f, 4f);
            Image uim = underline.GetComponent<Image>(); uim.color = new Color(0.95f, 0.8f, 0.4f, 0.85f); uim.raycastTarget = false;
            var p = root.AddComponent<EmpireChapterPanel>();
            Color gold = new Color(0.95f, 0.8f, 0.4f), cream = new Color(0.95f, 0.9f, 0.79f);
            p._title = MakeText(root.transform, "Title", font, 24, new Rect(14f, 8f, 302f, 34f), TextAnchor.MiddleLeft, gold, true); p._title.text = EmpireChapterModel.Title; p._title.gameObject.SetActive(false);
            p._chapterName = MakeText(root.transform, "Chapter", font, 22, new Rect(58f, 92f, 214f, 28f), TextAnchor.MiddleCenter, cream, true); p._chapterName.gameObject.SetActive(false);
            var glow = new GameObject("ObjectiveGlow", typeof(RectTransform), typeof(Image)); glow.transform.SetParent(root.transform, false);
            var gr = (RectTransform)glow.transform; gr.anchorMin = gr.anchorMax = new Vector2(0f, 1f); gr.pivot = new Vector2(0f, 1f); gr.sizeDelta = new Vector2(152f, 60f); gr.anchoredPosition = new Vector2(378f, -2f);
            p._glow = glow.GetComponent<Image>(); p._glow.color = new Color(1f, 0.82f, 0.38f, 0f); p._glow.raycastTarget = false; glow.SetActive(false);      // CR-383: no glow plate
            p._objective = MakeText(root.transform, "Objective", font, 24, new Rect(18f, 0f, 352f, 64f), TextAnchor.MiddleLeft, Color.white, true, 20);
            // GO: a flat yellow button (the primary), not a bronze frame
            var goBtn = new GameObject("GoButton", typeof(RectTransform), typeof(Image), typeof(Button)); goBtn.transform.SetParent(root.transform, false);
            var gbr = (RectTransform)goBtn.transform; gbr.anchorMin = gbr.anchorMax = new Vector2(0f, 1f); gbr.pivot = new Vector2(0f, 1f); gbr.sizeDelta = new Vector2(140f, 48f); gbr.anchoredPosition = new Vector2(384f, -8f);
            Image gbi = goBtn.GetComponent<Image>(); gbi.color = new Color(1f, 1f, 1f, 0.004f); gbi.raycastTarget = true;      // CR-383: GO is text, not a yellow plate
            Button gb = goBtn.GetComponent<Button>(); gb.targetGraphic = gbi; gb.transition = Selectable.Transition.None; gb.onClick.AddListener(p.HandleGo);
            p._goLabel = MakeText(goBtn.transform, "Label", font, 30, new Rect(4f, 0f, 132f, 48f), TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.3f), true);
            var gol = p._goLabel.GetComponent<Outline>(); if (gol != null) gol.effectColor = new Color(0f, 0f, 0f, 0.95f);      // CR-383: the outline stays, it is the text shadow
            p._collectRoot = MakeButton(root.transform, "CollectButton", font, new Rect(0f, -62f, 540f, 54f), EmpireChapterModel.CollectLabelCampaign, p.HandleCollect, out p._collectLabel);
            p._collectNote = MakeText(root.transform, "NoExtraReward", font, 22, new Rect(50f, -100f, 230f, 32f), TextAnchor.UpperLeft, new Color(0.8f, 0.78f, 0.7f), true); p._collectNote.text = EmpireChapterModel.NoExtraReward; p._collectNote.gameObject.SetActive(false);
            p._noteGo = p._collectNote.gameObject;
            var histBtn = new GameObject("HistoryToggle", typeof(RectTransform), typeof(Image), typeof(Button));
            histBtn.transform.SetParent(root.transform, false);
            var hr = (RectTransform)histBtn.transform; hr.anchorMin = hr.anchorMax = new Vector2(0f, 1f); hr.pivot = new Vector2(0f, 1f); hr.sizeDelta = new Vector2(230f, 44f); hr.anchoredPosition = new Vector2(50f, -246f);
            Image hi = histBtn.GetComponent<Image>(); hi.color = new Color(1f, 1f, 1f, 0.004f); hi.raycastTarget = true;
            histBtn.GetComponent<Button>().onClick.AddListener(() => { p._expanded = !p._expanded; p.Layout(); });
            p._history = MakeText(histBtn.transform, "History", font, 22, new Rect(12f, 0f, 206f, 44f), TextAnchor.MiddleLeft, new Color(0.75f, 0.72f, 0.65f), true, 14);
            histBtn.SetActive(false);      // the chapter history is no longer on the Home pill
            p._historyList = new GameObject("HistoryList", typeof(RectTransform)); p._historyList.transform.SetParent(root.transform, false);
            p._questChain = QuestChainPanel.Build(root.transform, font);
            p._questChain.OnGo = p.HandleQuestGo;
            p._chapterName.gameObject.SetActive(false);
            p._objective.gameObject.SetActive(false);
            goBtn.SetActive(false);
            p._collectRoot.SetActive(false);
            p._historyList.SetActive(false);
            rt.sizeDelta = new Vector2(760f, 310f); rt.anchoredPosition = new Vector2(24f, -738f);
            return p;
        }

        private void HandleGo() { if (_current != null) OnGo?.Invoke(_current.Go); }
        private void HandleQuestGo(string destination)
        {
            string route = destination ?? string.Empty;
            string[] candidates;
            switch (route)
            {
                case "Campaign": candidates = new[] { "Pillar_0_STORY", "Btn_Campaign", "Btn_Story" }; break;
                case "DeckBuilder": candidates = new[] { "Btn_DeckBuilder", "Btn_Deck", "Pillar_1_CARDS", "Pillar_1_DECK" }; break;
                case "Shop": candidates = new[] { "Btn_Shop", "Pillar_2_SHOP" }; break;
                case "DailyLogin": candidates = new[] { "Btn_DailyLogin", "Btn_Quests", "Pillar_2_QUESTS" }; break;
                case "Empire": candidates = new[] { "Pillar_1_EMPIRE", "Btn_Empire" }; break;
                default: candidates = new[] { route }; break;
            }
            for (int i = 0; i < candidates.Length; i++)
            {
                if (EmpireHomeRoutes.Exists(candidates[i]))
                {
                    EmpireHomeRoutes.Invoke(candidates[i]);
                    return;
                }
            }
        }
        private void HandleCollect() { OpenResult?.Invoke(); }

        private PlayerProfile _lastProfile; private List<CampaignStageData> _chapterStages;
        private List<ChapterRow> _rows;

        /// <summary>Recomputes everything from the profile (cheap): called once a second by the Empire.</summary>
        public void Refresh(PlayerProfile profile, List<CampaignStageData> chapter, int chapterNumber = 1)
        {
            _lastProfile = profile; _chapterStages = chapter;
            _rows = EmpireChapterModel.BuildFor(profile, chapter, chapterNumber);
            _current = EmpireChapterModel.Current(_rows);
            if (_questChain != null) _questChain.Refresh(profile);
            string name = CampaignMapPresenter.GetChapterTitleForTests(chapterNumber);
            int colon = name.IndexOf(':'); _chapterName.text = colon >= 0 ? name.Substring(colon + 1).Trim() : name;
            _objective.text = _current != null ? EmpireChapterModel.ProgressText(_current) : string.Empty;
            bool allDone = _current != null && _current.Done;
            _goLabel.text = allDone ? EmpireChapterModel.StepDoneLabel : "GO";
            Layout();
        }

        private void Layout()
        {
            if (_rows == null) return;
            if (_questChain != null)
            {
                ((RectTransform)transform).sizeDelta = new Vector2(760f, 310f);
                ((RectTransform)transform).anchoredPosition = new Vector2(24f, -738f);
                return;
            }
            bool pending = PendingResult != null && PendingResult();
            _collectRoot.SetActive(pending); _noteGo.SetActive(false);
            _history.transform.parent.gameObject.SetActive(false);
            ((RectTransform)transform).sizeDelta = new Vector2(540f, 64f);
        }

        private void Update()
        {
            if (_glow == null) return;
            float a = MotionPolicy.ReduceMotion ? 0.35f : 0.28f + 0.2f * Mathf.Sin(Time.unscaledTime * 3f);       // Reduced Motion: a steady glow
            _glow.color = new Color(1f, 0.82f, 0.38f, a);
        }
    }
}

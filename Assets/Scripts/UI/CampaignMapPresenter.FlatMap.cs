using System.Collections.Generic;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-363 (Clean v2): the Campaign map shows EVERY stage of the chapter as a node labelled with its real id (10-1, 10-2 ...), on a zig-zag path that scrolls sideways when the chapter is longer than the screen.
    /// Tapping a node opens ONE popup over the dimmed map (stage id and name, enemy, rewards, best stars, a big PLAY); there is no side list. States: cleared (green ring), available (gold ring, pulsing), locked (grey).
    /// Launching still goes through PressLaunchFromPanel / AttemptLaunch / TryLaunchCampaignStage, so unlocks, Gate, deck, Stamina and story rules are unchanged.</summary>
    public partial class CampaignMapPresenter
    {
        public const bool FlatStageMap = true;
        public const string StagePopupName = "StagePopup";
        private GameObject _stagePopup;
        private readonly Dictionary<string, Button> _flatNodes = new Dictionary<string, Button>();
        public GameObject StagePopupForTests => _stagePopup;
        public Button FlatNodeForTests(string stageId) => _flatNodes.TryGetValue(stageId, out Button b) ? b : null;
        public void OpenStagePopupForTests(string stageId) { foreach (var kv in _flatStages) if (kv.Key == stageId) { ShowStagePopup(kv.Value); return; } }
        private readonly Dictionary<string, CampaignStageData> _flatStages = new Dictionary<string, CampaignStageData>();

        private static readonly Color RingCleared = new Color(0.35f, 0.85f, 0.5f), RingAvailable = new Color(1f, 0.82f, 0.3f), RingLocked = new Color(0.45f, 0.47f, 0.52f);

        private void BuildFlatStageMap(int chapter, List<CampaignStageData> stages)
        {
            PlayerProfile profile = SaveSystem.CurrentProfile;
            _bigGroups = CampaignBigStages.Group(stages);      // kept consistent for the older lookups
            _selectedBigStage = -1; _selectedSubStageId = null;
            _flatNodes.Clear(); _flatStages.Clear();
            Transform host = chapterViewObj.transform;
            Font font = HomeArtBoundLayout.CinzelBold();

            // chapter title as text on the art, with a shadow (no bar), and the chapter arrows as small round buttons
            string full = GetChapterTitle(chapter);
            // CR-374: the flat map owns the chapter heading: the header's own centred title and hint are hidden (they printed over this title and the Back button), and the hint moves under the title, clear of Back (x 232)
            if (mapCanvasObj != null)
                foreach (Text ht in mapCanvasObj.GetComponentsInChildren<Text>(true))
                {
                    if (ht.name != "TitleText" && ht.name != "ProgressHint") continue;
                    ht.gameObject.SetActive(false);
                }
            var titlePlate = new GameObject("ChapterTitlePlate", typeof(RectTransform), typeof(Image)); titlePlate.transform.SetParent(host, false);      // CC13 2026-11-08 (owner 6): the heading sat directly on the map art; a dark plate (alpha 0.75) behind it
            SetScreenRectFromTopLeftPixels(titlePlate.GetComponent<RectTransform>(), 216f, 14f, 1136f, 104f); Image tpi = titlePlate.GetComponent<Image>(); Sprite titleKit = Resources.Load<Sprite>("UI/Battle3DV1/pieces/Plate_Name_Player_Blue"); tpi.sprite = titleKit; tpi.preserveAspect = false; tpi.color = titleKit != null ? Color.white : new Color(0.03f, 0.04f, 0.07f, 0.75f); tpi.raycastTarget = false;      // P2649: the kit name plate (it was a flat black bar)
            Text title = FlatText(host, "ChapterTitle", full, new Rect(300f, 26f, 760f, 60f), 44, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.7f), font);
            title.resizeTextForBestFit = true; title.resizeTextMinSize = 28; title.resizeTextMaxSize = 44; title.rectTransform.anchoredPosition = new Vector2(300f, -39f);
            BuildFlatChapterArrows(host, chapter, profile);

            // the scrolling path of nodes
            int n = stages.Count;
            const float Left = 150f, Mid = 540f;
            float Pitch = n > 12 ? 128f : Mathf.Min(210f, (1920f - 2f * Left) / Mathf.Max(1, n - 1));      // P2658: a 30-stage chapter keeps a 128 px pitch (112 px plates + a 16 px gap) and scrolls; at 56 px the plates 3-2/3-3, 3-4/3-5, 3-12/3-13 and 3-24/3-25 overlapped and covered each other's stars
      // R4: nine stages fit the 1920 view (1-9 was clipped at the right edge with its connector running off)
            float contentW = Mathf.Max(1920f, Left * 2f + (n - 1) * Pitch);
            var scrollGo = new GameObject("StageScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(host, false);
            SetScreenRectFromTopLeftPixels(scrollGo.GetComponent<RectTransform>(), 0f, 140f, 1920f, 940f);
            Image sImg = scrollGo.GetComponent<Image>(); sImg.color = new Color(0f, 0f, 0f, 0f); sImg.raycastTarget = true;
            var content = new GameObject("Content", typeof(RectTransform)); content.transform.SetParent(scrollGo.transform, false);
            var cr = (RectTransform)content.transform; cr.anchorMin = new Vector2(0f, 0f); cr.anchorMax = new Vector2(0f, 1f); cr.pivot = new Vector2(0f, 0.5f); cr.sizeDelta = new Vector2(contentW, 0f); cr.anchoredPosition = Vector2.zero;
            ScrollRect sr = scrollGo.GetComponent<ScrollRect>(); sr.content = cr; sr.horizontal = true; sr.vertical = false; sr.movementType = ScrollRect.MovementType.Elastic; sr.scrollSensitivity = 40f;

            var centres = new List<Vector2>(n);
            for (int i = 0; i < n; i++) centres.Add(new Vector2(Left + i * Pitch, (i % 2 == 0 ? -70f : 70f) + Mathf.Sin(i * 0.9f) * 40f));      // local to the content, y up from the middle
            for (int i = 0; i + 1 < n; i++)      // the path: bright up to the first open stage, dim after it
            {
                bool bright = IsFlatCleared(profile, stages[i]);
                FlatLine(content.transform, "Path_" + i, centres[i], centres[i + 1], bright ? new Color(1f, 0.85f, 0.4f, 0.95f) : new Color(1f, 1f, 1f, 0.28f));
            }
            int firstOpen = -1;
            for (int i = 0; i < n; i++)
            {
                CampaignStageData st = stages[i];
                bool cleared = IsFlatCleared(profile, st), open = IsFlatUnlocked(profile, st);
                if (open && !cleared && firstOpen < 0) firstOpen = i;
                _flatStages[st.stageId] = st;
                bool lowerPrev = i > 0 && centres[i - 1].y < centres[i].y, lowerNext = i + 1 < n && centres[i + 1].y < centres[i].y;
                bool starsAbove = (i == 0 || lowerPrev) && (i + 1 >= n || lowerNext) && !(i == 0 && i + 1 >= n);      // P2649: the stars sit on the side of the node with no connector (both neighbours lower: above)
                float starsShiftX = 0f; PlaceFlatStars(centres, i, ref starsAbove, ref starsShiftX);      // HOMEFIX2: the star row never sits on a connector
                BuildFlatNode(content.transform, st, centres[i], cleared, open, font, starsAbove, starsShiftX);
            }
            // CR-364: a newly unlocked stage: the path to it draws in and its node pops (every time the map opens with a cleared stage before the first open one)
            if (firstOpen > 0 && Application.isPlaying && !MotionPolicy.ReduceMotion)
            {
                Transform seg = content.transform.Find("Path_" + (firstOpen - 1)); if (seg != null) seg.gameObject.AddComponent<GrowX>();
                Button next = _flatNodes[stages[firstOpen].stageId]; if (next != null) next.gameObject.AddComponent<PopIn>();
            }
            // start with the first open stage in view
            if (firstOpen > 0 && contentW > 1920f) sr.horizontalNormalizedPosition = Mathf.Clamp01((Left + firstOpen * Pitch - 960f) / (contentW - 1920f));

            // the opener / return target: the stage popup of the requested stage
            string openId = !string.IsNullOrEmpty(initialCampaignStageId) ? initialCampaignStageId : ReturnStageId;
            ReturnStageId = null;
            if (!string.IsNullOrEmpty(openId) && _flatStages.TryGetValue(openId, out CampaignStageData requested)) ShowStagePopup(requested);
        }

        /// <summary>HOMEFIX2: pure. Picks the side (above / below) and a horizontal shift for node <paramref name="i"/>'s star row so the row rectangle does not touch either adjacent connector segment (content space, y up). Starts from the preferred side with no shift.</summary>
        internal static void PlaceFlatStars(List<Vector2> centres, int i, ref bool above, ref float shiftX)
        {
            const float nodeHalf = 62f, rowW = 104f, rowH = 32f, pad = 8f;
            bool preferred = above; float[] shifts = { 0f, -44f, 44f, -88f, 88f };
            for (int side = 0; side < 2; side++)
            {
                bool a = side == 0 ? preferred : !preferred;
                foreach (float dx in shifts)
                {
                    float cy = centres[i].y + (a ? nodeHalf + 2f + rowH * 0.5f : -(nodeHalf + 2f + rowH * 0.5f));
                    Rect r = new Rect(centres[i].x + dx - rowW * 0.5f - pad, cy - rowH * 0.5f - pad, rowW + 2f * pad, rowH + 2f * pad);
                    bool hit = false;
                    for (int nb = -1; nb <= 1 && !hit; nb += 2)
                    {
                        int j = i + nb; if (j < 0 || j >= centres.Count) continue;
                        Vector2 p0 = centres[i], p1 = centres[j]; float len = Vector2.Distance(p0, p1);
                        for (float d = 0f; d <= len; d += 4f) if (r.Contains(Vector2.Lerp(p0, p1, d / Mathf.Max(1f, len)))) { hit = true; break; }
                    }
                    if (!hit) { above = a; shiftX = dx; return; }
                }
            }
            above = preferred; shiftX = 0f;
        }

        private static bool IsFlatCleared(PlayerProfile p, CampaignStageData s) => CampaignBigStages.IsStageCleared(p, s);
        private static bool IsFlatUnlocked(PlayerProfile p, CampaignStageData s) => p != null && p.unlockedStageIds != null && p.unlockedStageIds.Contains(s.stageId);

        private void BuildFlatNode(Transform content, CampaignStageData st, Vector2 c, bool cleared, bool open, Font font, bool starsAbove = false, float starsShiftX = 0f)
        {
            const float D = 112f;
            Color ring = cleared ? RingCleared : open ? RingAvailable : RingLocked;
            var go = new GameObject("Stage_" + st.stageId, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(content, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(D + 12f, D + 12f); rt.anchoredPosition = c;
            Image ringImg = go.GetComponent<Image>();
            string nodePiece = cleared ? "Node_Cleared" : open ? "Node_Current" : "Node_Locked";
            ringImg.sprite = Resources.Load<Sprite>("UI/Campaign3DV1/pieces/" + nodePiece);
            ringImg.color = ringImg.sprite != null ? Color.white : ring;
            ringImg.raycastTarget = true; ringImg.preserveAspect = true;
            var inner = new GameObject("Face", typeof(RectTransform), typeof(Image)); inner.transform.SetParent(go.transform, false);
            var ir = (RectTransform)inner.transform; ir.anchorMin = ir.anchorMax = new Vector2(0.5f, 0.5f); ir.sizeDelta = new Vector2(D, D);
            Image fi = inner.GetComponent<Image>();
            fi.sprite = Resources.Load<Sprite>("UI/Campaign3DV1/pieces/" + (cleared ? "Pedestal_Stage_Cleared" : open ? "Pedestal_Stage_Active" : "Pedestal_Stage_Locked"));
            fi.color = fi.sprite != null ? Color.white : (cleared ? new Color(0.08f, 0.25f, 0.16f, 0.96f) : open ? new Color(0.14f, 0.12f, 0.06f, 0.96f) : new Color(0.08f, 0.09f, 0.12f, 0.9f));
            fi.raycastTarget = false; fi.preserveAspect = true;
            var idPlate = new GameObject("IdPlate", typeof(RectTransform), typeof(Image)); idPlate.transform.SetParent(go.transform, false);      // CC13 2026-11-08 (owner 6): dark plate (alpha 0.75) behind the node number so it reads on any pedestal
            var ipr = (RectTransform)idPlate.transform; ipr.anchorMin = ipr.anchorMax = new Vector2(0.5f, 0.5f); ipr.sizeDelta = new Vector2(78f, 38f); Image ipi = idPlate.GetComponent<Image>(); ipi.color = new Color(0.03f, 0.04f, 0.07f, 0.75f); ipi.raycastTarget = false;
            Text id = FlatText(go.transform, "Id", st.stageId, new Rect(0f, 0f, D + 12f, D + 12f), 30, TextAnchor.MiddleCenter, Color.white, font);
            id.rectTransform.anchorMin = Vector2.zero; id.rectTransform.anchorMax = Vector2.one; id.rectTransform.offsetMin = id.rectTransform.offsetMax = Vector2.zero; id.resizeTextForBestFit = true; id.resizeTextMinSize = 22; id.resizeTextMaxSize = 30; id.horizontalOverflow = HorizontalWrapMode.Overflow;
            if (cleared)      // best stars under the node
            {
                int stars = StageStarsStore.DisplayBest(st.stageId, cleared);      // CR-519: a cleared stage shows at least one star
                Sprite on = Resources.Load<Sprite>("UI/Campaign3DV1/pieces/Stars_Filled_1"), off = Resources.Load<Sprite>("UI/Campaign3DV1/pieces/Stars_Empty_1");
                for (int i = 0; i < 3; i++)
                {
                    var sg = new GameObject("Star_" + i, typeof(RectTransform), typeof(Image)); sg.transform.SetParent(go.transform, false);
                    var sr2 = (RectTransform)sg.transform; sr2.anchorMin = sr2.anchorMax = new Vector2(0.5f, starsAbove ? 1f : 0f); sr2.pivot = new Vector2(0.5f, starsAbove ? 0f : 1f); sr2.sizeDelta = new Vector2(32f, 32f); sr2.anchoredPosition = new Vector2((i - 1) * 34f + starsShiftX, starsAbove ? 2f : -2f);
                    Image si = sg.GetComponent<Image>(); si.sprite = i < stars ? on : off; si.raycastTarget = false; si.preserveAspect = true; si.enabled = si.sprite != null;
                }
            }
            if (open && !cleared) go.AddComponent<SpotPulse>();
            Button b = go.GetComponent<Button>(); b.targetGraphic = ringImg; b.transition = Selectable.Transition.None;
            CampaignStageData captured = st; b.onClick.AddListener(() => ShowStagePopup(captured));
            _flatNodes[st.stageId] = b;
        }

        private void BuildFlatChapterArrows(Transform host, int chapter, PlayerProfile profile)
        {
            int highest = Mathf.Max(1, ResolveDisplayChapterForTests(profile));
            for (int dir = -1; dir <= 1; dir += 2)
            {
                int target = chapter + dir; if (target < 1 || target > highest) continue;
                var go = new GameObject(dir < 0 ? "Btn_ChapterPrev" : "Btn_ChapterNext", typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(host, false);
                SetScreenRectFromTopLeftPixels(go.GetComponent<RectTransform>(), dir < 0 ? 1280f : 1352f, 40f, dir < 0 ? 1336f : 1408f, 96f);      // P2658: a 56 px square framed button (the art sprite drew as a 14 px sliver)
                Image im = go.GetComponent<Image>(); im.sprite = null; im.color = new Color(0.07f, 0.10f, 0.20f, 0.92f); im.raycastTarget = true; Outline arrowFrame = go.AddComponent<Outline>(); arrowFrame.effectColor = new Color(0.86f, 0.70f, 0.34f, 1f); arrowFrame.effectDistance = new Vector2(3f, -3f);
                Button bt = go.GetComponent<Button>(); bt.targetGraphic = im; bt.transition = Selectable.Transition.None;
                // P2660: the chevron is two rotated bar Images (no Text: three font attempts drew nothing)
                for (int arm = 0; arm < 2; arm++)
                {
                    var bar = new GameObject("Chevron_" + arm, typeof(RectTransform), typeof(Image)); bar.transform.SetParent(go.transform, false);
                    Image bi = bar.GetComponent<Image>(); bi.color = new Color(1f, 0.93f, 0.7f, 1f); bi.raycastTarget = false;
                    RectTransform br = (RectTransform)bar.transform; br.anchorMin = br.anchorMax = br.pivot = new Vector2(0.5f, 0.5f); br.sizeDelta = new Vector2(26f, 7f);
                    float up = arm == 0 ? 1f : -1f;
                    br.anchoredPosition = new Vector2(dir < 0 ? -1f : 1f, 7f * up); br.localRotation = Quaternion.Euler(0f, 0f, (dir < 0 ? 1f : -1f) * up * 45f);
                }
                int cap = target; bt.onClick.AddListener(() => OpenChapterView(cap));
            }
        }

        // ---------------------------------------------------------------- the popup

        public void CloseStagePopup() { if (chapterViewObj != null) { Transform ns = chapterViewObj.transform.Find("StageScroll"); if (ns != null) ns.gameObject.SetActive(true); } if (_stagePopup != null) { _stagePopup.SetActive(false); SafeDestroy(_stagePopup); _stagePopup = null; } }

        private void ShowStagePopup(CampaignStageData st)
        {
            CloseStagePopup();
            if (chapterViewObj == null) return;
            PlayerProfile profile = SaveSystem.CurrentProfile;
            bool cleared = IsFlatCleared(profile, st), open = IsFlatUnlocked(profile, st);
            Font font = HomeArtBoundLayout.CinzelBold();
            Transform host = chapterViewObj.transform;
            _stagePopup = new GameObject(StagePopupName, typeof(RectTransform), typeof(Image));
            _stagePopup.transform.SetParent(host, false);
            SetScreenRectFromTopLeftPixels(_stagePopup.GetComponent<RectTransform>(), 0f, 0f, 1920f, 1080f);
            Image dim = _stagePopup.GetComponent<Image>(); dim.color = new Color(0f, 0f, 0f, 0.6f); dim.raycastTarget = true;      // CC13 2026-11-08 (owner 5): the map behind shows at 40%
            Transform nodeScroll = host.Find("StageScroll"); if (nodeScroll != null) nodeScroll.gameObject.SetActive(false);      // the node cards (1-1..1-9) hide while the modal is open; CloseStagePopup shows them again
            Button dimBtn = _stagePopup.AddComponent<Button>(); dimBtn.targetGraphic = dim; dimBtn.transition = Selectable.Transition.None; dimBtn.onClick.AddListener(CloseStagePopup);

            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image), typeof(Button)); panel.transform.SetParent(_stagePopup.transform, false);
            SetScreenRectFromTopLeftPixels(panel.GetComponent<RectTransform>(), 460f, 215f, 1460f, 865f);
            Image pi = panel.GetComponent<Image>();
            // UX75 floating stage card: the Campaign3DV1 parchment card (banner, title plate, footer plate), 1000 x 650 = the sprite's own 938:610 aspect, so nothing is stretched.
            // Everything is placed in card pixels inside the sprite's measured windows (plate_text_fields: title plate x 221-780 / y 62-125, parchment x 149-849 / y 157-458, footer plate y 472-530).
            // CC13 2026-11-08 (owner 5/6): an OPAQUE dark modal. The FrontierHub3DV1 Frame_Modal (9-sliced so its corners keep their shape) over a 0.96-alpha dark backing, light Cinzel text on it. The parchment card was replaced: its ink text sat on a busy sprite and the popup read as see-through over the map.
            Sprite modalSrc = Resources.Load<Sprite>("UI/FrontierHub3DV1/pieces/Frame_Modal");
            if (modalSrc != null && modalSrc.texture != null) { Sprite ms = Sprite.Create(modalSrc.texture, modalSrc.rect, new Vector2(0.5f, 0.5f), modalSrc.pixelsPerUnit, 0, SpriteMeshType.FullRect, new Vector4(70f, 50f, 70f, 90f)); ms.name = modalSrc.name; pi.sprite = ms; pi.type = Image.Type.Sliced; pi.pixelsPerUnitMultiplier = 0.9f; pi.color = Color.white; }
            else { pi.sprite = null; pi.color = new Color(0.04f, 0.05f, 0.08f, 0.96f); }
            pi.raycastTarget = true;
            var backing = new GameObject("Backing", typeof(RectTransform), typeof(Image)); backing.transform.SetParent(panel.transform, false);
            var bkr = (RectTransform)backing.transform; bkr.anchorMin = Vector2.zero; bkr.anchorMax = Vector2.one; bkr.offsetMin = new Vector2(66f, 52f); bkr.offsetMax = new Vector2(-66f, -112f);
            Image bki = backing.GetComponent<Image>(); bki.color = new Color(0.04f, 0.05f, 0.08f, 0.96f); bki.raycastTarget = false;
            panel.GetComponent<Button>().transition = Selectable.Transition.None;      // a tap on the panel does not close it
            Transform p = panel.transform;
            Color ink = new Color(0.98f, 0.93f, 0.78f), inkSoft = new Color(0.9f, 0.9f, 0.93f);

            Text stageTitle = FlatText(p, "StageId", st.stageId + "   " + st.title, new Rect(150f, 128f, 700f, 56f), 34, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.7f), font, true);
            stageTitle.resizeTextForBestFit = true; stageTitle.resizeTextMinSize = 22; stageTitle.resizeTextMaxSize = 34;
            stageTitle.horizontalOverflow = HorizontalWrapMode.Wrap; stageTitle.verticalOverflow = VerticalWrapMode.Truncate;
            for (int i = 0; i < 3; i++)
            {
                var socket = new GameObject("StarSocket_" + i, typeof(RectTransform), typeof(Image)); socket.transform.SetParent(p, false);
                var sr = (RectTransform)socket.transform; sr.anchorMin = sr.anchorMax = new Vector2(0f, 1f); sr.pivot = new Vector2(0f, 1f); sr.sizeDelta = new Vector2(44f, 44f); sr.anchoredPosition = new Vector2(422f + i * 56f, -194f);
                Image si = socket.GetComponent<Image>(); bool earned = cleared && i < StageStarsStore.DisplayBest(st.stageId, cleared); si.sprite = Resources.Load<Sprite>("UI/Campaign3DV1/pieces/" + (earned ? "Stars_Filled_1" : "Stars_Empty_1")); si.preserveAspect = true; si.raycastTarget = false;
            }
            Text enemy = FlatText(p, "Enemy", StringTable.T("campaign.flatmap.enemy", "Enemy") + ": " + st.enemyName, new Rect(110f, 246f, 780f, 36f), 24, TextAnchor.MiddleCenter, ink, font, true, false);
            Text desc = FlatText(p, "Description", st.description ?? string.Empty, new Rect(110f, 286f, 780f, 84f), 22, TextAnchor.UpperCenter, inkSoft, font, false, false);
            desc.resizeTextForBestFit = true; desc.resizeTextMinSize = 22; desc.resizeTextMaxSize = 24; desc.horizontalOverflow = HorizontalWrapMode.Wrap; desc.verticalOverflow = VerticalWrapMode.Truncate;

            // rewards: one row, the label left and only the chips the stage really has (no empty slots)
            FlatText(p, "RewardsLabel", StringTable.T("campaign.flatmap.rewards", "Rewards"), new Rect(115f, 384f, 160f, 46f), 22, TextAnchor.MiddleLeft, ink, font, true, false);
            float x = 285f;
            void Chip(CurrencyKind kind, int amount)
            {
                if (amount <= 0) return;
                var chip = new GameObject("Reward_" + kind, typeof(RectTransform), typeof(Image)); chip.transform.SetParent(p, false);
                var cr = (RectTransform)chip.transform; cr.anchorMin = cr.anchorMax = new Vector2(0f, 1f); cr.pivot = new Vector2(0f, 1f); cr.sizeDelta = new Vector2(152f, 46f); cr.anchoredPosition = new Vector2(x, -384f);
                Image ci = chip.GetComponent<Image>(); ci.color = new Color(0.1f, 0.1f, 0.14f, 0.75f); ci.raycastTarget = false;
                Sprite icon = CurrencyIcons.Get(kind, 36f);
                if (icon != null) { var ig = new GameObject("Icon", typeof(RectTransform), typeof(Image)); ig.transform.SetParent(chip.transform, false); var ir = (RectTransform)ig.transform; ir.anchorMin = ir.anchorMax = new Vector2(0f, 0.5f); ir.pivot = new Vector2(0f, 0.5f); ir.sizeDelta = new Vector2(34f, 34f); ir.anchoredPosition = new Vector2(8f, 0f); Image ii = ig.GetComponent<Image>(); ii.sprite = icon; ii.preserveAspect = true; ii.raycastTarget = false; }
                FlatText(chip.transform, "Amount", amount.ToString("N0"), new Rect(46f, 0f, 100f, 46f), 22, TextAnchor.MiddleLeft, Color.white, font, true);
                x += 162f;
            }
            Chip(CurrencyKind.Gold, st.goldReward); Chip(CurrencyKind.Materials, st.materialsReward); Chip(CurrencyKind.Gems, st.gemReward);

            // best result
            string best = cleared ? StringTable.T("campaign.flatmap.best", "Best") + ": " + StageStarsStore.DisplayBest(st.stageId, cleared) + " / 3" : open ? string.Empty : StringTable.T("campaign.flatmap.locked", "Locked: clear the stage before it first");
            if (best.Length > 0) FlatText(p, "Best", best, new Rect(110f, 438f, 780f, 44f), 24, TextAnchor.MiddleCenter, cleared ? new Color(0.55f, 0.95f, 0.62f) : inkSoft, font, true, false);

            // PLAY on the card's footer plate, and close
            var play = new GameObject("Btn_Play", typeof(RectTransform), typeof(Image), typeof(Button)); play.transform.SetParent(p, false);
            var pr = (RectTransform)play.transform; pr.anchorMin = pr.anchorMax = new Vector2(0f, 1f); pr.pivot = new Vector2(0f, 1f); pr.sizeDelta = new Vector2(300f, 54f); pr.anchoredPosition = new Vector2(350f, -500f);
            Image pimg = play.GetComponent<Image>();
            pimg.sprite = Resources.Load<Sprite>(open ? "UI/Campaign3DV1/pieces/Button_Enter_Normal" : "UI/Campaign3DV1/pieces/Button_Enter_Disabled");
            pimg.type = Image.Type.Sliced; pimg.color = Color.white; pimg.raycastTarget = true;
            Button pb = play.GetComponent<Button>(); pb.targetGraphic = pimg; pb.transition = Selectable.Transition.None; pb.interactable = open;
            Text pt = FlatText(play.transform, "Label", StringTable.T("campaign.flatmap.play", "PLAY"), new Rect(0f, 0f, 380f, 96f), 28, TextAnchor.MiddleCenter, Color.white, font, true);
            pt.rectTransform.anchorMin = Vector2.zero; pt.rectTransform.anchorMax = Vector2.one; pt.rectTransform.offsetMin = pt.rectTransform.offsetMax = Vector2.zero;
            CampaignStageData captured = st;
            pb.onClick.AddListener(() => { CloseStagePopup(); PressLaunchFromPanel(captured); });

            var close = new GameObject("Btn_ClosePopup", typeof(RectTransform), typeof(Image), typeof(Button)); close.transform.SetParent(p, false);
            var xr = (RectTransform)close.transform; xr.anchorMin = xr.anchorMax = new Vector2(1f, 1f); xr.pivot = new Vector2(1f, 1f); xr.sizeDelta = new Vector2(56f, 56f); xr.anchoredPosition = new Vector2(-14f, -14f);
            Image xi = close.GetComponent<Image>(); xi.raycastTarget = true;
            Sprite closeArt = Resources.Load<Sprite>("UI/EmpireBuildingSheet3DV1/pieces/Close_Button");      // CR-518: the kit's own close button (it was a plain dark disc with an "x")
            if (closeArt != null) { xi.sprite = closeArt; xi.preserveAspect = true; xi.color = Color.white; } else { xi.sprite = ArcaneUiSprites.Disc(); xi.color = new Color(0.05f, 0.08f, 0.16f, 0.8f); }
            Button xb = close.GetComponent<Button>(); xb.targetGraphic = xi; xb.transition = Selectable.Transition.None; xb.onClick.AddListener(CloseStagePopup);
            if (closeArt == null)
            {
                Text xt = FlatText(close.transform, "X", "x", new Rect(0f, 0f, 56f, 56f), 28, TextAnchor.MiddleCenter, Color.white, null);
                xt.rectTransform.anchorMin = Vector2.zero; xt.rectTransform.anchorMax = Vector2.one; xt.rectTransform.offsetMin = xt.rectTransform.offsetMax = Vector2.zero;
            }
            UiMotionKit.AddPress(p);
            UiMotionKit.AddGlowToButtons(p);
            UiMotionKit.AddPopIn(panel);
        }

        // ---------------------------------------------------------------- small helpers

        private static Text FlatText(Transform parent, string name, string content, Rect r, int size, TextAnchor anchor, Color color, Font font, bool bestFit = false, bool shadow = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f); rt.sizeDelta = r.size; rt.anchoredPosition = new Vector2(r.x, -r.y);
            Text t = go.GetComponent<Text>(); t.font = font != null ? font : MyriadOfDragons.UI.BodyFont.Regular(); t.fontSize = size; t.fontStyle = FontStyle.Bold; t.alignment = anchor; t.color = color; t.text = content; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            if (bestFit) { t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Min(24, size); t.resizeTextMaxSize = size; }
            if (shadow) { var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.9f); sh.effectDistance = new Vector2(2f, -2f); }
            return t;
        }

        private static void FlatLine(Transform parent, string name, Vector2 a, Vector2 b, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; Vector2 d = b - a;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f); rt.pivot = new Vector2(0f, 0.5f); rt.sizeDelta = new Vector2(d.magnitude, 8f); rt.anchoredPosition = a;
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            Image im = go.GetComponent<Image>(); im.color = color; im.raycastTarget = false;
        }
    }
}

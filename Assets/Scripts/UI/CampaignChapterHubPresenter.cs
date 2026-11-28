using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using MyriadOfDragons.Save;
using MyriadOfDragons.Story;

namespace MyriadOfDragons.UI
{
    /// <summary>Chapter chooser shown before the existing two-level Campaign map.</summary>
    public sealed class CampaignChapterHubPresenter : MonoBehaviour
    {
        private const float CardW = 520f, CardH = 620f, CardGap = 72f, CardY = 190f;
        private const string Kit = "UI/Campaign3DV1/pieces/";
        private GameObject _root;
        private Action<int> _openChapter;
        private Action _back;

        public void Initialize(PlayerProfile profile, Action<int> openChapter, Action back)
        {
            _openChapter = openChapter; _back = back;
            Canvas canvas = UISharedFoundation.CreateScreenCanvas("CampaignChapterHubCanvas", new Vector2(1920, 1080));
            _root = canvas.gameObject; _root.transform.SetParent(transform, false);
            CinzelScreenSkin.Attach(_root);
            // the campaign map's own backdrop, dimmed 55% (a flat black screen before)
            GameObject bgObj = new GameObject("Backdrop", typeof(RectTransform), typeof(Image)); bgObj.transform.SetParent(_root.transform, false);
            UISharedFoundation.StretchFull(bgObj.GetComponent<RectTransform>());
            Image bgImg = bgObj.GetComponent<Image>(); CampaignMapUiLibrary.ApplyPathBackdrop(bgImg, new Color(0.04f, 0.045f, 0.06f, 1f));
            if (bgImg.sprite != null) bgImg.color = new Color(0.45f, 0.45f, 0.45f, 1f);
            bgObj.transform.SetAsFirstSibling();
            UiBackButton.Create(_root.transform, () => _back?.Invoke());

            GameObject headPlate = new GameObject("HeaderPlate", typeof(RectTransform), typeof(Image)); headPlate.transform.SetParent(_root.transform, false);      // CC13 2026-11-08 (owner 6): the heading sat straight on the busy backdrop; one dark plate (alpha 0.75) behind it
            Place(headPlate.GetComponent<RectTransform>(), 560, 26, 800, 124); Image hpi = headPlate.GetComponent<Image>(); hpi.color = new Color(0.03f, 0.04f, 0.07f, 0.75f); hpi.raycastTarget = false;
            Text title = UISharedFoundation.CreateText(_root.transform, "Title", StringTable.T("campaign.chapter_select", "CHAPTERS"), UITextRole.Title, TextAnchor.MiddleCenter, Color.white, true, new Vector2(900, 70));
            Place(title.rectTransform, 510, 38, 900, 70); title.fontSize = 38;
            Text subtitle = UISharedFoundation.CreateText(_root.transform, "Subtitle", StringTable.T("campaign.choose_chapter", "Choose a chapter"), UITextRole.Body, TextAnchor.MiddleCenter, UIFrozenTokens.ColorTextPrimary, false, new Vector2(900, 36));
            Place(subtitle.rectTransform, 510, 104, 900, 36); subtitle.fontSize = 22; subtitle.font = HomeArtBoundLayout.CinzelRegular();

            IReadOnlyList<CampaignStageData> stages = CampaignMapPresenter.GetAllStagesForTests();
            int currentChapter = 1;
            if (profile != null && profile.claimedStageRewardIds != null)
                for (int i = 0; i < stages.Count; i++) if (!profile.claimedStageRewardIds.Contains(stages[i].stageId) && CampaignMapPresenter.TryParseStageChapter(stages[i].stageId, out currentChapter)) break;
            int maxChapter = Mathf.Max(1, MyriadOfDragons.Metagame.ReleaseFlags.MaxCampaignChapter);
            List<int> shown = new List<int>();
            for (int chapter = 1; chapter <= maxChapter; chapter++)
                for (int i = 0; i < stages.Count; i++) if (CampaignMapPresenter.TryParseStageChapter(stages[i].stageId, out int c) && c == chapter) { shown.Add(chapter); break; }
            // CR-494 (P494): 1792 = the safe width (64..1856), the cards no longer cross the boundary (1840 let the row reach x 38..1882). Up to three chapters: the cards are scaled up (about 1.13-1.2x) to fill the screen and the row is centred vertically; more chapters scroll at 1x
            float sc = 1f, gap = CardGap;
            if (shown.Count <= 3) { gap = 40f; sc = Mathf.Min(1.2f, (1792f - Mathf.Max(0, shown.Count - 1) * gap) / (Mathf.Max(1, shown.Count) * CardW)); }
            float totalW = shown.Count * CardW * sc + Mathf.Max(0, shown.Count - 1) * gap;
            Transform host = _root.transform; float startX = (1920f - totalW) * 0.5f; bool scrolling = shown.Count > 3 && totalW > 1728f;
            if (scrolling)
            {
                GameObject scroll = new GameObject("ChapterScroll", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D)); scroll.transform.SetParent(_root.transform, false); Place(scroll.GetComponent<RectTransform>(), 96, CardY - 10, 1728, CardH + 20);
                GameObject content = new GameObject("Content", typeof(RectTransform)); content.transform.SetParent(scroll.transform, false);
                RectTransform cr = content.GetComponent<RectTransform>(); cr.anchorMin = new Vector2(0f, 0f); cr.anchorMax = new Vector2(0f, 1f); cr.pivot = new Vector2(0f, 0.5f); cr.sizeDelta = new Vector2(totalW + 24f, 0f); cr.anchoredPosition = Vector2.zero;
                ScrollRect sr = scroll.GetComponent<ScrollRect>(); sr.content = cr; sr.horizontal = true; sr.vertical = false; sr.movementType = ScrollRect.MovementType.Clamped;
                host = content.transform; startX = 12f;
            }
            Sprite filledStar = Resources.Load<Sprite>(Kit + "Stars_Filled_1");
            for (int n = 0; n < shown.Count; n++)
            {
                int chapter = shown[n];
                List<CampaignStageData> inChapter = new List<CampaignStageData>();
                for (int i = 0; i < stages.Count; i++) if (CampaignMapPresenter.TryParseStageChapter(stages[i].stageId, out int c) && c == chapter) inChapter.Add(stages[i]);
                bool unlocked = profile != null && MyriadOfDragons.Empire.PlayerEmpireData.IsCampaignChapterAllowedByGate(profile.gateLevel, chapter);
                if (profile == null) unlocked = chapter <= 3;
                int cleared = 0, earnedStars = 0;
                for (int i = 0; i < inChapter.Count; i++) { bool done = profile != null && profile.claimedStageRewardIds != null && profile.claimedStageRewardIds.Contains(inChapter[i].stageId); if (done) cleared++; earnedStars += MyriadOfDragons.Save.StageStarsStore.DisplayBest(inChapter[i].stageId, done); }
                bool complete = cleared >= inChapter.Count;
                float x = startX + n * (CardW * sc + gap), y = scrolling ? 10f : 150f + (930f - CardH * sc) * 0.5f;
                GameObject card = new GameObject("Chapter_" + chapter, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline)); card.transform.SetParent(host, false); PlaceLocal(card.GetComponent<RectTransform>(), x, y, CardW, CardH); card.transform.localScale = new Vector3(sc, sc, 1f);      // pixels inside the host: with Place() the scrolling Content (thousands of px wide) stretched every card by fractions of its own width
                // CC13 2026-11-08 (owner 5): ONE flat dark panel with one thin gold edge. The old Panel_Story_Dark_Wide carried its own gold frame plus a fused name tab (the odd small tab at the top-left), and the green/gold state Outline and the trophy badge were extra layers on top.
                Image image = card.GetComponent<Image>(); image.sprite = null; image.type = Image.Type.Simple; image.color = unlocked ? new Color(0.05f, 0.06f, 0.09f, 0.96f) : new Color(0.07f, 0.07f, 0.09f, 0.96f); image.raycastTarget = true;
                Outline outline = card.GetComponent<Outline>(); outline.effectColor = unlocked ? new Color(0.78f, 0.6f, 0.22f, 0.9f) : new Color(0.4f, 0.4f, 0.45f, 0.8f); outline.effectDistance = new Vector2(2f, 2f);
                Button button = card.GetComponent<Button>(); button.targetGraphic = image; button.transition = Selectable.Transition.None; button.interactable = unlocked;
                int chosen = chapter; button.onClick.AddListener(() => _openChapter?.Invoke(chosen));

                GameObject win = new GameObject("ArtWindow", typeof(RectTransform), typeof(RectMask2D)); win.transform.SetParent(card.transform, false); PlaceLocal(win.GetComponent<RectTransform>(), 6, 6, CardW - 12, 330);
                string artPath = chapter >= 3 ? (BattleArenaV3View.LocationArtFor(chapter + "-1") ?? StoryBackdropByChapter.PathForChapter(chapter)) : StoryBackdropByChapter.PathForChapter(chapter);      // chapters 3+ have their own location art (chapter 3 was the chapter 2 picture)
                Sprite art = Resources.Load<Sprite>(artPath) ?? Resources.Load<Sprite>(StoryBackdropByChapter.PathForChapter(chapter));
                if (art != null) { GameObject artObj = new GameObject("Backdrop", typeof(RectTransform), typeof(Image)); artObj.transform.SetParent(win.transform, false); RectTransform ar = artObj.GetComponent<RectTransform>(); ar.anchorMin = ar.anchorMax = new Vector2(0.5f, 0.5f); ar.sizeDelta = new Vector2(330f * 16f / 9f, 330f); ar.anchoredPosition = Vector2.zero; Image ai = artObj.GetComponent<Image>(); ai.sprite = art; ai.preserveAspect = false; ai.raycastTarget = false; ai.color = unlocked ? Color.white : new Color(0.38f, 0.38f, 0.42f, 1f); }

                GameObject plate = new GameObject("TitlePlate", typeof(RectTransform), typeof(Image)); plate.transform.SetParent(card.transform, false); PlaceLocal(plate.GetComponent<RectTransform>(), 14, 306, CardW - 28, 100);
                Image pl = plate.GetComponent<Image>(); pl.sprite = Resources.Load<Sprite>(Kit + "Chapter_Title_Plate"); pl.preserveAspect = false; pl.raycastTarget = false;
                Text kicker = UISharedFoundation.CreateText(card.transform, "Kicker", StringTable.F("campaign.chapter_kicker", "CHAPTER {0}", chapter), UITextRole.Caption, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.45f), true, new Vector2(CardW - 120, 32)); PlaceLocal(kicker.rectTransform, 60, 404, CardW - 120, 32); kicker.font = HomeArtBoundLayout.CinzelBold(); kicker.fontSize = 22; kicker.horizontalOverflow = HorizontalWrapMode.Wrap;      // on the dark card, under the plate (it sat on the picture before)
                Text name = UISharedFoundation.CreateText(plate.transform, "Name", System.Text.RegularExpressions.Regex.Replace(CampaignMapPresenter.GetChapterTitleForTests(chapter), @"^\s*chapter\s*\d+\s*[:\-–]\s*", string.Empty, System.Text.RegularExpressions.RegexOptions.IgnoreCase), UITextRole.Title, TextAnchor.MiddleCenter, Color.white, true, new Vector2(CardW - 120, 50)); PlaceLocal(name.rectTransform, 70, 24, CardW - 28 - 140, 52); name.fontSize = 28; name.resizeTextForBestFit = true; name.resizeTextMinSize = 22; name.resizeTextMaxSize = 28; name.font = HomeArtBoundLayout.CinzelBold(); name.horizontalOverflow = HorizontalWrapMode.Wrap; name.verticalOverflow = VerticalWrapMode.Truncate; if (name.GetComponent<CinzelScreenSkin.SmallTextFloor>() == null) name.gameObject.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = 22;      // inside the plate's measured label field (x .14-.89, y .26-.74), one or two lines, shrunk to fit

                GameObject track = new GameObject("ProgressTrack", typeof(RectTransform), typeof(Image)); track.transform.SetParent(card.transform, false); PlaceLocal(track.GetComponent<RectTransform>(), 40, 448, CardW - 80, 30);
                Image trackImage = track.GetComponent<Image>(); trackImage.raycastTarget = false;
                Sprite trackSprite = BarSprite("Expedition_Bar_Empty"), fillSprite = GoldFillSprite();      // the kit's framed bar, round ends kept (9-slice), drawn at the track's own 30 px height
                if (trackSprite != null) { trackImage.sprite = trackSprite; trackImage.type = Image.Type.Sliced; trackImage.pixelsPerUnitMultiplier = trackSprite.rect.height / 30f; trackImage.color = Color.white; } else trackImage.color = new Color(0f, 0f, 0f, 0.55f);
                float frac = inChapter.Count > 0 ? Mathf.Clamp01((float)cleared / inChapter.Count) : 0f;
                // the fill is ONE sliced Image whose anchors span the cleared fraction of the track (full width at 100%): no mask and no fixed pixel width to disagree with the track
                // CR-633: the fill lives in an inner area (11 px in from each end, the track's round caps stay visible) and is a crop of the PURE gold of Expedition_Bar_Gold: the piece is a bar drawn about half full, so stretching the whole piece showed gold over only the first part of the track even at 12/12
                GameObject fillArea = new GameObject("ProgressFillArea", typeof(RectTransform)); fillArea.transform.SetParent(track.transform, false);
                RectTransform far = fillArea.GetComponent<RectTransform>(); far.anchorMin = Vector2.zero; far.anchorMax = Vector2.one; far.offsetMin = new Vector2(11f, 0f); far.offsetMax = new Vector2(-11f, 0f);
                GameObject fillObj = new GameObject("ProgressFill", typeof(RectTransform), typeof(Image)); fillObj.transform.SetParent(fillArea.transform, false);
                RectTransform fr = fillObj.GetComponent<RectTransform>(); fr.anchorMin = Vector2.zero; fr.anchorMax = new Vector2(Mathf.Max(frac, 0.0001f), 1f); fr.offsetMin = fr.offsetMax = Vector2.zero; fillObj.SetActive(frac > 0f);
                Image fillImage = fillObj.GetComponent<Image>(); fillImage.raycastTarget = false;
                if (fillSprite != null) { fillImage.sprite = fillSprite; fillImage.type = Image.Type.Simple; fillImage.preserveAspect = false; fillImage.color = Color.white; } else fillImage.color = new Color(0.95f, 0.76f, 0.28f, 1f);
                Text progress = UISharedFoundation.CreateText(card.transform, "Progress", StringTable.F("campaign.chapter_progress", "{0}/{1} stages cleared", cleared, inChapter.Count), UITextRole.Body, TextAnchor.MiddleCenter, UIFrozenTokens.ColorTextPrimary, false, new Vector2(CardW - 80, 40)); PlaceLocal(progress.rectTransform, 40, 486, CardW - 80, 36); progress.font = HomeArtBoundLayout.CinzelBold(); progress.fontSize = 24; progress.horizontalOverflow = HorizontalWrapMode.Wrap;

                int possibleStars = inChapter.Count * 3;
                GameObject starRow = new GameObject("StarRow", typeof(RectTransform)); starRow.transform.SetParent(card.transform, false); PlaceLocal(starRow.GetComponent<RectTransform>(), 120, 532, CardW - 240, 52);
                if (filledStar != null) { GameObject starObj = new GameObject("StarIcon", typeof(RectTransform), typeof(Image)); starObj.transform.SetParent(starRow.transform, false); PlaceLocal(starObj.GetComponent<RectTransform>(), 0, 0, 52, 52); Image starImage = starObj.GetComponent<Image>(); starImage.sprite = filledStar; starImage.preserveAspect = true; starImage.raycastTarget = false; }
                Text stars = UISharedFoundation.CreateText(starRow.transform, "Stars", earnedStars + " / " + possibleStars, UITextRole.Body, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.35f), false, new Vector2(CardW - 304, 52)); PlaceLocal(stars.rectTransform, 64, 0, CardW - 304, 52); stars.font = HomeArtBoundLayout.CinzelBold(); stars.fontSize = 28; stars.horizontalOverflow = HorizontalWrapMode.Wrap;
                if (!unlocked) { string lockCopy = StringTable.F("campaign.chapter_gate_required", "Reach Gate Lv {0}", MyriadOfDragons.Empire.PlayerEmpireData.MinimumGateLevelForChapter(chapter)); Text lockText = UISharedFoundation.CreateText(card.transform, "Locked", lockCopy, UITextRole.Caption, TextAnchor.MiddleCenter, new Color(1f, 0.75f, 0.55f), true, new Vector2(CardW - 80, 40)); PlaceLocal(lockText.rectTransform, 40, 584, CardW - 80, 32); lockText.font = HomeArtBoundLayout.CinzelBold(); lockText.fontSize = 24; lockText.resizeTextForBestFit = true; lockText.resizeTextMinSize = 22; lockText.horizontalOverflow = HorizontalWrapMode.Wrap; }
            }
        }

        /// <summary>CR-633: the pure gold stretch (columns 38-84 of 183) of Expedition_Bar_Gold, which is drawn about half full; stretched across the fill it reads as 100 percent at 12/12.</summary>
        private static Sprite GoldFillSprite()
        {
            Sprite src = Resources.Load<Sprite>("UI/GuildResearchExpedition3DV1/pieces/Expedition_Bar_Gold");
            if (src == null || src.texture == null) return null;
            Sprite sp = Sprite.Create(src.texture, new Rect(src.rect.x + 38f, src.rect.y, 46f, src.rect.height), new Vector2(0.5f, 0.5f), src.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            sp.name = src.name + "_pureGold"; return sp;
        }

        private static Sprite BarSprite(string piece)
        {
            Sprite src = Resources.Load<Sprite>("UI/GuildResearchExpedition3DV1/pieces/" + piece);
            if (src == null || src.texture == null) return null;
            Sprite sp = Sprite.Create(src.texture, src.rect, new Vector2(0.5f, 0.5f), src.pixelsPerUnit, 0, SpriteMeshType.FullRect, new Vector4(src.rect.width * 0.12f, 0f, src.rect.width * 0.12f, 0f));
            sp.name = src.name; return sp;
        }

        public void Close() { if (_root != null) { if (Application.isPlaying) Destroy(_root); else DestroyImmediate(_root); _root = null; } }
        public static bool IsChapterUnlockedForTests(PlayerProfile profile, int chapter) => chapter <= MyriadOfDragons.Metagame.ReleaseFlags.MaxCampaignChapter && (profile == null ? chapter <= 3 : MyriadOfDragons.Empire.PlayerEmpireData.IsCampaignChapterAllowedByGate(profile.gateLevel, chapter));
        public static Rect ChapterCardRectForTests(int chapter) { return new Rect(112f + Mathf.Min(chapter - 1, 2) * 592f, 190f, 520f, 620f); }
        /// <summary>CC13 2026-11-07: placement in PIXELS inside the parent (top-left origin). Place() above is fractions of a 1920x1080 screen, so on a child of a 520 px card it shrank every child to a quarter (thumbnail art, one-letter-wide text boxes).</summary>
        private static void PlaceLocal(RectTransform r, float x, float y, float w, float h) { r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); }
        private static void Place(RectTransform r, float x, float y, float w, float h) { r.anchorMin = new Vector2(x / 1920f, 1f - (y + h) / 1080f); r.anchorMax = new Vector2((x + w) / 1920f, 1f - y / 1080f); r.offsetMin = r.offsetMax = Vector2.zero; }
    }
}

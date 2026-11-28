using MyriadOfDragons.Data;
using MyriadOfDragons.Season;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>WH-69: the pure timeline of the Daily Login claim moment. Normal motion (2 s): the reward card rises 0-0.5 s, the RewardFx coin burst starts at 0.4 s, the overlay fades 1.7-2.0 s.
    /// Reduced Motion: the finished card, static, with one still frame of the burst, held 1.5 s (no rise, no fade). Either way a tap skips it. Plain functions of time: EditMode cannot run Update().</summary>
    public static class LoginClaimTimeline
    {
        public const float Total = 2f, ReducedTotal = 1.5f, RiseEnd = 0.5f, BurstAt = 0.4f, FadeStart = 1.7f, RisePx = 140f;

        public static float Duration(bool reduced) => reduced ? ReducedTotal : Total;
        public static float Rise(float t) { float u = Mathf.Clamp01(t / RiseEnd); return 1f - (1f - u) * (1f - u) * (1f - u); }
        public static float CardAlpha(float t, bool reduced) => reduced ? 1f : Mathf.Clamp01(t / 0.25f);
        public static float CardOffsetY(float t, bool reduced) => reduced ? 0f : (1f - Rise(t)) * -RisePx;
        public static float OverlayAlpha(float t, bool reduced) => reduced ? 1f : 1f - Mathf.Clamp01((t - FadeStart) / (Total - FadeStart));
        public static bool BurstDue(float t, bool reduced, bool started) => !started && (reduced || t >= BurstAt);
        public static bool Done(float t, bool reduced) => t >= Duration(reduced);
    }

    /// <summary>WH-69: the short, skippable reward-claim moment shown after the Daily Login claim, before the player lands on the Quests page. It uses the existing RewardFx coin burst sheet and the DailyLogin3DV1
    /// kit (claimed medallion, day plate); the rewards are the real granted amounts. A tap anywhere skips it; <see cref="onDone"/> runs exactly once, when it ends or is skipped.</summary>
    public sealed class DailyLoginClaimMoment : MonoBehaviour
    {
        private const string Kit = "DailyLogin3DV1";
        private CanvasGroup _group, _cardGroup;
        private RectTransform _card;
        private System.Action _onDone;
        private float _t;
        private bool _done, _burstStarted;

        public float Elapsed => _t;
        public bool IsDone => _done;
        public bool BurstStarted => _burstStarted;
        public RectTransform CardForTests => _card;
        public CanvasGroup CardGroupForTests => _cardGroup;

        /// <summary>Builds the overlay under <paramref name="canvas"/>; null when there is nothing granted to show.</summary>
        public static DailyLoginClaimMoment Start(Transform canvas, DailyLoginQuestClaimResult result, System.Action onDone)
        {
            if (canvas == null || result == null) { onDone?.Invoke(); return null; }
            var go = new GameObject("ClaimMoment", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            go.transform.SetParent(canvas, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            Image dim = go.GetComponent<Image>(); dim.color = new Color(0.02f, 0.03f, 0.05f, 0.85f); dim.raycastTarget = true; // dims the screen and blocks every tap until the moment is over
            var m = go.AddComponent<DailyLoginClaimMoment>();
            m._group = go.GetComponent<CanvasGroup>(); m._onDone = onDone;
            m.BuildCard(result);
            m.Apply();
            return m;
        }

        private const string FrameKit = "GuildDonationsEmbassy3DV1";

        private void BuildCard(DailyLoginQuestClaimResult r)
        {
            // WH-70: a CARD, not floating icons: the rewards stand inside the modal frame piece (846x551, native aspect), centred; the dim is dense so the page beneath does not bleed through
            Sprite frameSprite = Guild3D.Get(FrameKit, "Modal_Frame");
            float W = 846f, H = frameSprite != null && frameSprite.rect.width > 0f ? 846f * frameSprite.rect.height / frameSprite.rect.width : 551f;      // R4: the design size 846 px wide whatever the imported texture size (the capture showed a 290 px card with overlapping text)
            var go = new GameObject("RewardCard", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(transform, false);
            _card = (RectTransform)go.transform; _card.anchorMin = _card.anchorMax = _card.pivot = new Vector2(0.5f, 0.5f); _card.sizeDelta = new Vector2(W, H); _card.localScale = Vector3.one * 1.5f; // large enough to cover the rows beneath
            _cardGroup = go.GetComponent<CanvasGroup>();
            var fg = new GameObject("Frame", typeof(RectTransform), typeof(Image));
            fg.transform.SetParent(go.transform, false);
            var fr = (RectTransform)fg.transform; fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = fr.offsetMax = Vector2.zero;
            Image frame = fg.GetComponent<Image>(); frame.sprite = frameSprite; frame.preserveAspect = true; frame.raycastTarget = false; frame.enabled = frameSprite != null;

            PlateField content = PlateTextField.Load("Modal_Frame", "content", Guild3D.FieldsPath(FrameKit));
            float cx = content.x0 * W, cy = content.y0 * H, cw = (content.x1 - content.x0) * W, ch = (content.y1 - content.y0) * H;
            Label(go.transform, "Title", StringTable.T("dailyloginclaimmoment.reward_claimed", "REWARD CLAIMED"), 32, cx + cw * 0.5f, cy + 26f, cw - 40f, 48f, W, H, new Color(0.97f, 0.9f, 0.62f));
            // P2665: the claimed rewards are BIG (about 3x the old rows), centred in the frame, and their numbers count up; a clear CLAIM button closes the moment
            var cells = new System.Collections.Generic.List<(string id, Sprite icon, Color tint, int amount, string suffix)>();
            void AddCell(string id, Sprite icon, Color tint, int amount, string suffix = "") { if (amount > 0) cells.Add((id, icon, tint, amount, suffix)); }
            AddCell("Gold", CurrencyIcons.Get(CurrencyKind.Gold, 128f), Color.white, r.GoldGranted);
            AddCell("Materials", CurrencyIcons.Get(CurrencyKind.Materials, 128f), Color.white, r.MaterialsGranted);
            AddCell("Stamina", CurrencyIcons.Get(CurrencyKind.Stamina, 128f), Color.white, r.StaminaGranted);
            AddCell("Gems", CurrencyIcons.Get(CurrencyKind.Gems, 128f), Color.white, r.GemsGranted);
            AddCell("Medals", Guild3D.Get("Progress3DV1", "Medallion_Star"), new Color(1f, 0.82f, 0.38f, 1f), r.EventMedalsGranted);
            AddCell("PassXp", Guild3D.Get("Progress3DV1", "Medallion_Star"), new Color(0.78f, 0.5f, 1f, 1f), r.PassSeasonXpGranted, " XP");
            int n = Mathf.Max(1, cells.Count);
            float cell = Mathf.Min(260f, cw / n), icon = Mathf.Min(100f, cell * 0.7f), textSize = n <= 2 ? 60f : n == 3 ? 48f : 40f;      // at the card scale of 1.5 these read about 3x the old 48 px icons and 30 px numbers
            float x0 = cx + (cw - cell * n) * 0.5f, iconY = cy + 62f + icon * 0.5f;
            for (int k = 0; k < cells.Count; k++)
            {
                var c = cells[k]; float mid = x0 + (k + 0.5f) * cell;
                Image ii = Child(go.transform, "RewardIcon_" + c.id, typeof(Image), mid, iconY, icon, icon, W, H).GetComponent<Image>();
                ii.sprite = c.icon; ii.color = c.tint; ii.preserveAspect = true; ii.raycastTarget = false; ii.enabled = ii.sprite != null;
                Text at = Label(go.transform, "RewardAmount_" + c.id, "+" + c.amount + c.suffix, (int)textSize, mid, iconY + icon * 0.5f + textSize * 0.78f, cell - 8f, textSize * 1.25f, W, H, new Color(1f, 0.95f, 0.78f));
                at.resizeTextMinSize = 24;
                _counts.Add((at, c.amount, c.suffix));
            }
            {   // the CLAIM button: the moment stays until it is pressed
                RectTransform brt = Child(go.transform, "Btn_Claim", typeof(Image), cx + cw * 0.5f, cy + ch - 42f, 260f, 70f, W, H);
                Image bi = brt.GetComponent<Image>(); bi.sprite = Resources.Load<Sprite>("UI/Battle3DV1/pieces/Button_Confirm_Normal"); bi.color = bi.sprite != null ? Color.white : new Color(0.16f, 0.5f, 0.28f, 1f); bi.preserveAspect = false; bi.raycastTarget = true;
                Button b = brt.gameObject.AddComponent<Button>(); b.targetGraphic = bi; b.onClick.AddListener(Skip);
                Label(brt, "Text", StringTable.T("dailyloginclaimmoment.claim", "CLAIM"), 34, 130f, 35f, 230f, 52f, 260f, 70f, new Color(1f, 0.97f, 0.85f));
            }
        }

        private readonly System.Collections.Generic.List<(Text text, int amount, string suffix)> _counts = new System.Collections.Generic.List<(Text, int, string)>();
        public const float CountStart = 0.45f, CountSeconds = 0.9f;
        public static float CountProgress(float t, bool reduced) { if (reduced) return 1f; float u = Mathf.Clamp01((t - CountStart) / CountSeconds); return 1f - (1f - u) * (1f - u); }

        /// <summary>Frame-local px (top-left origin, centre of the rect) to a centre-anchored child of the frame-sized card.</summary>
        private static RectTransform Child(Transform parent, string name, System.Type comp, float cxPx, float cyPx, float w, float h, float W, float H)
        {
            var go = new GameObject(name, typeof(RectTransform), comp);
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h); rt.anchoredPosition = new Vector2(cxPx - W * 0.5f, H * 0.5f - cyPx);
            return rt;
        }

        private static Image Piece(Transform parent, string name, string piece, float cx, float cy, float w, float h, float W, float H)
        {
            RectTransform rt = Child(parent, name, typeof(Image), cx, cy, w, h, W, H);
            Image img = rt.GetComponent<Image>(); img.sprite = Guild3D.Get(Kit, piece); img.preserveAspect = true; img.raycastTarget = false; img.enabled = img.sprite != null;
            return img;
        }

        private static Text Label(Transform parent, string name, string text, int size, float cx, float cy, float w, float h, float W, float H, Color color)
        {
            RectTransform rt = Child(parent, name, typeof(Text), cx, cy, w, h, W, H);
            Text t = rt.GetComponent<Text>(); t.font = GuildKit.Bold; t.fontSize = size; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter; t.text = text; t.color = color; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = size;
            return t;
        }

        private static void Reward(Transform parent, string id, int amount, CurrencyKind kind, float rx, ref float y, float rw, float W, float H)
        {
            if (amount <= 0) return;
            Image ii = Child(parent, "RewardIcon_" + id, typeof(Image), rx + 24f, y + 26f, 48f, 48f, W, H).GetComponent<Image>();
            ii.sprite = CurrencyIcons.Get(kind, 64f); ii.preserveAspect = true; ii.raycastTarget = false; ii.enabled = ii.sprite != null;
            Text at = Label(parent, "RewardAmount_" + id, "+" + amount, 30, rx + 60f + (rw - 60f) * 0.5f, y + 26f, rw - 60f, 44f, W, H, new Color(0.95f, 0.9f, 0.79f)); at.resizeTextMinSize = 24;      // amounts stay at least 24 px
            y += 62f;
        }

        private void Update()
        {
            if (_done) return;
            _t += Time.unscaledDeltaTime;
            Tick(0f);
        }

        /// <summary>Advances the moment by <paramref name="dt"/> seconds and applies it (Update drives this with real time; tests drive it directly).</summary>
        public void Tick(float dt)
        {
            if (_done) return;
            _t += dt;
            bool reduced = MotionPolicy.ReduceMotion;
            if (_t > 20f) { Finish(); return; }      // P2665: the moment waits for CLAIM (a long fallback so it can never strand the page)
            if (LoginClaimTimeline.BurstDue(_t, reduced, _burstStarted)) { _burstStarted = true; PlayBurst(); }
            Apply();
        }

        /// <summary>Ends the moment now (a tap).</summary>
        public void Skip() => Finish();

        private void Apply()
        {
            bool reduced = MotionPolicy.ReduceMotion;
            if (_group != null) _group.alpha = 1f;
            if (_cardGroup != null) _cardGroup.alpha = LoginClaimTimeline.CardAlpha(_t, reduced);
            if (_card != null) _card.anchoredPosition = new Vector2(0f, LoginClaimTimeline.CardOffsetY(_t, reduced));
            float cp = CountProgress(_t, reduced);
            foreach (var c in _counts) if (c.text != null) c.text.text = "+" + Mathf.RoundToInt(c.amount * cp) + c.suffix;      // the numbers count up
        }

        private void PlayBurst()
        {
            // the existing RewardFx coin burst; under Reduced Motion the player shows one still frame (RewardFxPlayer)
            var layers = new[] { new RewardFxLayer(RewardFxPlan.BurstCoin, new Vector2(300f, 300f), Vector2.zero, 0f) };
            RewardFxPlayer.Play(transform, new Vector2(960f, 470f), layers);      // the coin burst over the big rewards
            An7bPlayer pillar = An7bPlayer.PlayOnce(transform, Vector2.zero, new Vector2(1100f, 620f), An7bEffects.LevelUpPillar, 0.9f);      // P2665: the AN-7B level-up pillar of light behind the card
            if (pillar != null) pillar.transform.SetSiblingIndex(0);
        }

        private void Finish()
        {
            if (_done) return;
            _done = true;
            System.Action done = _onDone; _onDone = null;
            if (Application.isPlaying) Destroy(gameObject); else DestroyImmediate(gameObject);
            done?.Invoke();
        }
    }
}

using System;
using System.Collections.Generic;
using MyriadOfDragons.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Frontier
{
    /// <summary>MT-71: the three cue shapes, drawn once into small sprites (Front = diamond, Middle = circle, Back = triangle) so a cue never depends on colour.</summary>
    public static class VeinRelayShapes
    {
        private static readonly Sprite[] Cache = new Sprite[3];

        /// <summary>CR-584: the approved kit icons, one distinct symbol per lane (Front = trident, Middle = sun, Back = moon), so a cue still never depends on colour. The drawn flat shapes below stay as the fallback.</summary>
        public static Sprite IconOf(int lane)
        {
            lane = Mathf.Clamp(lane, 0, 2);
            Sprite s = Resources.Load<Sprite>("UI/VeinRelay3DV1/pieces/" + (lane == 0 ? "Icon_Trident" : lane == 1 ? "Icon_Sun" : "Icon_Moon"));
            return s != null ? s : Of(lane);
        }

        public static Sprite Of(int lane)
        {
            lane = Mathf.Clamp(lane, 0, 2);
            if (Cache[lane] != null) return Cache[lane];
            const int n = 96;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "VeinShape_" + VeinRelayRules.ShapeNames[lane] };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;      // -1..1, v up
                    float d;      // signed distance, negative inside
                    if (lane == 0) d = (Mathf.Abs(u) + Mathf.Abs(v) - 0.92f) * 0.7071f;
                    else if (lane == 1) d = Mathf.Sqrt(u * u + v * v) - 0.9f;
                    else d = Mathf.Max(Mathf.Max(-v - 0.8f, (0.9f * v + u * 1.6f - 0.62f) * 0.53f), (0.9f * v - u * 1.6f - 0.62f) * 0.53f);
                    float a = Mathf.Clamp01(0.5f - d * n * 0.5f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            Cache[lane] = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            Cache[lane].name = tex.name;
            return Cache[lane];
        }
    }

    /// <summary>MT-71: what the client remembers about Vein Relay between runs. It only decides whether START is offered; the server (claims per UTC day, the fail cooldown) is the authority and answers the same way if this is wrong or wiped.</summary>
    public static class VeinRelayLocal
    {
        private const string CooldownKey = "vein.cooldownUntilMs", DayKey = "vein.day", ClaimsKey = "vein.claims";

        public static long NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        public static long CooldownUntilMs()
        {
            try { return long.Parse(PlayerPrefs.GetString(CooldownKey, "0")); } catch (Exception) { return 0L; }
        }

        public static void StartCooldown(long failedAtMs)
        {
            try { PlayerPrefs.SetString(CooldownKey, VeinRelayRules.CooldownUntil(failedAtMs).ToString()); PlayerPrefs.Save(); } catch (Exception) { }
        }

        public static int ClaimsToday(DateTime utcNow)
        {
            try { return PlayerPrefs.GetString(DayKey, string.Empty) == VeinRelayRules.UtcDay(utcNow) ? PlayerPrefs.GetInt(ClaimsKey, 0) : 0; } catch (Exception) { return 0; }
        }

        public static void RecordClaim(DateTime utcNow)
        {
            try
            {
                int n = ClaimsToday(utcNow) + 1;
                PlayerPrefs.SetString(DayKey, VeinRelayRules.UtcDay(utcNow)); PlayerPrefs.SetInt(ClaimsKey, n); PlayerPrefs.Save();
            }
            catch (Exception) { }
        }

        /// <summary>Why START is not offered, as a player line; empty when it is.</summary>
        public static string BlockLine(VeinRelayRules.StartBlock block, long nowMs, long cooldownUntilMs)
        {
            switch (block)
            {
                case VeinRelayRules.StartBlock.Cooldown:
                    int s = Mathf.Max(1, (int)((cooldownUntilMs - nowMs + 999) / 1000));
                    return StringTable.F("veinrelay.cooldown", "Try again in {0}:{1}", (s / 60).ToString(), (s % 60).ToString("00"));
                case VeinRelayRules.StartBlock.DailyLimit: return StringTable.T("veinrelay.daily_limit", "All 3 claims taken today. Back after midnight UTC.");
                case VeinRelayRules.StartBlock.NoStamina: return StringTable.T("veinrelay.no_stamina", "You need 1 Stamina to play.");
                default: return string.Empty;
            }
        }
    }

    /// <summary>MT-71: drives one run of the 12 rounds on the play surface. <see cref="Tick"/> takes the elapsed seconds so the whole run can be stepped in a test; Update only supplies the time.</summary>
    public sealed class Cc10VeinRelayRoundDriver : MonoBehaviour
    {
        public VeinRelayRun Run;
        public Cc10VeinRelaySession Session;
        public Func<float> Clock = () => Time.unscaledTime;
        public Action<VeinRelayRun> OnFinished;

        public Image Beam, CueShape;
        public Text CueLabel, Hint, Combo, Timer, Round;
        public RectTransform BarFill;
        public float BarWidth;
        /// <summary>Each lane pedestal as canvas x, y, w, h (top-left origin).</summary>
        public readonly List<Rect> PedestalRects = new List<Rect>();
        public readonly List<Button> Buttons = new List<Button>();
        public readonly List<Image> ButtonPlates = new List<Image>();

        private float _t0;
        private bool _begun, _finished;
        private int _shownCue = -2;
        private float _feedbackUntil, _shakeUntil;
        private int _feedbackLane = -1;
        private bool _feedbackGood;
        private readonly Dictionary<int, Vector2> _basePos = new Dictionary<int, Vector2>();

        public static void PlaceTopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
        }

        public static readonly Color[] LaneColours = { new Color(0.35f, 0.62f, 1f), new Color(1f, 0.82f, 0.35f), new Color(0.72f, 0.5f, 1f) };

        public bool Finished => _finished;
        public float Elapsed => _begun ? Clock() - _t0 : 0f;
        public string LastCueText { get; private set; } = string.Empty;
        public string LastHint => Hint != null ? Hint.text : string.Empty;

        public void Begin() { _t0 = Clock(); _begun = true; _finished = false; _shownCue = -2; Tick(0f); }

        private void Update() { if (_begun && !_finished) Tick(Clock() - _t0); }

        /// <summary>A lane tap. Only the answer window takes it; the result is shown (tick or shake) and recorded in the session.</summary>
        public VeinRelayRun.AnswerResult Tap(int lane) => Tap(lane, Elapsed);

        public VeinRelayRun.AnswerResult Tap(int lane, float elapsed)
        {
            if (!_begun || _finished || Run == null) return VeinRelayRun.AnswerResult.NotOpen;
            VeinRelayRun.AnswerResult res = Run.Answer(lane, elapsed);
            if (res == VeinRelayRun.AnswerResult.NotOpen) return res;
            _feedbackLane = lane; _feedbackGood = res == VeinRelayRun.AnswerResult.Correct;
            _feedbackUntil = Clock() + 0.35f;
            _shakeUntil = _feedbackGood || MotionPolicy.ReduceMotion ? 0f : Clock() + 0.3f;
            try { AudioService.PlayUi(_feedbackGood ? "UI_Confirm" : "UI_Error"); } catch (Exception) { }
            Record(elapsed);
            Show(elapsed);
            return res;
        }

        public void Tick(float elapsed)
        {
            if (Run == null) return;
            Record(elapsed);
            Show(elapsed);
            if (!_finished && Run.IsFinished(elapsed))
            {
                _finished = true;
                SetButtons(false);
                OnFinished?.Invoke(Run);
            }
        }

        private void Record(float elapsed)
        {
            foreach (VeinRelayRun.Entry e in Run.Flush(elapsed))
                if (Session != null) Session.SelectLane(VeinRelayRules.LaneNames[e.Lane], (long)(e.At * 1000f));
        }

        private void SetButtons(bool on) { foreach (Button b in Buttons) if (b != null) b.interactable = on; }

        private void Show(float elapsed)
        {
            VeinRelayRules.Locate(elapsed, out int round, out VeinRelayRules.Phase phase, out float into);
            if (Round != null) Round.text = StringTable.F("veinrelay.round", "Round {0} / {1}", Mathf.Min(round + 1, VeinRelayRules.Rounds).ToString(), VeinRelayRules.Rounds.ToString());
            if (Combo != null) Combo.text = Run.Combo >= 2 ? StringTable.F("veinrelay.combo", "COMBO x{0}", Run.Combo.ToString()) : (Run.Correct > 0 ? StringTable.F("veinrelay.hits", "{0} hit", Run.Correct.ToString()) : string.Empty);
            if (Timer != null) Timer.text = Mathf.Max(0, Mathf.CeilToInt(VeinRelayRules.TotalSeconds - elapsed)) + "s";
            if (BarFill != null) BarFill.sizeDelta = new Vector2(BarWidth * Mathf.Clamp01(1f - elapsed / VeinRelayRules.TotalSeconds), BarFill.sizeDelta.y);

            bool cue = phase == VeinRelayRules.Phase.Cue;
            int lane = cue ? Run.Targets[round] : -1;
            int key = cue ? round : -1;
            if (key != _shownCue)
            {
                _shownCue = key;
                if (Beam != null) Beam.gameObject.SetActive(cue);
                if (CueShape != null) CueShape.gameObject.SetActive(cue);
                if (CueLabel != null) CueLabel.gameObject.SetActive(cue);
                if (cue && lane < PedestalRects.Count)
                {
                    Rect pr = PedestalRects[lane];
                    float cx = pr.x + pr.width * 0.5f;
                    Color col = LaneColours[lane];
                    if (Beam != null)
                    {
                        PlaceTopLeft(Beam.rectTransform, cx - 70f, 244f, 140f, Mathf.Max(40f, pr.y + 60f - 244f));      // CR-584: starts under the hint line, never over the header
                        Beam.color = new Color(col.r, col.g, col.b, 0.55f);
                    }
                    if (CueShape != null)
                    {
                        CueShape.sprite = VeinRelayShapes.IconOf(lane); CueShape.color = Color.white; CueShape.preserveAspect = true;      // CR-584: the kit icon, not a flat tinted shape
                        PlaceTopLeft(CueShape.rectTransform, cx - 80f, pr.y + 60f, 160f, 160f);
                    }
                    if (CueLabel != null)
                    {
                        CueLabel.text = VeinRelayRules.LabelOf(lane); CueLabel.color = col;
                        PlaceTopLeft(CueLabel.rectTransform, cx - 200f, pr.y + 230f, 400f, 50f);
                    }
                    LastCueText = VeinRelayRules.LabelOf(lane);
                }
                if (Hint != null) Hint.text = cue ? StringTable.T("veinrelay.watch", "WATCH THE BEAM") : StringTable.T("veinrelay.tap", "TAP THE LANE");
                SetButtons(!cue && !_finished);
            }
            if (cue && Beam != null && !MotionPolicy.ReduceMotion)
            {
                Color bc = Beam.color; bc.a = 0.45f + 0.15f * Mathf.Sin(into * 10f); Beam.color = bc;
            }
            ApplyFeedback();
        }

        private void ApplyFeedback()
        {
            float now = Clock();
            for (int i = 0; i < ButtonPlates.Count; i++)
            {
                if (ButtonPlates[i] == null) continue;
                Color baseCol = Color.white;      // CR-584: the lane plate is the kit's orb; only the right / wrong flash tints it
                bool fb = i == _feedbackLane && now < _feedbackUntil;
                ButtonPlates[i].color = fb ? (_feedbackGood ? new Color(0.25f, 0.8f, 0.4f, 0.95f) : new Color(0.85f, 0.25f, 0.25f, 0.95f)) : baseCol;
                // CR-522 (P522): the answer is a WORD as well as a colour and a sound (sound off, reduced motion, colour-blind): HIT / MISS on the lane plate while the flash runs
                Transform fbT = ButtonPlates[i].transform.Find("FeedbackText");
                if (fbT == null && fb)
                {
                    var tg = new GameObject("FeedbackText", typeof(RectTransform), typeof(UnityEngine.UI.Text)); tg.transform.SetParent(ButtonPlates[i].transform, false);
                    var trt = (RectTransform)tg.transform; trt.anchorMin = new Vector2(0f, 0.5f); trt.anchorMax = new Vector2(1f, 0.5f); trt.pivot = new Vector2(0.5f, 0.5f); trt.anchoredPosition = Vector2.zero; trt.sizeDelta = new Vector2(0f, 44f);
                    var ft = tg.GetComponent<UnityEngine.UI.Text>(); ft.font = HomeArtBoundLayout.CinzelBold(); ft.fontSize = 26; ft.fontStyle = FontStyle.Bold; ft.alignment = TextAnchor.MiddleCenter; ft.raycastTarget = false; ft.color = Color.white;
                    ft.resizeTextForBestFit = true; ft.resizeTextMinSize = 18; ft.resizeTextMaxSize = 26; ft.horizontalOverflow = HorizontalWrapMode.Overflow;
                    var shd = tg.AddComponent<UnityEngine.UI.Shadow>(); shd.effectColor = new Color(0f, 0f, 0f, 0.9f); shd.effectDistance = new Vector2(2f, -2f);
                    fbT = tg.transform;
                }
                if (fbT != null)
                {
                    var ftx = fbT.GetComponent<UnityEngine.UI.Text>(); fbT.gameObject.SetActive(fb);
                    if (fb && ftx != null) ftx.text = _feedbackGood ? MyriadOfDragons.UI.StringTable.T("veinrelay.fb_hit", "HIT") : MyriadOfDragons.UI.StringTable.T("veinrelay.fb_miss", "MISS");
                }
                if (i < Buttons.Count && Buttons[i] != null)
                {
                    var rt = (RectTransform)Buttons[i].transform;
                    if (!_basePos.ContainsKey(i)) _basePos[i] = rt.anchoredPosition;
                    float dx = i == _feedbackLane && now < _shakeUntil ? Mathf.Sin(now * 70f) * 12f : 0f;
                    rt.anchoredPosition = _basePos[i] + new Vector2(dx, 0f);
                }
            }
        }
    }
}

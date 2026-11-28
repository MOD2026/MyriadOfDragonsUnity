using System;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-781 (P781, BS-16): what counts as the demo build. <see cref="Active"/> = the DEMO define (MOD_DEMO_DATA) OR the closed-test sandbox flag: used ONLY by the end card. <see cref="WindowsDemo"/> (CR-796, P796) = the DEMO define
    /// ONLY, never the sandbox flag: it alone may skip the privacy-choices screen, the login Welcome and the account-link prompt. The Android closed-test build has the sandbox flag on, social modules on and crash reporting in the build:
    /// its testers must still see the Landing and then the Privacy Choices modal.
    /// </summary>
    public static class DemoBuild
    {
        /// <summary>Plain rule: only the DEMO define makes a Windows demo; the sandbox flag never does.</summary>
        public static bool WindowsDemoFor(bool demoDefine, bool sandboxFlag) => demoDefine;

        public static bool WindowsDemo
        {
            get
            {
#if MOD_DEMO_DATA
                return WindowsDemoFor(true, MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled);
#else
                return WindowsDemoFor(false, MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled);
#endif
            }
        }

        public static bool Active
        {
            get
            {
#if MOD_DEMO_DATA
                return true;
#else
                return MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled;
#endif
            }
        }
    }

    /// <summary>CR-796: the first-run decisions as plain rules (so a test can prove the Android closed-test build still prompts).</summary>
    public static class StartupFlowRules
    {
        /// <summary>The privacy-choices modal is shown unless this is the review build or a Windows demo (the DEMO define); the sandbox flag does not matter.</summary>
        public static bool ShowConsentPrompt(bool reviewBuild, bool windowsDemo, bool needsPromptNow) => !reviewBuild && !windowsDemo && needsPromptNow;

        /// <summary>The login Welcome screen is allowed unless review build or a Windows demo (then the other conditions of LoginFlow.ShouldShowWelcome decide).</summary>
        public static bool WelcomeAllowedByBuild(bool reviewBuild, bool windowsDemo) => !reviewBuild && !windowsDemo;
    }

    /// <summary>The links of the demo end card (Resources/Config/demo_links.json). A link is usable only when it is a web address and not the "[OWNER]" placeholder.</summary>
    public static class DemoLinks
    {
        public const string Resource = "Config/demo_links", Placeholder = "[OWNER]";

        [Serializable] public sealed class Data { public string discord = Placeholder, kickstarter = Placeholder; }

        public static Data Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new Data();
            try { return JsonUtility.FromJson<Data>(json) ?? new Data(); } catch (Exception) { return new Data(); }
        }

        public static Data Load()
        {
            try { TextAsset a = Resources.Load<TextAsset>(Resource); if (a != null) return Parse(a.text); } catch (Exception) { }
            return new Data();
        }

        /// <summary>True for an http(s) address that is not the placeholder: the button of an unusable link is hidden.</summary>
        public static bool IsUsable(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            string u = url.Trim();
            if (string.Equals(u, Placeholder, StringComparison.OrdinalIgnoreCase)) return false;
            return u.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || u.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// CR-781 (P781): after the FIRST Result of a session in the demo build, a dismissible card on the right of the Result: "Want to shape the beta?" with FEEDBACK (the feedback form), DISCORD and KICKSTARTER (links from
    /// the config; a button whose link is the placeholder or empty is not drawn). It never blocks CONTINUE / RETRY (no full-screen blocker: only its own buttons take taps; it sits right of the action row). Shown once
    /// per session. Static under Reduced Motion (otherwise a 0.25 s fade-in). Logs [DEMOCARD] shown / dismissed / clicked.
    /// </summary>
    public static class DemoEndCard
    {
        public const string ObjectName = "DemoEndCard";
        private static bool _shownThisSession;

        public static bool ShownThisSession => _shownThisSession;
        public static void ResetForTests() { _shownThisSession = false; }

        /// <summary>Pure rule: the card shows when this is a demo build, it has not shown yet this session, and at least one button would be drawn.</summary>
        public static bool ShouldShow(bool demoBuild, bool shownBefore, int buttonCount) => demoBuild && !shownBefore && buttonCount > 0;

        /// <summary>Which buttons the card draws: PLAY SHOWCASE always (CR-804), FEEDBACK when the form is configured, DISCORD and KICKSTARTER when their links are usable.</summary>
        public static int ButtonCount(bool feedbackAvailable, DemoLinks.Data links) => 1 + (feedbackAvailable ? 1 : 0) + (links != null && DemoLinks.IsUsable(links.discord) ? 1 : 0) + (links != null && DemoLinks.IsUsable(links.kickstarter) ? 1 : 0);

        public static GameObject ShowOnce(Transform resultOverlay)
        {
            if (resultOverlay == null || !Application.isPlaying) return null;
            bool feedback = MyriadOfDragons.Metagame.FeedbackLink.Available(MyriadOfDragons.Metagame.FeedbackLink.ConfiguredUrl());
            DemoLinks.Data links = DemoLinks.Load();
            if (!ShouldShow(DemoBuild.Active, _shownThisSession, ButtonCount(feedback, links))) return null;
            _shownThisSession = true;

            Transform old = resultOverlay.Find(ObjectName); if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            const float W = 520f, Pad = 32f, BtnH = 88f, Gap = 8f, TitleH = 64f;
            int n = ButtonCount(feedback, links);
            float h = Pad + TitleH + Gap + n * BtnH + (n - 1) * Gap + Gap + BtnH * 0.75f + Pad * 0.5f;
            var card = new GameObject(ObjectName, typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            card.transform.SetParent(resultOverlay, false);
            var rt = (RectTransform)card.transform;
            rt.anchorMin = new Vector2(1000f / 1920f, 0f); rt.anchorMax = rt.anchorMin;      // placeholder, replaced below
            SetPx(rt, 1856f - W, Mathf.Min(470f, 1032f - h), W, h);      // CR-804: four buttons make it taller: kept inside the bottom safe margin
            Image bg = card.GetComponent<Image>(); bg.color = new Color(0.03f, 0.05f, 0.09f, 0.94f); bg.raycastTarget = true;      // the card itself takes taps (so they do not fall through to the Result), nothing else does
            var outline = card.AddComponent<Outline>(); outline.effectColor = new Color(0.86f, 0.70f, 0.30f, 0.9f); outline.effectDistance = new Vector2(2f, -2f);
            CanvasGroup group = card.GetComponent<CanvasGroup>();

            Font font = HomeArtBoundLayout.CinzelBold() ?? MyriadOfDragons.UI.BodyFont.Regular();
            Text title = MakeText(card.transform, "Title", StringTable.T("demo.endcard.title", "Want to shape the beta?"), font, 30, new Color(1f, 0.9f, 0.6f), Pad, Pad * 0.5f, W - 2f * Pad, TitleH);
            float y = Pad * 0.5f + TitleH + Gap;
            MakeButton(card.transform, "Btn_DemoShowcase", StringTable.T("demo.endcard.showcase", "PLAY SHOWCASE"), font, y, W, BtnH, () => { Debug.Log("[DEMOCARD] clicked showcase"); Destroy(card); if (GameBootstrap.Instance != null) GameBootstrap.Instance.StartShowcaseBattle(); }); y += BtnH + Gap;      // CR-804 (P804): the fourth button
            if (feedback) { MakeButton(card.transform, "Btn_DemoFeedback", StringTable.T("demo.endcard.feedback", "FEEDBACK"), font, y, W, BtnH, () => { Debug.Log("[DEMOCARD] clicked feedback"); MyriadOfDragons.Metagame.FeedbackLink.OpenForm(); }); y += BtnH + Gap; }
            if (DemoLinks.IsUsable(links.discord)) { string u = links.discord.Trim(); MakeButton(card.transform, "Btn_DemoDiscord", StringTable.T("demo.endcard.discord", "DISCORD"), font, y, W, BtnH, () => { Debug.Log("[DEMOCARD] clicked discord"); MyriadOfDragons.Metagame.ExternalLink.Open(u); }); y += BtnH + Gap; }
            if (DemoLinks.IsUsable(links.kickstarter)) { string u = links.kickstarter.Trim(); MakeButton(card.transform, "Btn_DemoKickstarter", StringTable.T("demo.endcard.kickstarter", "KICKSTARTER"), font, y, W, BtnH, () => { Debug.Log("[DEMOCARD] clicked kickstarter"); MyriadOfDragons.Metagame.ExternalLink.Open(u); }); y += BtnH + Gap; }
            Button dismiss = MakeButton(card.transform, "Btn_DemoDismiss", StringTable.T("demo.endcard.dismiss", "NOT NOW"), font, y, W, BtnH * 0.75f, null);
            dismiss.onClick.AddListener(() => { Debug.Log("[DEMOCARD] dismissed"); UnityEngine.Object.Destroy(card); });
            card.transform.SetAsLastSibling();

            Debug.Log("[DEMOCARD] shown showcase=True feedback=" + feedback + " discord=" + DemoLinks.IsUsable(links.discord) + " kickstarter=" + DemoLinks.IsUsable(links.kickstarter));
            if (MotionKit.Allowed) { group.alpha = 0f; card.AddComponent<DemoEndCardFade>(); } else group.alpha = 1f;      // Reduced Motion: shown static
            return card;
        }

        private static void Destroy(GameObject g) { UnityEngine.Object.Destroy(g); }

        private static void SetPx(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x / 1920f * 1920f, -y); r.sizeDelta = new Vector2(w, h);
        }

        private static Text MakeText(Transform parent, string name, string text, Font font, int size, Color color, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text)); go.transform.SetParent(parent, false);
            SetPx((RectTransform)go.transform, x, y, w, h);
            Text t = go.GetComponent<Text>(); t.font = font; t.text = text; t.fontSize = size; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter; t.color = color; t.raycastTarget = false;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 22; t.resizeTextMaxSize = size; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.9f); sh.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        private static Button MakeButton(Transform parent, string name, string label, Font font, float y, float cardW, float h, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(parent, false);
            SetPx((RectTransform)go.transform, 28f, y, cardW - 56f, h);
            Image img = go.GetComponent<Image>(); img.color = new Color(0.10f, 0.20f, 0.42f, 1f); img.raycastTarget = true;
            var ol = go.AddComponent<Outline>(); ol.effectColor = new Color(0.86f, 0.70f, 0.30f, 0.8f); ol.effectDistance = new Vector2(2f, -2f);
            Button b = go.GetComponent<Button>(); b.targetGraphic = img;
            if (onClick != null) b.onClick.AddListener(onClick);
            Text t = MakeText(go.transform, "Text", label, font, 28, Color.white, 8f, 0f, cardW - 56f - 16f, h);
            TouchTarget.Expand(img);
            return b;
        }
    }

    /// <summary>A 0.25 s fade-in for the end card (only added when motion is allowed).</summary>
    public sealed class DemoEndCardFade : MonoBehaviour
    {
        private CanvasGroup _g; private float _t;
        private void Awake() { _g = GetComponent<CanvasGroup>(); }
        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            if (_g != null) _g.alpha = Mathf.Clamp01(_t / 0.25f);
            if (_t >= 0.25f) Destroy(this);
        }
    }
}

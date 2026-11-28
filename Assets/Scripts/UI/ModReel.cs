using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using MyriadOfDragons.Battle;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-650 (P426): the DEV-ONLY demo reel for the Kickstarter video. Launch option <c>-mod-reel</c> (same gate as -mod-tour: dev / MOD_DEMO_DATA / closed-test builds only) plays ONE scripted sequence at natural speed
    /// that someone can screen-record at 1920x1080: (1) Home 4 s, (2) Cards then Formation 6 s, (3) the stage 1-1 battle NOT in AUTO (the first signature cast plays the full spell cinematic once, the rest at 1x),
    /// (4) the Result sequence with VICTORY, rewards and CONTINUE, (5) the Avatar screen 8 s with the Lady's cast, (6) a 2.8 s logo end card. Each segment logs "[REEL] segment=n startMs=ms".
    /// No tour overlays are created and the BUILD stamp is hidden while a reel runs. The player keeps running unfocused (runInBackground).
    /// </summary>
    public static class ModReel
    {
        public const string Option = "-mod-reel";
        public const float HomeSeconds = 4f, CardsSeconds = 2.5f, FormationSeconds = 3.5f, ResultSeconds = 6f, AvatarSeconds = 8f, EndCardSeconds = 2.8f;
        public const string LogoResource = "Cinematics/Chapter1/Opening/Chapter1LogoEndCard";

        /// <summary>Pure parse: true when the command line carries -mod-reel.</summary>
        public static bool TryParse(string[] args)
        {
            if (args == null) return false;
            for (int i = 0; i < args.Length; i++) if (string.Equals(args[i], Option, System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static int _requested = -1;

        /// <summary>True while a reel is requested AND allowed in this build (the BUILD stamp stays hidden then).</summary>
        public static bool Active
        {
            get
            {
                if (_requested < 0) _requested = TryParse(System.Environment.GetCommandLineArgs()) && ModTour.Allowed() ? 1 : 0;
                return _requested == 1;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void KeepRunningInBackground()
        {
            if (TryParse(System.Environment.GetCommandLineArgs())) Application.runInBackground = true;      // CR-647 style: the reel keeps playing while another window is in front
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (!TryParse(System.Environment.GetCommandLineArgs())) return;
            if (!ModTour.Allowed()) { Debug.Log("[REEL] ignored: this is not a beta / demo / dev build"); return; }
            Application.runInBackground = true; MyriadOfDragons.UI.GuidedTutorial.Ftue.BypassGates = true;      // CR-645
            var go = new GameObject("ModReelRunner");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<ModReelRunner>();
        }
    }

    public sealed class ModReelRunner : MonoBehaviour
    {
        private HomePagePresenter _home;
        private float _t0;

        private void Start() { StartCoroutine(Run()); }

        private void Segment(int n) { Debug.Log("[REEL] segment=" + n + " startMs=" + Mathf.RoundToInt((Time.realtimeSinceStartup - _t0) * 1000f)); }

        private IEnumerator Run()
        {
            Debug.Log("[REEL] START size=" + Screen.width + "x" + Screen.height + " runInBackground=" + Application.runInBackground);
            // the Terms page (the same Accept a tap makes), then Home built
            float w0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - w0 < 90f)
            {
                StartupSoftLandingPresenter landing = FindAnyObjectByType<StartupSoftLandingPresenter>();
                if (landing != null && StartupSoftLandingPresenter.IsUp) { yield return new WaitForSecondsRealtime(0.5f); landing.PressContinueForTests(); break; }
                if (!StartupSoftLandingPresenter.IsUp && FindAnyObjectByType<HomePagePresenter>() != null && Time.realtimeSinceStartup - w0 > 15f) break;
                yield return null;
            }
            w0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - w0 < 90f)
            {
                _home = HomePagePresenter.Primary;
                if (!StartupSoftLandingPresenter.IsUp && _home != null && _home.TourHomeChromeOk()) break;
                yield return null;
            }
            if (_home == null) { Debug.Log("[REEL] no Home presenter: stopping"); Application.Quit(1); yield break; }
            yield return new WaitForSecondsRealtime(3f);      // let the ambient life settle before the take starts

            _t0 = Time.realtimeSinceStartup;
            Segment(1);      // Home, ambient life
            yield return new WaitForSecondsRealtime(ModReel.HomeSeconds);

            Segment(2);      // Cards, then Formation
            _home.TourOpen("Cards", out string how1); Debug.Log("[REEL] cards via " + how1);
            yield return new WaitForSecondsRealtime(ModReel.CardsSeconds);
            _home.TourRecoverHome(); yield return new WaitForSecondsRealtime(0.4f);
            _home.TourOpen("Formation", out string how2); Debug.Log("[REEL] formation via " + how2);
            yield return new WaitForSecondsRealtime(ModReel.FormationSeconds);
            _home.TourRecoverHome(); yield return new WaitForSecondsRealtime(0.6f);

            Segment(3);      // the stage 1-1 battle, not in AUTO
            string outcome = _home.TourLaunchFirstStage();
            bool launched = outcome.EndsWith("Launched");
            Debug.Log("[REEL] battle launch: " + outcome);
            GameBootstrap boot = GameBootstrap.Instance;
            bool cast = false; float b0 = Time.realtimeSinceStartup; bool overlay = false;
            while (boot != null && launched && Time.realtimeSinceStartup - b0 < 120f)
            {
                if (boot.ResultOverlayActiveForTests) { overlay = true; break; }
                BattleController bc = boot.Battle;
                if (!cast && bc != null && bc.Phase == BattlePhase.Combat && !boot.AutoBattleActiveForTests && bc.Spellbook.Count > 0)
                {
                    if (bc.SpellCastLog.Count > 0) cast = true;
                    else if (SpellAffordability.IsCastable(bc.Spellbook[0], bc.Energy, bc.TickCount))
                    {
                        boot.SpellTappedForTests(0);
                        if (boot.ArmedSpellIndexForTests >= 0)
                        {
                            Lane target = Lane.Front;
                            foreach (Lane l in new[] { Lane.Front, Lane.Middle, Lane.Back }) if (bc.EnemyState.Lanes[l].Cards.Count > 0) { target = l; break; }
                            boot.SpellTargetLanePressedForTests(target);
                            cast = bc.SpellCastLog.Count > 0;
                            Debug.Log("[REEL] first signature cast lane=" + target + " cast=" + cast + " atMs=" + Mathf.RoundToInt((Time.realtimeSinceStartup - _t0) * 1000f));
                        }
                    }
                }
                yield return null;
            }

            Segment(4);      // the Result sequence: banner drop, reward pops, CONTINUE
            Debug.Log("[REEL] result overlay=" + overlay + " spellCast=" + cast);
            yield return new WaitForSecondsRealtime(ModReel.ResultSeconds);
            if (boot != null && overlay) boot.ReturnToCityForTests();
            else if (boot != null) { if (boot.LeaveBattleButtonActiveForTests) boot.LeaveBattleButtonForTests.onClick.Invoke(); else boot.LeaveBattleForTests(); }
            float h0 = Time.realtimeSinceStartup;
            while (!_home.TourHomeChromeOk() && Time.realtimeSinceStartup - h0 < 10f) yield return null;
            if (!_home.TourHomeChromeOk()) _home.TourRecoverHome();
            yield return new WaitForSecondsRealtime(1f);

            Segment(5);      // Avatar and the Lady's cast
            _home.TourOpen("Avatar", out string how5); Debug.Log("[REEL] avatar via " + how5);
            yield return new WaitForSecondsRealtime(2.5f);
            LadyAvatarStage lady = FindAnyObjectByType<LadyAvatarStage>();
            bool started = lady != null && lady.OnTap(Time.unscaledTime);
            Debug.Log("[REEL] lady cast requested=" + (lady != null) + " started=" + started);
            yield return new WaitForSecondsRealtime(ModReel.AvatarSeconds - 2.5f);
            _home.TourRecoverHome();

            Segment(6);      // the approved logo end card
            yield return EndCard();
            Debug.Log("[REEL] DONE totalMs=" + Mathf.RoundToInt((Time.realtimeSinceStartup - _t0) * 1000f));
            Application.Quit(0);
        }

        private IEnumerator EndCard()
        {
            var root = new GameObject("ModReelEndCard", typeof(Canvas), typeof(CanvasScaler));
            Canvas canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32500;
            CanvasScaler scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = 0.5f;
            var bg = new GameObject("Black", typeof(RectTransform), typeof(Image)); bg.transform.SetParent(root.transform, false);
            RectTransform br = (RectTransform)bg.transform; br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one; br.offsetMin = br.offsetMax = Vector2.zero; bg.GetComponent<Image>().color = Color.black;
            Sprite logo = Resources.Load<Sprite>(ModReel.LogoResource);
            Texture2D tex = logo == null ? Resources.Load<Texture2D>(ModReel.LogoResource) : null;
            if (logo == null && tex != null) logo = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            Debug.Log("[REEL] logo=" + (logo != null ? ModReel.LogoResource : "MISSING"));
            if (logo != null)
            {
                var lg = new GameObject("Logo", typeof(RectTransform), typeof(Image)); lg.transform.SetParent(root.transform, false);
                RectTransform lr = (RectTransform)lg.transform; lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = lr.offsetMax = Vector2.zero;
                Image im = lg.GetComponent<Image>(); im.sprite = logo; im.preserveAspect = true; im.raycastTarget = false;
            }
            yield return new WaitForSecondsRealtime(ModReel.EndCardSeconds);
        }
    }
}

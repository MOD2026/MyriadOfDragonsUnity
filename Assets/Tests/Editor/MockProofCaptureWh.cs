using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using MyriadOfDragons.UI;
using MyriadOfDragons.Story;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Save;
using MyriadOfDragons.Frontier;
using System.Collections.Generic;

namespace MyriadOfDragons.Tests
{
    public partial class MockProofCapture
    {
        // WH-206: owner-only font specimen. This intentionally renders only a typography
        // sheet; it does not instantiate or mutate any live game screen.
        [Test]
        public void FontSpecimen()
        {
            foreach (int set in new[] { 0, 1, 2, 3, 4 })
            {
                GameObject specimen = BuildFontSpecimen(set);
                string letter = ((char)('A' + set)).ToString();
                Capture("font_specimen_capture_" + letter, specimen);
                CopySpecimenOutput(letter);
            }
        }

        [Test] public void CaptureHomeFilmstrip() => CaptureFilmstrip("home");
        [Test] public void CaptureBattleFilmstrip() => CaptureFilmstrip("battle");
        [Test] public void CaptureWorldMapFilmstrip() => CaptureFilmstrip("worldmap");
        [Test] public void CaptureAvatarFilmstrip() => CaptureFilmstrip("avatar");
        [Test] public void CaptureShopFilmstrip() => CaptureFilmstrip("shop");
        [Test] public void CaptureHomeFilmstripReducedMotion()
        {
            bool old = MotionPolicy.ReduceMotion; MotionPolicy.ReduceMotion = true;
            try { CaptureFilmstrip("home_reduced_motion"); } finally { MotionPolicy.ReduceMotion = old; }
        }

        public void CaptureFilmstrip(string screen, int frames = 3, float step = 1f)
        {
            frames = Mathf.Clamp(frames, 1, 8); step = Mathf.Max(0f, step);
            bool reducedVariant = screen.EndsWith("reduced_motion");
            GameObject canvasObject = BuildFilmstripScreen(screen);
            Assert.IsNotNull(canvasObject, "Filmstrip screen produced no canvas: " + screen);
            // MT-65: building Home or Avatar applies the saved settings (PlayerSettingsService.ApplyFromProfile), which resets MotionPolicy.ReduceMotion to the profile's value: the Reduced Motion capture was not reduced at all.
            bool policyAfterBuild = MotionPolicy.ReduceMotion;
            MotionPolicy.ReduceMotion = reducedVariant;
            UnityEngine.Debug.Log("[Filmstrip] " + screen + ": MotionPolicy.ReduceMotion after the build was " + policyAfterBuild + ", forced to " + reducedVariant);
            var images = new List<Texture2D>(frames);
            for (int i = 0; i < frames; i++)
            {
                float t = i * step; MotionKit.SetTimeForTests(t); foreach (FigureMotionRig fig in canvasObject.GetComponentsInChildren<FigureMotionRig>(true)) fig.SetTimeForTests(t);
                foreach (BuildingAmbienceRig rig in canvasObject.GetComponentsInChildren<BuildingAmbienceRig>(true)) rig.SetTimeForTests(t);
                images.Add(RenderFilmstripFrame(canvasObject, screen + "_t" + i));
            }
            MotionKit.ClearTimeForTests();
            // MT-63: what is attached, and how much the frames differ
            string report = MotionShaderMaterials.Describe(canvasObject) + "-- the largest pictures drawn in the t0 frame:\n" + MotionShaderMaterials.DescribeVisible(canvasObject);
            if (screen == "avatar" || screen == "shop") report += AvatarExperiments(canvasObject, screen, frames, step);      // MT-67
            var percents = new List<float>();
            for (int i = 1; i < images.Count; i++) percents.Add(FilmstripMetrics.PercentDifferent(images[i - 1].GetPixels32(), images[i].GetPixels32()));
            string measured = screen + ": " + string.Join(", ", percents.ConvertAll(p => p.ToString("0.000") + "%")) + " (frame pairs t0-t1, t1-t2)";
            UnityEngine.Debug.Log("[Filmstrip] " + measured + "\n" + report);
            string reportDir = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "artifacts", "mock_" + screen + "_filmstrip_work");
            System.IO.Directory.CreateDirectory(reportDir);
            System.IO.File.WriteAllText(System.IO.Path.Combine(reportDir, "motion_report.txt"), measured + "\n" + report);
            bool reduced = screen.EndsWith("reduced_motion");
            foreach (float p in percents)
            {
                if (reduced) Assert.Less(p, FilmstripMetrics.ReducedMotionMaxPercent, screen + ": Reduced Motion must hold still; measured " + measured + "\n" + report);
                else Assert.GreaterOrEqual(p, FilmstripMetrics.MotionMinPercent, screen + ": the motion must show; measured " + measured + "\n" + report);
            }
            string dir = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "artifacts", "mock_" + screen + "_filmstrip_work");
            System.IO.Directory.CreateDirectory(dir);
            Texture2D strip = new Texture2D(1920 * frames, 1080, TextureFormat.RGB24, false);
            for (int i = 0; i < frames; i++) strip.SetPixels(1920 * i, 0, 1920, 1080, images[i].GetPixels());
            strip.Apply(); System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, screen + "_filmstrip.png"), strip.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(strip);
            foreach (Texture2D image in images) UnityEngine.Object.DestroyImmediate(image);
        }

        private GameObject BuildFilmstripScreen(string screen)
        {
            switch (screen)
            {
                case "home": case "home_reduced_motion": return BuildFontCompareHome();
                case "battle": return BuildFontCompareBattle();
                case "shop":
                    var shop = Host("MockFilmstripShop").AddComponent<ShopPresenter>(); shop.Initialize(SaveSystem.CurrentProfile, () => { });
                    Transform packsTab = shop.CanvasObjectForTests.transform.Find("ShopV2Visuals/TabPlateV2_1");      // MT-66: open CARD PACKS, so the pack objects are on screen
                    if (packsTab != null && packsTab.GetComponent<UnityEngine.UI.Button>() != null) packsTab.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                    return shop.CanvasObjectForTests;
                case "avatar":
                    var avatar = Host("MockFilmstripAvatar").AddComponent<AvatarPresenter>(); avatar.Initialize(() => { }, null, null, null); return avatar.CanvasObjectForTests;
                case "worldmap": CaptureWorldMap(); return GameObject.Find("Cc10FrontierCanvas");
                default: return null;
            }
        }

        /// <summary>MT-67: Experiment A (the figure's sprite swapped for a solid red one: does the red block move?) and Experiment B (per frame: the canvas renderer's mesh, the shader it renders with, and every picture drawn after the figure that overlaps it). Diagnostic only: nothing asserts here.</summary>
        private string AvatarExperiments(GameObject canvasObject, string screen, int frames, float step)
        {
            var sb = new System.Text.StringBuilder("-- experiments (" + screen + ")\n");
            FigureMotionRig best = null; float bestArea = 0f;
            foreach (FigureMotionRig r in canvasObject.GetComponentsInChildren<FigureMotionRig>(true))
            {
                Rect fr = MotionShaderMaterials.ScreenRect1080(r.GetComponent<UnityEngine.UI.Graphic>());
                if (r.gameObject.activeInHierarchy && fr.width * fr.height > bestArea) { best = r; bestArea = fr.width * fr.height; }
            }
            if (best == null) return sb.Append("no active FigureMotionRig to test\n").ToString();
            var image = best.GetComponent<UnityEngine.UI.Image>();
            if (image == null) return sb.Append("the rig is not on an Image\n").ToString();

            // B: per frame
            sb.Append("B. rig image '" + image.name + "'\n");
            sb.Append(MotionShaderMaterials.DescribeCovering(image, canvasObject));
            for (int i = 0; i < frames; i++)
            {
                float t = i * step; MotionKit.SetTimeForTests(t); best.SetTimeForTests(t);
                Texture2D f = RenderFilmstripFrame(canvasObject, screen + "_expb_t" + i); UnityEngine.Object.DestroyImmediate(f);
                sb.Append("  t=" + t.ToString("0.0") + ": " + MotionShaderMaterials.DescribeMesh(image) + " | " + best.Diagnostics + "\n");
            }

            // A: a solid red sprite in place of the art
            Sprite oldSprite = image.sprite; bool oldAspect = image.preserveAspect; Color oldColor = image.color;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false); var px = new Color32[16]; for (int i = 0; i < 16; i++) px[i] = new Color32(255, 0, 0, 255); tex.SetPixels32(px); tex.Apply();
            image.sprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f)); image.preserveAspect = false; image.color = Color.white;
            var reds = new List<Texture2D>();
            for (int i = 0; i < frames; i++)
            {
                float t = i * step; MotionKit.SetTimeForTests(t); best.SetTimeForTests(t);
                reds.Add(RenderFilmstripFrame(canvasObject, screen + "_red_t" + i));
            }
            var redPercents = new List<float>();
            for (int i = 1; i < reds.Count; i++) redPercents.Add(FilmstripMetrics.PercentDifferent(reds[i - 1].GetPixels32(), reds[i].GetPixels32()));
            sb.Append("A. red block: frame pairs differ by " + string.Join(", ", redPercents.ConvertAll(p => p.ToString("0.000") + "%")) + (redPercents.Count > 0 && redPercents[0] > 0.01f ? " -> the warped mesh reaches the screen" : " -> the render never used the warped mesh for this Image") + "\n");
            foreach (Texture2D tx in reds) UnityEngine.Object.DestroyImmediate(tx);
            image.sprite = oldSprite; image.preserveAspect = oldAspect; image.color = oldColor; UnityEngine.Object.DestroyImmediate(tex); MotionKit.ClearTimeForTests();
            return sb.ToString();
        }

        private Texture2D RenderFilmstripFrame(GameObject canvasObject, string label)
        {
            Canvas canvas = canvasObject.GetComponent<Canvas>(); Assert.IsNotNull(canvas, label + " produced no Canvas");
            var camGo = Host("FilmstripCamera_" + label); Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f, 1f); cam.orthographic = true;
            var rt = new RenderTexture(W, H, 24); cam.targetTexture = rt; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f;
            // MT-66: a screen's entry fade (Avatar, Shop...) is a CanvasGroup that ticks from alpha 0 in Update, which an EditMode capture never runs: the frames were blank, so every pair differed by exactly 0.000%. Show the settled screen.
            foreach (CanvasGroup cg in canvas.GetComponentsInChildren<CanvasGroup>(true)) cg.alpha = 1f;
            Canvas.ForceUpdateCanvases(); cam.Render(); RenderTexture old = RenderTexture.active; RenderTexture.active = rt;
            Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply(); RenderTexture.active = old;
            string dir = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "artifacts", "mock_" + label.Substring(0, label.LastIndexOf("_t", System.StringComparison.Ordinal)) + "_filmstrip_work");
            System.IO.Directory.CreateDirectory(dir); System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, label + ".png"), tex.EncodeToPNG());
            cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt); return tex;
        }

        private static void CopySpecimenOutput(string letter)
        {
            string tag = System.Environment.GetEnvironmentVariable("MOCK_TAG");
            if (string.IsNullOrEmpty(tag)) tag = "work";
            string source = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "artifacts", "mock_font_specimen_capture_" + letter + "_" + tag, "font_specimen_capture_" + letter + ".png");
            string folder = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "artifacts", "font_specimen");
            System.IO.Directory.CreateDirectory(folder);
            string target = System.IO.Path.Combine(folder, "specimen_" + letter + ".png");
            if (System.IO.File.Exists(source)) System.IO.File.Copy(source, target, true);
        }

        private static GameObject BuildFontSpecimen(int set)
        {
            Canvas canvas = UISharedFoundation.CreateScreenCanvas("MockFontSpecimen_" + set, new Vector2(1920f, 1080f));
            GameObject root = canvas.gameObject;
            Image panel = new GameObject("SpecimenPanel", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            panel.transform.SetParent(root.transform, false);
            panel.rectTransform.anchorMin = Vector2.zero; panel.rectTransform.anchorMax = Vector2.one;
            panel.rectTransform.offsetMin = panel.rectTransform.offsetMax = Vector2.zero;
            panel.color = new Color(0.025f, 0.055f, 0.12f, 1f);

            Font heading, button, number, body;
            FontSet(set, out heading, out button, out number, out body);
            Color ivory = new Color(0.96f, 0.93f, 0.84f, 1f);
            Color muted = new Color(0.78f, 0.82f, 0.9f, 1f);
            Color gold = new Color(1f, 0.78f, 0.3f, 1f);
            AddSpecimenText(root.transform, "Heading", "SHOP & SUPPLIES", new Rect(96f, 72f, 820f, 62f), 40, heading, ivory, set, TextAnchor.MiddleLeft, true);
            AddSpecimenText(root.transform, "Chapter", "CHAPTER 10: THE EMPTY THRONE", new Rect(96f, 152f, 960f, 52f), 34, heading, gold, set, TextAnchor.MiddleLeft, true);
            AddSpecimenText(root.transform, "PanelHeader", "Scout Cache", new Rect(96f, 254f, 560f, 48f), 30, heading, ivory, set, TextAnchor.MiddleLeft, true);
            AddSpecimenText(root.transform, "Buttons", "PLAY                 BUY 800", new Rect(96f, 338f, 760f, 52f), 28, button, ivory, set, TextAnchor.MiddleLeft, true);
            AddSpecimenText(root.transform, "Numbers", "128K   1,658   99/100   50.1K", new Rect(96f, 430f, 900f, 46f), 26, number, gold, set, TextAnchor.MiddleLeft, true);
            AddSpecimenText(root.transform, "CardName", "Dragon Queen", new Rect(96f, 526f, 520f, 42f), 24, body, ivory, set, TextAnchor.MiddleLeft, true);
            AddSpecimenText(root.transform, "Stats", "ATK 12  HP 12", new Rect(96f, 590f, 420f, 38f), 22, number, muted, set, TextAnchor.MiddleLeft, true);
            AddSpecimenText(root.transform, "Body", "This cache contains randomized virtual items. Tap Odds & Contents to view the probability of every reward.", new Rect(96f, 660f, 920f, 82f), 22, body, muted, set, TextAnchor.UpperLeft, false);
            AddSpecimenText(root.transform, "Japanese", "ショップ ・ 補給品 ・ ガチャの確率", new Rect(1080f, 254f, 700f, 44f), 22, body, ivory, set, TextAnchor.MiddleLeft, false);
            AddSpecimenText(root.transform, "Korean", "상점 · 보급품 · 확률 보기", new Rect(1080f, 326f, 700f, 44f), 22, body, ivory, set, TextAnchor.MiddleLeft, false);
            AddSpecimenText(root.transform, "German", "Schätze der Königin: Größe & Maße", new Rect(1080f, 398f, 700f, 44f), 22, body, ivory, set, TextAnchor.MiddleLeft, false);
            AddSpecimenText(root.transform, "SetLabel", SetName(set), new Rect(1080f, 760f, 700f, 56f), 28, heading, gold, set, TextAnchor.MiddleCenter, true);
            return root;
        }

        private static void FontSet(int set, out Font heading, out Font button, out Font number, out Font body)
        {
            heading = set switch
            {
                0 => HomeArtBoundLayout.CinzelBold(),
                1 => Resources.Load<Font>("Fonts/Candidates/CinzelDecorative/CinzelDecorative-Bold"),
                2 => Resources.Load<Font>("Fonts/Candidates/MarcellusSC/MarcellusSC-Regular"),
                3 => Resources.Load<Font>("Fonts/Candidates/CormorantSC/CormorantSC-Bold"),
                _ => Resources.Load<Font>("Fonts/Candidates/Metamorphous/Metamorphous-Regular")
            } ?? HomeArtBoundLayout.CinzelBold();
            button = set == 0 ? BodyFont.SemiBold() : Resources.Load<Font>("Fonts/Candidates/LilitaOne/LilitaOne-Regular");
            number = set == 0 ? BodyFont.SemiBold() : Resources.Load<Font>("Fonts/Candidates/Inter/Inter-SemiBold");
            body = set == 0 ? BodyFont.Regular() : Resources.Load<Font>("Fonts/Candidates/Inter/Inter-Regular");
            button = button ?? BodyFont.SemiBold(); number = number ?? BodyFont.SemiBold(); body = body ?? BodyFont.Regular();
        }

        private static string SetName(int set) => set switch
        {
            0 => "A  Cinzel + Source Sans",
            1 => "B  Cinzel Decorative + Lilita One + Inter",
            2 => "C  Marcellus SC + Inter",
            3 => "D  Cormorant SC + Lilita One + Inter",
            _ => "E  Metamorphous + Lilita One + Inter"
        };

        private static Text AddSpecimenText(Transform parent, string name, string value, Rect rect, int size, Font font, Color color, int set, TextAnchor anchor, bool bold)
        {
            Text text = UISharedFoundation.CreateText(parent, name, value, UITextRole.Body, anchor, color, bold, new Vector2(rect.width, rect.height));
            text.font = font; text.fontSize = size; text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.raycastTarget = false; text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Truncate;
            text.rectTransform.anchorMin = new Vector2(0f, 1f); text.rectTransform.anchorMax = new Vector2(0f, 1f);
            text.rectTransform.pivot = new Vector2(0f, 1f); text.rectTransform.anchoredPosition = new Vector2(rect.x, -rect.y);
            text.rectTransform.sizeDelta = new Vector2(rect.width, rect.height);
            if (set > 0)
            {
                Outline outline = text.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0.04f, 0.03f, 0.06f, 0.92f); outline.effectDistance = new Vector2(2f, -2f);
                Shadow shadow = text.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0.02f, 0.02f, 0.03f, 0.75f); shadow.effectDistance = new Vector2(1f, -1f);
            }
            return text;
        }

        private GameObject BuildFontCompareHome()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var home = Host("MockFontCompareHome").AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests(); home.RedirectHomeHubForTests();
            return GameObject.Find("EmpireCanvas");
        }

        private GameObject BuildFontCompareBattle()
        {
            var b = SpawnBattle(10, 20);
            b.Battle.PlayerState.Resource = 60;
            PlaceDemoLineup(b, 4);
            b.ForceStageBoardForTests = true;
            b.ForceEnemyRevealForTests = true;
            b.RefreshAllForTests();
            b.ApplyStageBackdropForTests("3-14");
            return GameObject.Find("Canvas");
        }

        private static void ApplyFontSet(GameObject root, int set)
        {
            if (root == null) return;
            Font heading = set switch
            {
                0 => HomeArtBoundLayout.CinzelBold(),
                1 => Resources.Load<Font>("Fonts/CinzelDecorative"),
                2 => Resources.Load<Font>("Fonts/MarcellusSC"),
                3 => Resources.Load<Font>("Fonts/CormorantSC"),
                _ => Resources.Load<Font>("Fonts/Metamorphous"),
            } ?? HomeArtBoundLayout.CinzelBold();
            Font fantasyButton = set == 1 || set == 3 || set == 4 ? Resources.Load<Font>("Fonts/LilitaOne") : null;
            Font body = set == 0 ? BodyFont.Regular() : Resources.Load<Font>("Fonts/Inter") ?? BodyFont.Regular();
            foreach (UnityEngine.UI.Text text in root.GetComponentsInChildren<UnityEngine.UI.Text>(true))
            {
                if (text == null) continue;
                bool number = text.text != null && text.text.Length > 0 &&
                    System.Text.RegularExpressions.Regex.IsMatch(text.text, @"^[\s$€£+\-0-9,./:%]+$");
                bool large = text.fontSize >= 30 || text.name.IndexOf("title", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    text.name.IndexOf("header", System.StringComparison.OrdinalIgnoreCase) >= 0;
                bool button = text.name.IndexOf("button", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    text.name.IndexOf("btn", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (text.transform.parent != null && text.transform.parent.name.IndexOf("button", System.StringComparison.OrdinalIgnoreCase) >= 0);
                text.font = large ? heading : ((button || number) && fantasyButton != null ? fantasyButton : body);
                if (set > 0 && (large || button || number))
                {
                    var outline = text.GetComponent<UnityEngine.UI.Outline>() ?? text.gameObject.AddComponent<UnityEngine.UI.Outline>();
                    outline.effectColor = new Color(0.04f, 0.03f, 0.06f, 0.92f); outline.effectDistance = new Vector2(2f, -2f);
                    var shadow = text.GetComponent<UnityEngine.UI.Shadow>() ?? text.gameObject.AddComponent<UnityEngine.UI.Shadow>();
                    shadow.effectColor = new Color(0.02f, 0.02f, 0.03f, 0.75f); shadow.effectDistance = new Vector2(1f, -1f);
                }
            }
        }

        [Test]
        public void CaptureWhShopPacks()
        {
            var shop = Host("MockWhShopPacks").AddComponent<ShopPresenter>();
            shop.Initialize(SaveSystem.CurrentProfile, onBackToHome: () => { });
            Capture("shop_packs", shop.CanvasObjectForTests);
        }

        [Test]
        public void CaptureWhWorldMap()
        {
            // Reuse the existing deterministic demo World Map fixture; this wrapper gives WH a
            // room-owned capture name without duplicating the gateway fixture.
            CaptureWorldMap();
        }

        [Test]
        public void CaptureWhShopGems()
        {
            var p = Host("MockWhShopGems").AddComponent<ShopGemsPresenter>(); p.Initialize(); Capture("shop_gems", p.CanvasObjectForTests);
        }

        [Test]
        public void CaptureWhGuildSocialActions()
        {
            var p = Host("MockWhGuildSocialActions").AddComponent<GuildSocialActionsPresenter>(); p.Initialize(); Capture("guild_social_actions", p.CanvasObjectForTests);
        }

        [Test]
        public void CaptureWhMailInbox()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var p = Host("MockWhMailInbox").AddComponent<MailInboxPresenter>(); p.Initialize(() => { }, new MyriadOfDragons.Frontier.MailClient(new MockProofMailGateway()));
            Capture("mail_inbox", p.CanvasObjectForTests);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureWhConfirmDestructive()
        {
            Canvas c = UISharedFoundation.CreateScreenCanvas("MockWhConfirmDestructive", new Vector2(1920, 1080));
            ConfirmModal.Show(c.transform, "Leave guild?", "You will lose access to guild features.", "LEAVE", "CANCEL", () => { }, null, true);
            Capture("confirm_destructive", c.gameObject);
        }

        [Test]
        public void CaptureWhConfirmSuccess()
        {
            Canvas c = UISharedFoundation.CreateScreenCanvas("MockWhConfirmSuccess", new Vector2(1920, 1080));
            ConfirmModal.Show(c.transform, "Reward claimed", "Your expedition rewards were added to your wallet.", "CONTINUE", "CLOSE", () => { }, null, false);
            Capture("confirm_success", c.gameObject);
        }

        private GameObject CaptureWhEmpty(string name, EmptyStateKind kind, string title, string body, string art, string file)
        {
            Canvas c = UISharedFoundation.CreateScreenCanvas("MockWhEmpty_" + name, new Vector2(1920, 1080));
            RectTransform region = new GameObject("EmptyRegion", typeof(RectTransform)).GetComponent<RectTransform>();
            region.SetParent(c.transform, false); UISharedFoundation.StretchFull(region);
            UIEmptyState.Build(region, kind, StringTable.T("empty." + name + ".title", title), StringTable.T("empty." + name + ".body", body), null, null, null, art);
            Capture(file, c.gameObject); return c.gameObject;
        }
        [Test] public void CaptureWhEmptyMail() => CaptureWhEmpty("mail", EmptyStateKind.Waiting, "MAIL", "Your inbox is clear.", UIEmptyState.IllustrationNoMail, "empty_mail");
        [Test] public void CaptureWhEmptyFriends() => CaptureWhEmpty("friends", EmptyStateKind.Actionable, "FRIENDS", "Search for a friend to get started.", UIEmptyState.IllustrationNoFriends, "empty_friends");
        [Test] public void CaptureWhEmptyGuild() => CaptureWhEmpty("guild", EmptyStateKind.Actionable, "GUILD", "Create or join a guild to continue.", UIEmptyState.IllustrationNoGuild, "empty_guild");
        [Test] public void CaptureWhEmptySearch() => CaptureWhEmpty("search", EmptyStateKind.Waiting, "SEARCH", "No results match this search.", UIEmptyState.IllustrationCollectionFilter, "empty_search");
        [Test] public void CaptureWhEmptyBlocked() => CaptureWhEmpty("blocked", EmptyStateKind.Locked, "BLOCKED", "Blocked players will appear here.", "UI/EmptyStatesV1/pieces/Empty_Blocked", "empty_blocked");

        [Test]
        public void CaptureWhSettingsLanguages()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var s = Host("MockWhSettingsLanguages").AddComponent<SettingsPresenter>();
            s.Initialize(() => { }, null, () => { });
            Capture("settings_languages", s.CanvasObjectForTests);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureWhSettingsGerman()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var s = Host("MockWhSettingsGerman").AddComponent<SettingsPresenter>();
            s.Initialize(() => { }, null, () => { });
            s.SelectLanguageForTests("de");
            Capture("settings_german", s.CanvasObjectForTests);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        private void CaptureWhLocalization(string code, string tag)
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            StringTable.SetLanguage(code);

            var settings = Host("MockWhLocSettings_" + tag).AddComponent<SettingsPresenter>();
            settings.Initialize(() => { }, null, () => { });
            Capture("loc_" + tag + "_settings", settings.CanvasObjectForTests);

            GiveOwnedCards();
            var lineup = Host("MockWhLocLineup_" + tag).AddComponent<DeckBuilderPresenter>();
            lineup.Initialize(onBackToHome: () => { }, startOnFormation: true);
            Capture("loc_" + tag + "_lineup", GameObject.Find("DeckBuilderCanvas"));

            var delete = DeleteAccountFlow.Show(Host("MockWhLocDelete_" + tag), null);
            Capture("loc_" + tag + "_delete", GameObject.Find("DeleteAccountCanvas"));

            Canvas vanguardCanvas = UISharedFoundation.CreateScreenCanvas("MockWhLocVanguard_" + tag, new Vector2(1920, 1080));
            _spawned.Add(vanguardCanvas.gameObject);
            var tabs = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(FieldOperationsHubKit.Tiles, t => (t.Label, (UnityEngine.Events.UnityAction)(() => { }))));
            ActivitiesHubRevisedKit.Build(vanguardCanvas.transform, tabs, a => a(), l => string.Empty);
            UiBackButton.Create(vanguardCanvas.transform, () => { });
            Capture("loc_" + tag + "_vanguard", vanguardCanvas.gameObject);

            StringTable.SetLanguage("en");
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test] public void WhLoc_ja() => CaptureWhLocalization("ja", "ja");
        [Test] public void WhLoc_de() => CaptureWhLocalization("de", "de");
        [Test] public void WhLoc_ptBR() => CaptureWhLocalization("pt-BR", "ptBR");

        private void CaptureTutorial(TutorialPointerOverlay.Step step, string name)
        {
            GameObject host = Host("MockWhTutorial_" + name);
            GameObject canvas = TutorialPointerOverlay.Show(host.transform, step, new Rect(640, 300, 420, 240), () => { }, () => { });
            Capture("tutorial_" + name.ToLowerInvariant(), canvas);
        }
        [Test] public void CaptureWhTutorialHome() => CaptureTutorial(TutorialPointerOverlay.Step.Home, "Home");
        [Test] public void CaptureWhTutorialCampaign() => CaptureTutorial(TutorialPointerOverlay.Step.Campaign, "Campaign");
        [Test] public void CaptureWhTutorialBattleFormation() => CaptureTutorial(TutorialPointerOverlay.Step.BattleFormation, "BattleFormation");
        [Test] public void CaptureWhTutorialBattleCombat() => CaptureTutorial(TutorialPointerOverlay.Step.BattleCombat, "BattleCombat");
        [Test] public void CaptureWhTutorialResult() => CaptureTutorial(TutorialPointerOverlay.Step.Result, "Result");
        [Test] public void CaptureWhTutorialDeck() => CaptureTutorial(TutorialPointerOverlay.Step.Deck, "Deck");
        [Test] public void CaptureWhTutorialShop() => CaptureTutorial(TutorialPointerOverlay.Step.Shop, "Shop");
        [Test] public void CaptureWhTutorialEmpire() => CaptureTutorial(TutorialPointerOverlay.Step.Empire, "Empire");

        private Cc10FrontierPresenter BuildWhFrontier(string hostName, string section)
        {
            var snap = new Cc10FrontierSnapshot { success = true, serverUtcMs = 1000, stateVersion = 1,
                phases = new[] { new Cc10PhaseDto { phase = Cc10MapPhase.HomeOutpost, unlocked = true } },
                tavern = new Cc10TavernDto { level = 3, activeMissionSlots = 3 },
                missions = new[]
                {
                    new Cc10MissionDto { missionId = "WH Mission Front", type = Cc10MissionType.NpcPatrol, status = Cc10MissionStatus.Active, spotId = "Front", nodeId = "Stormwatch", readyUtcMs = 11000, demoPowerRequirement = 1000, demoHeroesMin = 1, demoHeroesMax = 3, demoStaminaCost = 10, demoDurationMinutes = 30, demoDailyAttempts = 3, demoRewardGold = 300, demoRewardMaterials = 200, demoRewardStamina = 5 },
                    new Cc10MissionDto { missionId = "WH Mission Middle", type = Cc10MissionType.RelicRescue, status = Cc10MissionStatus.Completed, spotId = "Middle", nodeId = "Glenhollow", readyUtcMs = 900, demoPowerRequirement = 1000, demoHeroesMin = 1, demoHeroesMax = 3, demoStaminaCost = 10, demoDurationMinutes = 45, demoDailyAttempts = 3, demoRewardGold = 450, demoRewardMaterials = 260, demoRewardStamina = 5 },
                    new Cc10MissionDto { missionId = "WH Mission Back", type = Cc10MissionType.VeinConvoy, status = Cc10MissionStatus.Active, spotId = "Back", nodeId = "Ravenford", readyUtcMs = 11000, demoPowerRequirement = 1000, demoHeroesMin = 1, demoHeroesMax = 3, demoStaminaCost = 10, demoDurationMinutes = 60, demoDailyAttempts = 3, demoRewardGold = 600, demoRewardMaterials = 400, demoRewardStamina = 5 },
                },
                journal = new[]
                {
                    new Cc10JournalEntryDto { serverUtcMs = 950, kind = "Success", entityId = "NPC Patrol" },
                    new Cc10JournalEntryDto { serverUtcMs = 940, kind = "Success", entityId = "Relic Rescue" },
                    new Cc10JournalEntryDto { serverUtcMs = 930, kind = "Failed", entityId = "Vein Convoy" },
                    new Cc10JournalEntryDto { serverUtcMs = 920, kind = "Success", entityId = "NPC Patrol" },
                    new Cc10JournalEntryDto { serverUtcMs = 910, kind = "Success", entityId = "Relic Rescue" },
                },
                gold = new Cc10GoldLedgerDto { cap = 10000, remaining = 8500 },
                cargo = new[]
                {
                    new Cc10CargoDto { cargoId = "Convoy Alpha", status = Cc10CargoStatus.Accepted, targetNodeId = "Stormwatch", haulGold = 300, haulMaterials = 200 },
                    new Cc10CargoDto { cargoId = "Convoy Beta", status = Cc10CargoStatus.Active, targetNodeId = "Glenhollow", arriveUtcMs = 19000, haulGold = 450, haulMaterials = 260 },
                    new Cc10CargoDto { cargoId = "Convoy Gamma", status = Cc10CargoStatus.Delivered, targetNodeId = "Ravenford", haulGold = 600, haulMaterials = 400 },
                } };
            var client = new Cc10FrontierClient(new MapGateway { Snap = snap }, new Cc10ServerClock(() => 1000));
            Assert.IsTrue(client.RefreshAsync().GetAwaiter().GetResult());
            var presenter = Host(hostName).AddComponent<Cc10FrontierPresenter>();
            presenter.Initialize(() => { }, client);
            presenter.SelectSection(section);
            return presenter;
        }

        [Test]
        public void CaptureCc10ReducedPair()      // CR-296 (2): a real CC10 screen (Tavern, Rankings) with Reduced Motion off and on
        {
            foreach (string sec in new[] { Cc10SystemId.Tavern, Cc10SystemId.IndividualRankings })
                foreach (bool reduced in new[] { false, true })
                {
                    MotionPolicy.ReduceMotion = reduced;
                    var presenter = BuildWhFrontier("MockCc10" + sec + reduced, sec);
                    Capture("cc10_" + sec.ToLowerInvariant() + (reduced ? "_reduced" : "_normal"), presenter.Root.GetComponentInParent<Canvas>().gameObject);
                    MotionPolicy.ReduceMotion = false;
                }
        }

        [Test]
        public void CaptureWhTavern()
        {
            var presenter = BuildWhFrontier("MockWhTavern", Cc10SystemId.Tavern);
            Capture("tavern", presenter.Root.GetComponentInParent<Canvas>().gameObject);
        }

        [Test]
        public void CaptureWhMissions()
        {
            var presenter = BuildWhFrontier("MockWhMissions", Cc10SystemId.Missions);
            Capture("missions", presenter.Root.GetComponentInParent<Canvas>().gameObject);
        }

        [Test]
        public void CaptureWhCargo()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var presenter = BuildWhFrontier("MockWhCargo", Cc10SystemId.Cargo);
            Capture("cargo", presenter.Root.GetComponentInParent<Canvas>().gameObject);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureWhActivitiesHub()
        {
            Canvas canvas = UISharedFoundation.CreateScreenCanvas("MockWhActivitiesHub", new Vector2(1920, 1080));
            _spawned.Add(canvas.gameObject);
            var tabs = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(FieldOperationsHubKit.Tiles, t => (t.Label, (UnityEngine.Events.UnityAction)(() => { }))));
            ActivitiesHubRevisedKit.Build(canvas.transform, tabs, a => a(), l => string.Empty);
            Capture("activities_hub", canvas.gameObject);
        }

        [Test] public void CaptureWhQuestsHub() => CaptureQuests();

        [Test]
        public void CaptureWhFrontierHubTabs()
        {
            var presenter = BuildWhFrontier("MockWhFrontierHubTabs", Cc10SystemId.Tavern);
            Capture("frontier_hub_tabs", presenter.Root.GetComponentInParent<Canvas>().gameObject);
        }

        [Test]
        public void CaptureWhCampaignLevelOne()
        {
            var campaign = Host("MockWhCampaignLevelOne").AddComponent<CampaignMapPresenter>();
            campaign.Initialize(() => { }, _ => CampaignLaunchOutcome.BlockedInvalidConfig);
            campaign.OpenChapterViewForTests(1);
            Capture("campaign_level1", campaign.CanvasObjectForTests);
        }

        [Test]
        public void CaptureWhCampaignLevelTwo()
        {
            var campaign = Host("MockWhCampaignLevelTwo").AddComponent<CampaignMapPresenter>();
            campaign.Initialize(() => { }, _ => CampaignLaunchOutcome.BlockedInvalidConfig);
            campaign.OpenChapterViewForTests(1);
            campaign.OpenBigStagePanelForTests(0, "1-1");
            Capture("campaign_level2", campaign.CanvasObjectForTests);
        }

        [Test]
        public void CaptureWhStoryDialogue()
        {
            var story = StoryOverlayPresenter.CreateForTests(StoryDatabase.GetSequence("1-1_pre"), () => { });
            Capture("story_dialogue", story.CanvasObjectForTests);
        }

        [Test]
        public void CaptureWhWarRoomPicker()
        {
            if (CardDatabase.Instance == null)
            {
                var db = Host("MockWhWarRoomDb").AddComponent<CardDatabase>();
                db.Initialize();
            }
            var warRoom = Host("MockWhWarRoomPicker").AddComponent<TacticalPuzzlePresenter>();
            warRoom.Initialize(TacticalPuzzleLibrary.AvailablePuzzles(), () => { });
            Capture("warroom_picker_wh", warRoom.CanvasObjectForTests);
        }

        [Test]
        public void CaptureWhWarRoomPuzzle()
        {
            if (CardDatabase.Instance == null)
            {
                var db = Host("MockWhWarRoomPuzzleDb").AddComponent<CardDatabase>();
                db.Initialize();
            }
            var warRoom = Host("MockWhWarRoomPuzzle").AddComponent<TacticalPuzzlePresenter>();
            warRoom.Initialize(TacticalPuzzleLibrary.AvailablePuzzles(), () => { });
            // Slot 0 is the empty tutorial record in the live catalog. Use the first authored
            // puzzle with player-board units so the proof image exercises the real unit art path.
            var puzzles = TacticalPuzzleLibrary.AvailablePuzzles();
            bool opened = false;
            for (int i = 0; i < puzzles.Count && !opened; i++)
            {
                if (puzzles[i] == null || puzzles[i].PlayerBoard == null || puzzles[i].PlayerBoard.Count == 0) continue;
                opened = warRoom.OpenSlotForTests(i);
            }
            Assert.IsTrue(opened, "War Room unit puzzle did not open");
            Capture("warroom_puzzle_wh", warRoom.CanvasObjectForTests);
        }
    }
}

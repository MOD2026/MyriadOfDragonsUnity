using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using MyriadOfDragons.Account;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-420: a scripted walk through the first ten minutes of a BRAND-NEW profile (clean save folder, nothing answered): privacy choices, the Landing, the login Welcome, the date of birth (provider path),
    /// Home, the tutorial story, a first battle and its result, the first Empire visit, the first Shop visit. Every step is captured at 1920x1080 into artifacts/ftue_captures/ (NN_name.png) with a text
    /// dump (NN_name.txt: every visible string and every enabled button) and a findings file (jargon, "unavailable/DEMO" wording, dead ends, steps that could not be reached). EditMode only: it never reaches a
    /// release build. Run through tools/cc13_capture_all.ps1 -Ftue (filter MockProofCapture.FtueWalk).
    /// </summary>
    public partial class MockProofCapture
    {
        private sealed class FtueFakeClient : IAccountAuthClient
        {
            public Task LinkAsync(AccountProvider p, string token, bool force) => Task.CompletedTask;
            public Task SignInAsync(AccountProvider p, string token) => Task.CompletedTask;
            public Task UnlinkAsync(AccountProvider p) => Task.CompletedTask;
            public Task DeleteAccountAsync() => Task.CompletedTask;
        }

        private sealed class FtueFakeTokens : IProviderTokenSource
        {
            public Task<ProviderToken> GetTokenAsync(AccountProvider p) => Task.FromResult(ProviderToken.Ok("tok"));
        }

        private static readonly string[] FtueJargon =
        {
            "Muster", "Pity", "Clash", "Sigil", "Warband", "Legion", "Cache", "Realm", "Loadout", "Permit", "Resource", "Lane", "Cohort", "Wardens", "Evolution", "Burn", "Notches", "Overflow",
            "Stamina", "Energy", "Cooldown", "Synergy", "Reinforcement", "Territory", "Convoy", "Frontier", "Ashfall", "Sacrifice", "Forge Credit", "Market Credits"
        };

        private static string FtueDir() { string d = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "ftue_captures"); Directory.CreateDirectory(d); return d; }
        private static void FtueNote(string line) { File.AppendAllText(Path.Combine(FtueDir(), "findings.txt"), line + Environment.NewLine); }

        private static Transform FtueDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { Transform f = FtueDeep(c, name); if (f != null) return f; }
            return null;
        }

        private static void FtuePress(string canvasName, string button)
        {
            GameObject c = GameObject.Find(canvasName);
            Assert.IsNotNull(c, canvasName);
            Transform b = FtueDeep(c.transform, button);
            Assert.IsNotNull(b, canvasName + "/" + button);
            b.GetComponent<Button>().onClick.Invoke();
        }

        /// <summary>Capture a step (PNG + text dump) and scan its strings for jargon, placeholder wording and dead ends.</summary>
        private void FtueShot(string nn, string name, GameObject canvas, float secondsSoFar)
        {
            string stem = nn + "_" + name;
            if (canvas == null) { FtueNote(stem + ": NOT REACHED (no canvas)"); return; }
            try { Capture("ftue_" + name, canvas); }
            catch (AssertionException e) { FtueNote(stem + " layout: " + e.Message.Replace("\n", " / ")); }
            string png = Path.Combine(OutDir("ftue_" + name), "ftue_" + name + ".png");
            if (File.Exists(png)) File.Copy(png, Path.Combine(FtueDir(), stem + ".png"), true);
            var sb = new StringBuilder(); int buttons = 0;
            foreach (Text t in canvas.GetComponentsInChildren<Text>(false))
            {
                if (t == null || !t.gameObject.activeInHierarchy || string.IsNullOrWhiteSpace(t.text)) continue;
                sb.AppendLine("T " + t.name + ": " + t.text.Replace("\n", " / "));
                if (PlaceholderWords.IsMatch(t.text)) FtueNote(stem + " PLACEHOLDER WORDING " + t.name + ": \"" + t.text.Replace("\n", " / ") + "\"");
                foreach (string j in FtueJargon) if (t.text.IndexOf(j, StringComparison.OrdinalIgnoreCase) >= 0) FtueNote(stem + " jargon [" + j + "] in " + t.name + ": \"" + t.text.Replace("\n", " / ") + "\"");
            }
            foreach (Button b in canvas.GetComponentsInChildren<Button>(false))
                if (b.isActiveAndEnabled) { buttons++; sb.AppendLine("B " + b.name + (b.interactable ? "" : " (disabled)")); }
            if (buttons == 0) FtueNote(stem + " DEAD END: no enabled button on this screen");
            File.WriteAllText(Path.Combine(FtueDir(), stem + ".txt"), sb.ToString());
            File.AppendAllText(Path.Combine(FtueDir(), "timeline.txt"), stem + " ~" + secondsSoFar.ToString("0") + "s" + Environment.NewLine);
        }

        private void FtueStep(string label, Action a)
        {
            try { a(); }
            catch (Exception e) { FtueNote(label + ": STEP FAILED: " + e.GetType().Name + ": " + e.Message.Replace("\n", " / ") + " @ " + e.StackTrace.Replace("\n", " | ")); }
        }

        [Test]
        public void FtueWalk()
        {
            string dir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsFtue_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            foreach (string f in new[] { "findings.txt", "timeline.txt" }) { string p = Path.Combine(FtueDir(), f); if (File.Exists(p)) File.Delete(p); }
            SaveSystem.OverrideRootDirectoryForTests(dir); SaveSystem.ResetCurrentProfileForTests();
            ConsentStore.OverridePathForTests(Path.Combine(dir, "consent.json"));
            StartupConsent.ClearForTests(); AgeGate.ClearForTests(); LoginFlow.ClearGuestChosenForTests();
            GameObject host = Host("FtueHost");
            StartupSoftLandingPresenter landing = null;
            try
            {
                FtueStep("01 consent", () =>
                {
                    ConsentPresenter.Show(host, () => { }, false, "DE");
                    FtueShot("01", "consent", GameObject.Find(ConsentPresenter.CanvasName), 5);
                    FtuePress(ConsentPresenter.CanvasName, "Btn_Accept");
                });
                FtueStep("02 landing", () =>
                {
                    landing = host.AddComponent<StartupSoftLandingPresenter>(); landing.Initialize();
                    FtueShot("02", "landing", GameObject.Find(StartupSoftLandingPresenter.CanvasName), 10);
                });
                FtueStep("03 welcome", () =>
                {
                    var offered = AccountProviderPolicy.Offered(AccountPlatform.Android, new ProviderAvailability { google = true });
                    LoginFlowController.Begin(host, offered, new FtueFakeClient(), new FtueFakeTokens(), () => { });
                    FtueShot("03", "welcome", GameObject.Find(LoginWelcomePresenter.CanvasName), 15);
                });
                FtueStep("04 age", () =>
                {
                    FtuePress(LoginWelcomePresenter.CanvasName, "Btn_" + AccountProvider.Google);
                    FtueShot("04", "age", GameObject.Find(LoginCreateAccountPresenter.CanvasName), 30);
                    GameObject create = GameObject.Find(LoginCreateAccountPresenter.CanvasName);
                    FtueDeep(create.transform, "MonthField").GetComponent<InputField>().text = "06";
                    FtueDeep(create.transform, "YearField").GetComponent<InputField>().text = "1990";
                    FtuePress(LoginCreateAccountPresenter.CanvasName, "TermsCheck");
                    FtuePress(LoginCreateAccountPresenter.CanvasName, "Btn_CreateAccount");
                });
                FtueStep("05 home", () =>
                {
                    landing.PressContinueForTests();
                    HomePagePresenter home = host.GetComponent<HomePagePresenter>();
                    Assert.IsNotNull(home, "Home was not built");
                    home.BuildHomePageUIForTests();
                    FtueShot("05", "home", home.HomeCanvasObjectForTests, 40);
                    home.StartTutorialForTests();
                });
                FtueStep("06 tutorial story", () =>
                {
                    GameObject story = GameObject.Find("StoryCanvas");
                    FtueNote("06 tutorial story: last played sequence id = " + MyriadOfDragons.Story.StoryOverlayPresenter.LastPlayedSequenceIdForTests);
                    FtueShot("06", "story", story, 60);
                });
                FtueStep("07 first battle", () =>
                {
                    var dbGo = Host("FtueDb"); dbGo.AddComponent<CardDatabase>().Initialize();
                    var go = Host("FtueBattle"); var b = go.AddComponent<GameBootstrap>(); b.Initialize();
                    foreach (string n in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                        foreach (GameObject c in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                            if (c.name == n && !_spawned.Contains(c)) _spawned.Add(c);
                    b.StartApprovedTutorialBattle(false);      // the first battle of a new player is the guided tutorial battle
                    FtueNote("07 first battle: phase after start = " + b.Battle.Phase + ", player cards in lanes = " + (b.Battle.PlayerState.Lanes[Lane.Front].Cards.Count + b.Battle.PlayerState.Lanes[Lane.Middle].Cards.Count + b.Battle.PlayerState.Lanes[Lane.Back].Cards.Count));
                    for (int i = 0; i < 3; i++) b.AdvanceTickWithFeedbackForTests();
                    FtueShot("07", "battle", GameObject.Find("Canvas"), 120);
                    b.Battle.EnemyState.AvatarHealth = 1;
                    int guard = 0;
                    while (b.Battle.Phase == BattlePhase.Combat && guard++ < BattleController.MaxCombatTicks) b.Battle.AdvanceCombatTick();
                    FtueNote("07 first battle: phase at the end = " + b.Battle.Phase + ", result overlay up = " + b.ResultOverlayActiveForTests + ", text = \"" + b.ResultTextForTests + "\"");
                    FtueShot("08", "result", GameObject.Find("Canvas"), 180);
                });
                FtueStep("09 empire", () =>
                {
                    var empire = Host("FtueEmpire").AddComponent<EmpirePresenter>();
                    EmpirePresenter.OpenAsHome = true;
                    empire.Initialize(onBackToHome: () => { });
                    if (empire.LivingSceneForTests != null) empire.LivingSceneForTests.TickWalkersForTests(8f);
                    FtueShot("09", "empire", empire.CanvasObjectForTests, 240);
                });
                FtueStep("10 shop", () =>
                {
                    var shop = Host("FtueShop").AddComponent<ShopPresenter>();
                    shop.Initialize(SaveSystem.CurrentProfile, onBackToHome: () => { });
                    FtueShot("10", "shop", shop.CanvasObjectForTests, 300);
                });
            }
            finally
            {
                EmpirePresenter.OpenAsHome = false;
                foreach (string name in new[] { ConsentPresenter.CanvasName, StartupSoftLandingPresenter.CanvasName, LoginWelcomePresenter.CanvasName, LoginCreateAccountPresenter.CanvasName, LoginRestrictedPresenter.CanvasName })
                { GameObject g = GameObject.Find(name); if (g != null) UnityEngine.Object.DestroyImmediate(g); }
                ConsentStore.OverridePathForTests(null); StartupConsent.ClearForTests(); AgeGate.ClearForTests(); LoginFlow.ClearGuestChosenForTests();
                SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
                try { Directory.Delete(dir, true); } catch (IOException) { }
            }
        }
    }
}

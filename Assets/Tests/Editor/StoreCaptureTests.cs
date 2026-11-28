using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Metagame.DemoData;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-415: the capture-only populated state for the store listing. It lives in the EditMode test assembly, so it can never reach a release build (no flag, no hook in a player).
    /// <see cref="StoreCaptureSeed.Build"/> = the review profile (full collection, saved deck) lifted to: Avatar level 25 with a full spell loadout, Chapter 3 reached (chapters 1-2 cleared), a
    /// rich collection (copies, card levels, evolution steps), buildings at mixed levels, gold and gems in the range of a month-one player. Eight tests render the screens the listing shows into
    /// artifacts/store_captures/ (1920x1080) and write a strings report; run through tools/cc13_capture_all.ps1 -Tag store (see StoreCaptureFilter there).
    /// </summary>
    public static class StoreCaptureSeed
    {
        public const int AvatarLevel = 25, ChapterReached = 3, ClearedChapters = 2;
        public static readonly string[] SixSpells = { "firestorm", "mend", "war_cry", "divine_bolt", "stonewall", "leyline_draw" };      // one per effect type, so all six slots fill

        public static PlayerProfile Build()
        {
            PlayerProfile p = DemoReviewProfile.Build();
            p.playerName = "Aria"; p.level = p.avatarLevel = AvatarLevel;
            p.gold = 386400; p.gems = 2480; p.constructionMaterials = 214000;      // enough for the next upgrades, so no building reads as locked for lack of resources p.stamina = 87; p.maxStamina = 100;

            var unlocked = new List<string>(); var claimed = new List<string>(); int ch3 = 0;
            foreach (CampaignStageData s in CampaignMapPresenter.GetAllStagesForTests())
            {
                int dash = s.stageId.IndexOf('-');
                if (dash <= 0 || !int.TryParse(s.stageId.Substring(0, dash), out int chapter) || chapter > ChapterReached) continue;
                unlocked.Add(s.stageId);
                if (chapter <= ClearedChapters || (chapter == ChapterReached && ++ch3 <= 6)) claimed.Add(s.stageId);      // chapter 3 half cleared
            }
            p.unlockedStageIds = unlocked; p.claimedStageRewardIds = claimed;

            p.gateLevel = Math.Max(PlayerEmpireData.MinimumGateLevelForChapter(ChapterReached), 7);
            p.castleLevel = Math.Max(PlayerEmpireData.MinimumCastleForGateLevel(p.gateLevel), 12);      // the Gate shows "(locked)" until Castle 15: a normal progression caption, not a placeholder
            p.barracksLevel = 1;      // 10 deck slots: the saved 10-card deck reads 10 / 10, a full deck (a higher Barracks needs a longer deck and its "locked" caption runs off the plate)
            p.storageLevel = 6; p.trainingGroundsLevel = 4; p.quarryLevel = 5; p.academyLevel = 3; p.treeOfKnowledgeLevel = 2;
            p.embassyLevel = 2; p.prisonLevel = 1; p.guildHallLevel = 3;

            for (int i = 0; i < p.cardProgression.Count; i++)      // a rich collection: duplicate copies, card levels, a few evolved cards
            {
                CardProgressionRecord r = p.cardProgression[i];
                r.copyCount = 1 + (i % 4 == 0 ? 2 : i % 5 == 0 ? 1 : 0); r.cardLevel = 1 + (i % 7); r.evolutionStep = i % 11 == 0 ? 1 : 0; r.trainingXp = (i * 37) % 400;
            }
            var catalog = AvatarSpell.CreateCatalog();
            p.ownedSpellIds = catalog.Select(s => s.Id).Distinct().ToList();
            p.equippedSpellIds = SixSpells.Where(id => p.ownedSpellIds.Contains(id)).ToList();      // the code's maximum is six slots (Avatar level 20+)
            return p;
        }
    }

    public partial class MockProofCapture
    {
        private static readonly Regex PlaceholderWords = new Regex("not available|unavailable|\bdemo\b|coming soon|placeholder|lorem|todo|n/a", RegexOptions.IgnoreCase);

        private static string StoreDir()
        {
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "store_captures"); Directory.CreateDirectory(dir); return dir;
        }

        private void SeedStoreProfile()
        {
            SaveSystem.Save(StoreCaptureSeed.Build()); SaveSystem.ResetCurrentProfileForTests();
            MyriadOfDragons.UI.ChatLineCache.Put("Guild", new[] { "Ana: rally at the gate", "Bo: scouts are out on the ridge", "Cy: thanks for the help, all!", "Dev: chapter 3 boss is down" });
        }

        /// <summary>Capture a screen with the existing harness, copy it to artifacts/store_captures/NN_name.png and list every visible string that reads as a placeholder or empty state.</summary>
        private void StoreShot(string nn, string screen, GameObject canvas)
        {
            try { Capture(screen, canvas); }
            catch (AssertionException e) { File.AppendAllText(Path.Combine(StoreDir(), "layout_findings.txt"), nn + " " + screen + ": " + e.Message + System.Environment.NewLine); }      // the harness's layer check flags layout findings after the frame is written: the frame is still the capture
            File.Copy(Path.Combine(OutDir(screen), screen + ".png"), Path.Combine(StoreDir(), nn + "_" + screen + ".png"), true);
            var sb = new System.Text.StringBuilder();
            foreach (Text t in canvas.GetComponentsInChildren<Text>(false))
            {
                if (t == null || !t.gameObject.activeInHierarchy || string.IsNullOrWhiteSpace(t.text)) continue;
                if (PlaceholderWords.IsMatch(t.text)) sb.AppendLine(nn + " " + t.name + ": \"" + t.text.Replace("\n", " / ") + "\"");
            }
            if (sb.Length > 0) File.AppendAllText(Path.Combine(StoreDir(), "strings_report.txt"), sb.ToString());
        }

        [Test] public void StoreCapture_01_Home()
        {
            SeedStoreProfile();
            var empire = Host("StoreHome").AddComponent<EmpirePresenter>();
            EmpirePresenter.OpenAsHome = true;
            empire.Initialize(onBackToHome: () => { });
            if (empire.LivingSceneForTests != null) empire.LivingSceneForTests.TickWalkersForTests(8f);
            StoreShot("01", "home", empire.CanvasObjectForTests);
        }

        [Test] public void StoreCapture_02_Campaign()
        {
            SeedStoreProfile();
            var campaign = Host("StoreCampaign").AddComponent<CampaignMapPresenter>();
            campaign.Initialize(() => { }, _ => CampaignLaunchOutcome.BlockedInvalidConfig);
            campaign.OpenChapterViewForTests(3);
            StoreShot("02", "campaign", campaign.CanvasObjectForTests);
        }

        [Test] public void StoreCapture_03_Battle()
        {
            SeedStoreProfile();
            PlayerBattleState.SetShuffleSeedForTests(298);
            var dbGo = Host("StoreBattleDb"); dbGo.AddComponent<CardDatabase>().Initialize();
            var go = Host("StoreBattle"); var b = go.AddComponent<GameBootstrap>(); b.Initialize();
            foreach (string n in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject c in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (c.name == n && !_spawned.Contains(c)) _spawned.Add(c);
            b.Battle.PlayerState.Resource = 60;
            PlaceDemoLineup(b, 6);
            b.ForceStageBoardForTests = true;
            b.StartBattleForTests();
            var defs = new List<Card>();
            foreach (Lane dl in new[] { Lane.Front, Lane.Middle, Lane.Back }) foreach (var u in b.Battle.PlayerState.Lanes[dl].Cards) if (u.Definition.SlotWeight == 1) defs.Add(u.Definition);
            int di = 0;
            foreach (Lane dl in new[] { Lane.Front, Lane.Middle, Lane.Back })
                while (b.Battle.EnemyState.Lanes[dl].Cards.Count < 2 && defs.Count > 0 && b.Battle.EnemyState.Lanes[dl].HasOpenSlot) b.Battle.EnemyState.Lanes[dl].Cards.Add(new BattleCardInstance(defs[di++ % defs.Count], false, 0, 0));
            foreach (Lane fl in new[] { Lane.Front, Lane.Middle, Lane.Back }) { foreach (var u in b.Battle.PlayerState.Lanes[fl].Cards) u.BuffMaxHealth(100); foreach (var u in b.Battle.EnemyState.Lanes[fl].Cards) u.BuffMaxHealth(100); }
            for (int i = 0; i < 3; i++) b.AdvanceTickWithFeedbackForTests();
            b.ApplyStageBackdropForTests("3-14");
            b.SpellTappedForTests(0); b.SpellTargetLanePressedForTests(Lane.Middle);      // a player spell on the enemy middle lane
            b.AdvanceTickWithFeedbackForTests();      // one more tick so the cast's feedback is on screen
            StoreShot("03", "battle", GameObject.Find("Canvas"));
        }

        [Test] public void StoreCapture_04_Deck()
        {
            SeedStoreProfile();
            var d = Host("StoreDeck").AddComponent<DeckBuilderPresenter>();
            d.Initialize(onBackToHome: () => { });
            StoreShot("04", "deck", GameObject.Find("DeckBuilderCanvas"));
        }

        [Test] public void StoreCapture_05_Shop()
        {
            SeedStoreProfile();
            var shop = Host("StoreShop").AddComponent<ShopPresenter>();
            shop.Initialize(SaveSystem.CurrentProfile, onBackToHome: () => { });
            StoreShot("05", "shop", shop.CanvasObjectForTests);
        }

        [Test] public void StoreCapture_06_Empire()
        {
            SeedStoreProfile();
            foreach (EmpireBuildingKind k in System.Enum.GetValues(typeof(EmpireBuildingKind)))
            {
                if (!EmpireBuildingRoster.Get(k).HasUpgradeLadder) continue;
                var q = EmpireUpgradeQuote.For(SaveSystem.CurrentProfile, k);
                File.AppendAllText(Path.Combine(StoreDir(), "empire_blocks.txt"), k + ": " + q.Block + " | " + q.BlockedMessage(SaveSystem.CurrentProfile.castleLevel) + System.Environment.NewLine);
            }
            var d = Host("StoreEmpireCastle").AddComponent<EmpireBuildingDetailPresenter>();      // the Empire's building sheet (Castle, level 12) over its scene
            d.Initialize(EmpireBuildingKind.Castle, () => { });
            StoreShot("06", "empire", GameObject.Find(EmpireBuildingDetailPresenter.CanvasName));
        }

        [Test] public void StoreCapture_07_Social()      // guild chat and friends: the Chat screen with the guild channel's lines
        {
            SeedStoreProfile();
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var c = Host("StoreChat").AddComponent<ChatSocialPresenter>();
            c.Initialize(() => { }, new MyriadOfDragons.Metagame.DemoData.DemoChatSocialGateway());
            SettleCanvas(c.CanvasObjectForTests);
            StoreShot("07", "social", c.CanvasObjectForTests);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test] public void StoreCapture_07b_GuildMembers()
        {
            SeedStoreProfile();
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var client = new MyriadOfDragons.Frontier.Cc10FrontierClient(new MockProofGuildGateway());
            var m = Host("StoreGuild").AddComponent<GuildHallManagementPresenter>();
            m.Initialize(onBack: () => { }, clientOrNull: client);
            client.RefreshGuildIdentityAsync().GetAwaiter().GetResult();
            client.RefreshGuildHallManagementAsync().GetAwaiter().GetResult();
            GameObject canvas = m.RootForTests.GetComponentInParent<Canvas>().gameObject;
            SettleCanvas(canvas);
            StoreShot("07b", "guild", canvas);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test] public void StoreCapture_08_Spells()
        {
            SeedStoreProfile();
            var s = Host("StoreSpells").AddComponent<SpellLoadoutPickerPresenter>();
            s.Initialize(onBack: () => { });
            StoreShot("08", "spells", GameObject.Find(SpellLoadoutPickerPresenter.CanvasName));
        }
    }
}

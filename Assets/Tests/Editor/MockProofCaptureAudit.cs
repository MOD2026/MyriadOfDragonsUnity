using System;
using System.IO;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// P2529 capture audit: one 1920x1080 PNG per owner-audit screen, copied to artifacts/audit_&lt;screen&gt;.png. Existing capture tests are reused where they already build the real presenter
    /// (the copy follows their own Capture() call); the Training Grounds detail, the Avatar summary and the Compact 1280x720 battle are built here. No assertions beyond "the screen built and rendered".
    /// </summary>
    public partial class MockProofCapture
    {
        private static void AuditCopy(string captured, string audit)
        {
            string src = Path.Combine(OutDir(captured), captured + ".png");
            Assert.IsTrue(File.Exists(src), "no capture " + src);
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts");
            Directory.CreateDirectory(dir);
            File.Copy(src, Path.Combine(dir, "audit_" + audit + ".png"), true);
        }

        /// <summary>The PNG is written before the layer check can fail a capture, so a screen with layout findings still gets its audit image.</summary>
        private static void AuditCopyIfAny(string captured, string audit)
        {
            string src = Path.Combine(OutDir(captured), captured + ".png");
            if (!File.Exists(src)) return;
            AuditCopy(captured, audit);
        }

        [Test] public void Audit_ShopFeatured() { CaptureShopFeatured(); AuditCopy("shop_featured", "shop_featured"); }
        [Test] public void Audit_ShopPacks() { CaptureShopPacks(); AuditCopy("shop_packs", "shop_packs"); }
        [Test] public void Audit_ShopSupplies() { CaptureShopSupplies(); AuditCopy("shop_supplies", "shop_supplies"); }
        [Test] public void Audit_ShopGems() { try { CaptureShopGems(); } finally { AuditCopyIfAny("shop_gems", "shop_gems"); } }
        [Test] public void Audit_Chat() { try { CaptureChat(); } finally { AuditCopyIfAny("chat", "chat"); } }
        [Test] public void Audit_Inbox() { CaptureMail(); AuditCopy("mail", "inbox"); }
        [Test] public void Audit_Friends() { CaptureFriends(); AuditCopy("friends", "friends"); }
        [Test] public void Audit_EmbassyHelp() { CaptureEmbassyHelp(); AuditCopy("modal_embassyhelp", "embassy_help"); }
        [Test] public void Audit_GuildExpedition() { SandboxOn(); try { CaptureGuildExpedition(); } finally { ReleaseFlags.SetSnapshotForTests(null); } AuditCopy("guildexpedition", "guild_expedition"); }
        private static void SandboxOn() { ReleaseFlags.Snapshot snap = ReleaseFlags.Defaults(true); snap.closed_test_sandbox = true; ReleaseFlags.SetSnapshotForTests(snap); }
        [Test] public void Audit_GuildMembersOffices() { CaptureGuildMembers(); AuditCopy("guildmembers", "guild_members_offices"); }
        [Test] public void Audit_Tavern() { CaptureWhTavern(); AuditCopy("tavern", "tavern"); }
        [Test] public void Audit_Events() { ReleaseFlags.SetBetaUnlockAllForTests(true); try { CaptureEvents(); } finally { ReleaseFlags.SetBetaUnlockAllForTests(null); AuditCopyIfAny("events", "events"); } }      // the Events screen is hidden in the closed beta unless beta_unlock_all is on (EventsPresenter line 29)
        [Test] public void Audit_BattlePass() { CaptureBattlePass(); AuditCopy("battlepass", "battle_pass"); }
        [Test] public void Audit_PackReveal() { CapturePackReveal(); AuditCopy("packreveal", "pack_reveal"); }

        // ---- the Compact window (1257 x 707, the 16:9 window a laptop player gets): the same screens rendered into a 1257 x 707 target, no layer check
        private void CaptureCompact1257(string name, GameObject canvasObj)
        {
            Assert.IsNotNull(canvasObj, name + " produced no canvas");
            Canvas canvas = canvasObj.GetComponent<Canvas>();
            var camGo = Host("MockCameraCompact");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f, 1f); cam.orthographic = true;
            const int CW = 1257, CH = 707;
            var rt = new RenderTexture(CW, CH, 24);
            cam.targetTexture = rt;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f;
            foreach (CanvasGroup g in canvasObj.GetComponents<CanvasGroup>()) if (g.alpha < 1f) g.alpha = 1f;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(CW, CH, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, CW, CH), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts");
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, "audit_" + name + "_compact1257.png"), tex.EncodeToPNG());
            cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(tex);
        }

        [Test]
        public void Audit_FriendsCompact1257()
        {
            ReviewBuild.SetOverrideForTests(true);
            try
            {
                var f = Host("MockFriendsC").AddComponent<FriendsPresenter>();
                f.Initialize(() => { }, new MockProofFriendsGateway());
                SettleCanvas(f.CanvasObjectForTests);
                CaptureCompact1257("friends", f.CanvasObjectForTests);
            }
            finally { ReviewBuild.SetOverrideForTests(null); }
        }

        [Test]
        public void Audit_ChatCompact1257()
        {
            ReviewBuild.SetOverrideForTests(true);
            try
            {
                var c = Host("MockChatC").AddComponent<ChatSocialPresenter>();
                c.Initialize(() => { }, new MyriadOfDragons.Metagame.DemoData.DemoChatSocialGateway());
                SettleCanvas(c.CanvasObjectForTests);
                CaptureCompact1257("chat", c.CanvasObjectForTests);
            }
            finally { ReviewBuild.SetOverrideForTests(null); }
        }

        [Test]
        public void Audit_EmbassyHelpCompact1257()
        {
            ReviewBuild.SetOverrideForTests(true);
            try
            {
                var p = Host("MockGuildEmbassyC").AddComponent<GuildHallEntryPresenter>();
                p.Initialize(onBack: () => { });
                p.HelpForTests(2); p.HelpForTests(4);
                p.OpenTilePanelForTests("EmbassyHelp", "EMBASSY HELP");
                SettleCanvas(p.CanvasObjectForTests);
                CaptureCompact1257("embassy_help", p.CanvasObjectForTests);
            }
            finally { ReviewBuild.SetOverrideForTests(null); }
        }

        [Test]
        public void Audit_DonationsScreen()
        {
            ReviewBuild.SetOverrideForTests(true);
            try
            {
                var p = Host("MockGuildDonations").AddComponent<GuildHallEntryPresenter>();
                p.Initialize(onBack: () => { });
                p.OpenTilePanelForTests("Donations", "DONATIONS");
                SettleCanvas(p.CanvasObjectForTests);
                Capture("modal_donations", p.CanvasObjectForTests);
                AuditCopyIfAny("modal_donations", "donations");
            }
            finally { ReviewBuild.SetOverrideForTests(null); }
        }

        [Test]
        public void Audit_GuildExpeditionCompact1257()
        {
            SandboxOn();
            try
            {
                var g = Host("MockGuildExpC").AddComponent<GuildExpeditionPresenter>();
                g.Initialize(onBack: () => { });
                CaptureCompact1257("guild_expedition", GameObject.Find(GuildExpeditionPresenter.CanvasName));
            }
            finally { ReleaseFlags.SetSnapshotForTests(null); }
        }

        [Test]
        public void Audit_BuildingDetailTrainingGrounds()
        {
            var d = Host("AuditBuilding").AddComponent<EmpireBuildingDetailPresenter>();
            d.Initialize(MyriadOfDragons.Empire.EmpireBuildingKind.TrainingGrounds, () => { });
            try { Capture("audit_building_tg", GameObject.Find(EmpireBuildingDetailPresenter.CanvasName)); }
            finally { AuditCopyIfAny("audit_building_tg", "building_training_grounds"); }
        }

        [Test]
        public void Audit_AvatarSummary()
        {
            SaveSystem.Save(MyriadOfDragons.Metagame.DemoData.DemoReviewProfile.Build()); SaveSystem.ResetCurrentProfileForTests();
            ReviewBuild.SetOverrideForTests(true);
            ReleaseFlags.Snapshot snap = ReleaseFlags.Defaults(true); snap.closed_test_sandbox = true; ReleaseFlags.SetSnapshotForTests(snap);
            if (CardDatabase.Instance == null) Host("AuditCardDb").AddComponent<CardDatabase>().Initialize();
            MyriadOfDragons.Save.AchievementFlags.MemoryOverride = new System.Collections.Generic.HashSet<string> { "FirstWin", "FirstEvolve" };
            var avatar = Host("AuditAvatar").AddComponent<AvatarPresenter>();
            avatar.Initialize(onBackToHome: () => { }, onOpenSpellLoadout: () => { }, onOpenStory: () => { });
            avatar.SetSummaryVisibleForTests(true);
            Capture("audit_avatar_summary", avatar.CanvasObjectForTests);
            MyriadOfDragons.Save.AchievementFlags.MemoryOverride = null;
            AuditCopy("audit_avatar_summary", "avatar_summary");
        }

        [Test]
        public void Audit_BattleCombatFull1920x1080()      // the same fixture on the Full profile: tells a Compact-only placement defect from a capture-harness one
        {
            ReleaseFlags.SetBetaUnlockAllForTests(true);
            try
            {
                var b = SpawnBattle(10, 20);
                b.Battle.PlayerState.Resource = 60;
                b.ApplyBattleLayoutProfileForTests(1920, 1080);
                b.ForceStageBoardForTests = true;
                PlaceDemoLineup(b, 3);
                b.StartBattleForTests();
                for (int i = 0; i < 2; i++) b.AdvanceTickWithFeedbackForTests();
                Capture("audit_battle_full", GameObject.Find("Canvas"));
                AuditCopy("audit_battle_full", "battle_combat_full1920");
            }
            finally { ReleaseFlags.SetBetaUnlockAllForTests(null); }
        }

        [Test]
        public void Audit_BattleCombatCompact1280x720()
        {
            ReleaseFlags.SetBetaUnlockAllForTests(true);
            try
            {
                var b = SpawnBattle(10, 20);
                b.Battle.PlayerState.Resource = 60;
                b.ApplyBattleLayoutProfileForTests(1280, 720);      // the Compact1280 profile the player's window selects
                b.ForceStageBoardForTests = true;
                PlaceDemoLineup(b, 3);      // three placed, the rest of the hand stays: the reinforcement strip and the spell rail have content
                b.StartBattleForTests();
                for (int i = 0; i < 2; i++) b.AdvanceTickWithFeedbackForTests();
                Capture("audit_battle_compact", GameObject.Find("Canvas"));
                AuditCopy("audit_battle_compact", "battle_combat_compact1280");
            }
            finally { ReleaseFlags.SetBetaUnlockAllForTests(null); }
        }
    }
}

using System.Collections.Generic;
using MyriadOfDragons.Realm;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-26 captures with fakes (artifacts/mock_*): the Guild members screen and the Donation modal, Chat and Friends states, the Gems purchase states. Review build, no demo wording on the screens.</summary>
    public partial class MockProofCapture
    {
        [Test]
        public void CaptureMt26GuildMembers()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            try
            {
                var world = GuildServices.SeedReviewWorld(new FakeGuildWorld());
                var g = Host("MockGuildMembers").AddComponent<GuildSocialActionsPresenter>();
                g.Initialize(null, new FakeGuildGateway(world, GuildServices.ReviewAccount), new PlayerProfile { gold = 12000 }, new MemoryDonationReceiptStore());
                Capture("guild_hall", g.CanvasObjectForTests);
                g.OpenMembersForTests();
                Capture("guild_members", g.CanvasObjectForTests);
                g.SelectMemberForTests(2);
                Capture("guild_members_sheet", g.CanvasObjectForTests);
                var n = Host("MockGuildNone").AddComponent<GuildSocialActionsPresenter>();
                n.Initialize(null, new FakeGuildGateway(world, "newcomer"), new PlayerProfile(), new MemoryDonationReceiptStore());
                Capture("guild_none", n.CanvasObjectForTests);
            }
            finally { MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null); }
        }

        [Test]
        public void CaptureMt26ChatAndFriends()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            try
            {
                var chat = Host("MockChatEmpty").AddComponent<ChatSocialPresenter>();
                chat.Initialize(() => { }, new MyriadOfDragons.Metagame.DemoData.DemoChatSocialGateway());
                Capture("chat_messages", chat.CanvasObjectForTests);
                Object.DestroyImmediate(chat.gameObject); MyriadOfDragons.UI.CampaignMapPresenter.CleanupStaleMetagameCanvases();

                var empty = Host("MockChatEmptyChannel").AddComponent<ChatSocialPresenter>();
                empty.Initialize(() => { }, new MyriadOfDragons.Metagame.DemoData.DemoChatSocialGateway());
                empty.SelectReviewChannelForTests(2);
                Capture("chat_empty", empty.CanvasObjectForTests);
                Object.DestroyImmediate(empty.gameObject); MyriadOfDragons.UI.CampaignMapPresenter.CleanupStaleMetagameCanvases();

                var friends = Host("MockFriendsList").AddComponent<FriendsPresenter>();
                friends.Initialize(() => { }, new MyriadOfDragons.Metagame.DemoData.DemoFriendsGateway());
                friends.RefreshFriendsForTests().GetAwaiter().GetResult();
                Capture("friends_list", friends.CanvasObjectForTests);
                Object.DestroyImmediate(friends.gameObject); MyriadOfDragons.UI.CampaignMapPresenter.CleanupStaleMetagameCanvases();

                var none = Host("MockFriendsEmpty").AddComponent<FriendsPresenter>();
                none.Initialize(() => { }, new MyriadOfDragons.Metagame.DemoData.DemoFriendsGateway(true));
                none.RefreshFriendsForTests().GetAwaiter().GetResult();
                Capture("friends_empty", none.CanvasObjectForTests);
            }
            finally { MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null); }
        }

        [Test]
        public void CaptureMt26GemsStates()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "MyriadOfDragonsGemsCapture_" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(dir);
            MyriadOfDragons.Save.SaveSystem.OverrideRootDirectoryForTests(dir);
            try
            {
                void Screen(string name, System.Action<MyriadOfDragons.Purchasing.FakeStoreProvider, MyriadOfDragons.Purchasing.FakePurchaseServerGateway, MyriadOfDragons.Purchasing.FakeWallet> setup, System.Action<ShopGemsPresenter> act)
                {
                    var store = new MyriadOfDragons.Purchasing.FakeStoreProvider(); store.InitializeAsync().GetAwaiter().GetResult();
                    var server = new MyriadOfDragons.Purchasing.FakePurchaseServerGateway();
                    var wallet = new MyriadOfDragons.Purchasing.FakeWallet();
                    setup(store, server, wallet);
                    MyriadOfDragons.Purchasing.WalletServices.ForTests(new MyriadOfDragons.Purchasing.GemsWallet(() => 0, v => { }, wallet, wallet, new MyriadOfDragons.Purchasing.MemoryWalletLocalStore()));
                    MyriadOfDragons.Purchasing.WalletServices.Wallet.RefreshAsync().GetAwaiter().GetResult();
                    MyriadOfDragons.Purchasing.PurchaseServices.SetForTests(new MyriadOfDragons.Purchasing.PurchaseService(store, server, new MyriadOfDragons.Purchasing.PurchaseLedger(System.IO.Path.Combine(dir, name + ".json")), () => MyriadOfDragons.Account.PurchaseDecision.Allowed));
                    var g = Host("MockGems_" + name).AddComponent<ShopGemsPresenter>();
                    g.Initialize();
                    act(g);
                    Capture("gems_" + name, g.CanvasObjectForTests);
                    Object.DestroyImmediate(g.gameObject);
                }
                Screen("success", (s, v, w) => { }, g => g.BuyForTests("gems_150"));
                Screen("failed", (s, v, w) => { s.NextMode = MyriadOfDragons.Purchasing.FakeStoreMode.Fail; }, g => g.BuyForTests("gems_150"));
                Screen("pending", (s, v, w) => { s.NextMode = MyriadOfDragons.Purchasing.FakeStoreMode.Pending; }, g => g.BuyForTests("gems_150"));
                Screen("refunded", (s, v, w) => { v.Rule = t => new MyriadOfDragons.Purchasing.PurchaseServerResult { State = MyriadOfDragons.Purchasing.PurchaseServerState.Refunded }; }, g => g.BuyForTests("gems_150"));
                Screen("attention", (s, v, w) => { w.Debt = 40; }, g => { });
                Screen("odds", (s, v, w) => { }, g => g.OpenOddsForTests());
            }
            finally
            {
                MyriadOfDragons.Purchasing.PurchaseServices.SetForTests(null);
                MyriadOfDragons.Purchasing.WalletServices.ForTests(null);
                MyriadOfDragons.Save.SaveSystem.ClearRootDirectoryOverride();
                MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
                if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true);
            }
        }

        [Test]
        public void CaptureMt26GuildDonation()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            try
            {
                var world = GuildServices.SeedReviewWorld(new FakeGuildWorld());
                var g = Host("MockGuildDonation").AddComponent<GuildSocialActionsPresenter>();
                g.Initialize(null, new FakeGuildGateway(world, GuildServices.ReviewAccount), new PlayerProfile { gold = 1800 }, new MemoryDonationReceiptStore());
                g.OpenDonateForTests();
                Capture("guild_donation", g.DonationForTests.CanvasObjectForTests);
                g.DonationForTests.GiveForTests(0);
                Capture("guild_donation_done", g.DonationForTests.CanvasObjectForTests);
            }
            finally { MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null); }
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Per-account local save slots: isolation, guest migration, crash safety at every write
    /// boundary, and corruption handling. Everything runs against scratch directories; the real
    /// persistentDataPath is never touched. Written under the 2026-10-06 test-stop order and NOT run
    /// until the owner permits it.
    /// </summary>
    public class AccountSaveSlotTests
    {
        private const string Env = "test-env-a";
        private const string EnvOther = "test-env-b";
        private const string AcctA = "acct-alpha-0001";
        private const string AcctB = "acct-beta-0002";

        private sealed class SimulatedCrash : Exception
        {
            public SimulatedCrash(string stage) : base("simulated crash at " + stage) { }
        }

        private string _scratch;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _scratch = Path.Combine(Path.GetTempPath(), "MOD_AccountSlots_" + Path.GetRandomFileName());
            Directory.CreateDirectory(_scratch);
            UseDirectory(Path.Combine(_scratch, "root"));
        }

        [TearDown]
        public void TearDown()
        {
            AccountSaveSlots.SetFaultHookForTests(null);
            SaveSystem.ClearRootDirectoryOverride();
            AccountSaveSlots.SimulateProcessRestartForTests();
            try
            {
                if (Directory.Exists(_scratch)) Directory.Delete(_scratch, recursive: true);
            }
            catch (IOException)
            {
            }
        }

        private void UseDirectory(string dir)
        {
            _dir = dir;
            Directory.CreateDirectory(dir);
            SaveSystem.OverrideRootDirectoryForTests(dir);
            AccountSaveSlots.SimulateProcessRestartForTests();
        }

        private static void Restart() => AccountSaveSlots.SimulateProcessRestartForTests();

        private string GuestPath => Path.Combine(_dir, SaveSystem.SaveFileName);

        private byte[] GuestBytes() => File.ReadAllBytes(GuestPath);

        private void SaveGuest(int gold, string name = "GuestPlayer")
        {
            Assert.IsTrue(AccountSaveSlots.IsGuestActive, "Setup: the guest save must be active here.");
            Assert.IsTrue(SaveSystem.Save(new PlayerProfile { playerName = name, gold = gold }));
            Restart();
        }

        private static string Key(string account, string env = Env) => AccountSaveSlots.SlotKeyFor(account, env);

        private string SlotFile(string key) =>
            Path.Combine(AccountSaveSlots.SlotDirectoryFor(key), SaveSystem.SaveFileName);

        private static int Gold() => SaveSystem.CurrentProfile.gold;

        private void SaveGoldInActive(int gold)
        {
            PlayerProfile p = SaveSystem.CurrentProfile;
            p.gold = gold;
            Assert.IsTrue(SaveSystem.Save(p));
        }

        private int GoldOnDisk(string path) =>
            SaveSystem.Deserialize(File.ReadAllText(path), out _).gold;

        private IEnumerable<string> SlotDirectoryNames()
        {
            string slots = Path.Combine(_dir, AccountSaveSlots.SlotsDirectoryName);
            if (!Directory.Exists(slots)) return Enumerable.Empty<string>();
            return Directory.GetDirectories(slots).Select(Path.GetFileName)
                .Where(n => n != AccountSaveSlots.QuarantineDirectoryName).ToList();
        }

        private string JournalPath => Path.Combine(_dir, AccountSaveSlots.JournalFileName);

        private string PointerPath => Path.Combine(_dir, AccountSaveSlots.PointerFileName);

        private string IndexPath => Path.Combine(_dir, AccountSaveSlots.IndexFileName);

        private static AccountActivationResult Fresh(string account, string env = Env)
        {
            AccountActivationResult r = AccountSaveSlots.ActivateForAccount(account, env);
            Assert.AreEqual(AccountActivationStatus.ActivatedFresh, r.Status, r.Message);
            return r;
        }

        /// <summary>For tests where a guest save already exists: starting fresh is then an explicit choice.</summary>
        private static AccountActivationResult FreshDecliningGuest(string account, string env = Env)
        {
            AccountActivationResult r = AccountSaveSlots.DeclineLinkStartFresh(account, env);
            Assert.AreEqual(AccountActivationStatus.ActivatedFresh, r.Status, r.Message);
            return r;
        }

        // ================= Isolation =================

        [Test]
        public void GuestIsActiveByDefault_AndTheLegacyPathIsUnchanged()
        {
            Assert.IsTrue(AccountSaveSlots.IsGuestActive);
            Assert.AreEqual(Path.Combine(_dir, SaveSystem.SaveFileName), SaveSystem.SavePath);
            Assert.IsFalse(SaveSystem.Exists);
        }

        [Test]
        public void NewAccountWithNoGuest_GetsAnEmptySlot_AndStillReadsAsAFirstRun()
        {
            AccountActivationResult r = Fresh(AcctA);
            Assert.AreEqual(Key(AcctA), r.SlotKey);
            Assert.AreEqual(Key(AcctA), AccountSaveSlots.ActiveSlotKey);
            Assert.IsFalse(SaveSystem.Exists, "A fresh slot has no save yet, so first-run detection still works.");

            SaveGoldInActive(31);
            Assert.IsTrue(File.Exists(SlotFile(Key(AcctA))));
            Assert.IsFalse(File.Exists(GuestPath), "An account save must never be written to the guest file.");
        }

        [Test]
        public void TwoAccounts_NeverSeeEachOthersProgress()
        {
            Fresh(AcctA);
            SaveGoldInActive(111);
            Fresh(AcctB);
            Assert.AreNotEqual(111, Gold(), "Account B must not load account A's slot.");
            SaveGoldInActive(222);

            Assert.AreEqual(AccountActivationStatus.Activated, AccountSaveSlots.ActivateForAccount(AcctA, Env).Status);
            Assert.AreEqual(111, Gold());
            Assert.AreEqual(AccountActivationStatus.Activated, AccountSaveSlots.ActivateForAccount(AcctB, Env).Status);
            Assert.AreEqual(222, Gold());
            Assert.AreEqual(2, SlotDirectoryNames().Count());
        }

        [Test]
        public void SameAccountInADifferentEnvironment_IsADifferentSlot()
        {
            Fresh(AcctA, Env);
            SaveGoldInActive(500);
            Fresh(AcctA, EnvOther);
            Assert.AreNotEqual(500, Gold());
            Assert.AreNotEqual(Key(AcctA, Env), Key(AcctA, EnvOther));
        }

        [Test]
        public void SlotKey_IsAHash_NotTheRawIdAndRejectsEmailsAndTokens()
        {
            string key = Key(AcctA);
            Assert.IsTrue(AccountSaveSlots.IsWellFormedKey(key));
            StringAssert.DoesNotContain(AcctA, key);

            foreach (string bad in new[] { "", "a@b.com", "../escape", "has space", "tab\t", new string('x', 129), null })
            {
                Assert.IsFalse(AccountSaveSlots.IsValidAccountId(bad), "[" + bad + "]");
                Assert.IsNull(AccountSaveSlots.SlotKeyFor(bad, Env));
            }

            Assert.IsNull(AccountSaveSlots.SlotKeyFor(AcctA, ""));
            Assert.IsNull(AccountSaveSlots.SlotKeyFor(AcctA, "bad env"));

            AccountActivationResult r = AccountSaveSlots.ActivateForAccount("a@b.com", Env);
            Assert.AreEqual(AccountActivationStatus.InvalidAccount, r.Status);
            Assert.IsFalse(File.Exists(PointerPath), "An invalid id must change nothing on disk.");
            Assert.IsEmpty(SlotDirectoryNames());
        }

        [Test]
        public void SwitchingAccounts_ClearsTheInMemoryProfile_AndRaisesTheEventOnce()
        {
            PlayerProfile before = SaveSystem.CurrentProfile;
            int raised = 0;
            Action handler = () => raised++;
            SaveManager.ActiveProfileChanged += handler;
            try
            {
                Fresh(AcctA);
                Assert.AreEqual(1, raised);
                Assert.AreNotSame(before, SaveSystem.CurrentProfile);
                Assert.AreNotSame(before, SaveManager.SaveData);
            }
            finally
            {
                SaveManager.ActiveProfileChanged -= handler;
            }
        }

        [Test]
        public void ActivatingTheAlreadyActiveAccount_DoesNotReloadOrRaiseTheEvent()
        {
            Fresh(AcctA);
            PlayerProfile held = SaveSystem.CurrentProfile;
            int raised = 0;
            Action handler = () => raised++;
            SaveManager.ActiveProfileChanged += handler;
            try
            {
                Assert.AreEqual(AccountActivationStatus.Activated, AccountSaveSlots.ActivateForAccount(AcctA, Env).Status);
                Assert.AreEqual(0, raised);
                Assert.AreSame(held, SaveSystem.CurrentProfile);
            }
            finally
            {
                SaveManager.ActiveProfileChanged -= handler;
            }
        }

        [Test]
        public void AProfileHeldAcrossAnAccountSwitch_CannotBeSavedIntoTheNewSlot()
        {
            Fresh(AcctA);
            PlayerProfile held = SaveSystem.CurrentProfile;
            held.gold = 999;
            Fresh(AcctB);

            LogAssert.Expect(LogType.Error, new Regex("refused to save"));
            Assert.IsFalse(SaveSystem.Save(held));

            Assert.IsFalse(File.Exists(SlotFile(Key(AcctB))), "Account B's slot must not receive account A's data.");
            Assert.AreEqual(999, GoldOnDisk(SlotFile(Key(AcctA))),
                "The switch itself must have flushed account A's unsaved change into account A's slot.");
        }

        [Test]
        public void SigningOut_ReturnsToTheGuestSave_AndLeavesItUntouched()
        {
            SaveGuest(77);
            byte[] guestBefore = GuestBytes();
            AccountSaveSlots.ConfirmLinkGuest(AcctA, Env);
            Assert.IsTrue(SaveManager.SignOutToGuest());
            Assert.IsTrue(AccountSaveSlots.IsGuestActive);
            Assert.AreEqual(77, Gold());
            CollectionAssert.AreEqual(guestBefore, GuestBytes());
        }

        // ================= Guest migration =================

        [Test]
        public void ALegacyGuestFile_StillLoadsAsTheGuestSave()
        {
            File.WriteAllText(GuestPath, SaveSystem.Serialize(new PlayerProfile { gold = 42, playerName = "Old" }));
            Restart();
            Assert.IsTrue(AccountSaveSlots.IsGuestActive);
            Assert.AreEqual(42, Gold());
            Assert.AreEqual(SaveLoadStatus.Loaded, SaveSystem.CurrentProfile.LoadStatus);
        }

        [Test]
        public void LinkingTheGuest_NeedsConfirmation_ThenMigratesOnce_AndPreservesTheGuestFileExactly()
        {
            SaveGuest(1234);
            byte[] guestBefore = GuestBytes();

            AccountActivationResult ask = AccountSaveSlots.ActivateForAccount(AcctA, Env);
            Assert.AreEqual(AccountActivationStatus.NeedsGuestLinkConfirmation, ask.Status);
            Assert.IsTrue(AccountSaveSlots.IsGuestActive, "Asking must change nothing.");
            Assert.IsFalse(File.Exists(PointerPath));
            Assert.IsEmpty(SlotDirectoryNames());

            AccountActivationResult done = AccountSaveSlots.ConfirmLinkGuest(AcctA, Env);
            Assert.AreEqual(AccountActivationStatus.Activated, done.Status, done.Message);
            Assert.AreEqual(Key(AcctA), AccountSaveSlots.ActiveSlotKey);
            Assert.AreEqual(1234, Gold());
            CollectionAssert.AreEqual(guestBefore, GuestBytes(), "The legacy guest file must be byte-for-byte preserved.");

            SaveGoldInActive(5000);
            CollectionAssert.AreEqual(guestBefore, GuestBytes(), "Later account saves must not touch the guest file.");

            Assert.IsTrue(SaveManager.SignOutToGuest());
            AccountActivationResult b = AccountSaveSlots.ActivateForAccount(AcctB, Env);
            Assert.AreEqual(AccountActivationStatus.ActivatedFresh, b.Status,
                "The guest save was claimed once and is not offered to a second account.");
        }

        [Test]
        public void ConfirmLink_WithNoUnclaimedGuestSave_Fails_AndChangesNothing()
        {
            AccountActivationResult r = AccountSaveSlots.ConfirmLinkGuest(AcctA, Env);
            Assert.AreEqual(AccountActivationStatus.Failed, r.Status);
            Assert.IsTrue(AccountSaveSlots.IsGuestActive);
            Assert.IsEmpty(SlotDirectoryNames());
        }

        [Test]
        public void DecliningTheLink_StartsFresh_KeepsTheGuestSave_AndDoesNotAskAgain()
        {
            SaveGuest(321);
            byte[] guestBefore = GuestBytes();

            AccountActivationResult r = AccountSaveSlots.DeclineLinkStartFresh(AcctA, Env);
            Assert.AreEqual(AccountActivationStatus.ActivatedFresh, r.Status, r.Message);
            Assert.AreNotEqual(321, Gold());
            CollectionAssert.AreEqual(guestBefore, GuestBytes());

            Assert.IsTrue(SaveManager.SignOutToGuest());
            Assert.AreEqual(AccountActivationStatus.ActivatedFresh,
                AccountSaveSlots.ActivateForAccount(AcctB, Env).Status);
        }

        [Test]
        public void TheMigratedSlot_IsNormalizedLikeAnyOtherLoad()
        {
            File.WriteAllText(GuestPath, "{\"avatarLevel\":1,\"gold\":-5,\"playerName\":\"\"}");
            Restart();
            AccountSaveSlots.ConfirmLinkGuest(AcctA, Env);
            Assert.AreEqual(0, Gold());
            Assert.AreEqual("Sovereign", SaveSystem.CurrentProfile.playerName);
        }

        // ================= Conflict =================

        private void MakeAccountSlotThenGuestProgress(string account, int accountGold, int guestGold)
        {
            Fresh(account);
            SaveGoldInActive(accountGold);
            Assert.IsTrue(SaveManager.SignOutToGuest());
            Assert.IsTrue(SaveSystem.Save(new PlayerProfile { gold = guestGold }));
            Restart();
        }

        [Test]
        public void AnAlreadyLinkedAccount_WithUnclaimedGuestProgress_IsAConflict_NothingMergedOrChanged()
        {
            MakeAccountSlotThenGuestProgress(AcctA, 800, 50);
            byte[] guestBefore = GuestBytes();
            byte[] slotBefore = File.ReadAllBytes(SlotFile(Key(AcctA)));

            AccountActivationResult r = AccountSaveSlots.ActivateForAccount(AcctA, Env);
            Assert.AreEqual(AccountActivationStatus.Conflict, r.Status);
            Assert.IsTrue(AccountSaveSlots.IsGuestActive, "A conflict must not switch anything.");
            Assert.AreEqual(50, Gold());
            CollectionAssert.AreEqual(guestBefore, GuestBytes());
            CollectionAssert.AreEqual(slotBefore, File.ReadAllBytes(SlotFile(Key(AcctA))));
        }

        [Test]
        public void ConfirmLinkingGuest_ToAnAccountThatAlreadyHasASlot_NeverOverwritesIt()
        {
            MakeAccountSlotThenGuestProgress(AcctA, 800, 50);
            byte[] slotBefore = File.ReadAllBytes(SlotFile(Key(AcctA)));
            Assert.AreEqual(AccountActivationStatus.Conflict, AccountSaveSlots.ConfirmLinkGuest(AcctA, Env).Status);
            Assert.AreEqual(AccountActivationStatus.Conflict, AccountSaveSlots.DeclineLinkStartFresh(AcctA, Env).Status);
            CollectionAssert.AreEqual(slotBefore, File.ReadAllBytes(SlotFile(Key(AcctA))));
        }

        [Test]
        public void ResolvingAConflict_ByUsingTheAccountSlot_SwitchesWithoutMerging_AndNeverAsksAgain()
        {
            MakeAccountSlotThenGuestProgress(AcctA, 800, 50);
            byte[] guestBefore = GuestBytes();

            AccountActivationResult r = AccountSaveSlots.ResolveConflict(AcctA, Env, AccountConflictChoice.UseAccountSlot);
            Assert.AreEqual(AccountActivationStatus.Activated, r.Status, r.Message);
            Assert.AreEqual(800, Gold(), "Only the account's own progress is loaded; nothing is merged from the guest.");
            CollectionAssert.AreEqual(guestBefore, GuestBytes());

            Assert.IsTrue(SaveManager.SignOutToGuest());
            Assert.AreEqual(AccountActivationStatus.Activated, AccountSaveSlots.ActivateForAccount(AcctA, Env).Status);
        }

        [Test]
        public void ResolvingAConflict_ByKeepingTheGuest_ChangesNothing()
        {
            MakeAccountSlotThenGuestProgress(AcctA, 800, 50);
            AccountActivationResult r = AccountSaveSlots.ResolveConflict(AcctA, Env, AccountConflictChoice.KeepGuest);
            Assert.AreEqual(AccountActivationStatus.StayedGuest, r.Status);
            Assert.IsTrue(AccountSaveSlots.IsGuestActive);
            Assert.AreEqual(AccountActivationStatus.Conflict, AccountSaveSlots.ActivateForAccount(AcctA, Env).Status,
                "Nothing was decided, so the conflict is still open.");
        }

        // ================= Crash points =================

        private void CrashAt(string stage, Action operation)
        {
            bool crashed = false;
            AccountSaveSlots.SetFaultHookForTests(s =>
            {
                if (s == stage) throw new SimulatedCrash(s);
            });
            try
            {
                operation();
            }
            catch (SimulatedCrash)
            {
                crashed = true;
            }
            finally
            {
                AccountSaveSlots.SetFaultHookForTests(null);
            }

            Assert.IsTrue(crashed, "Stage '" + stage + "' never fired - the stage list is out of date.");
            Restart();
        }

        private void AssertSlotsAreTidy()
        {
            Assert.IsFalse(File.Exists(JournalPath), "No journal may survive recovery.");
            foreach (string name in SlotDirectoryNames())
            {
                Assert.IsTrue(AccountSaveSlots.IsWellFormedKey(name), "Unexpected directory under slots/: " + name);
                Assert.IsTrue(File.Exists(Path.Combine(_dir, AccountSaveSlots.SlotsDirectoryName, name,
                    AccountSaveSlots.MetaFileName)), "A slot without meta is not valid: " + name);
            }
        }

        [Test]
        public void LinkingTheGuest_CrashedAtEveryWriteBoundary_NeverLosesDataAndAlwaysResumes()
        {
            string[] stages = AccountSaveSlots.CrashStagesForTests;
            int committedFrom = Array.IndexOf(stages, "association");
            Assert.GreaterOrEqual(committedFrom, 0);

            for (int i = 0; i < stages.Length; i++)
            {
                string stage = stages[i];
                UseDirectory(Path.Combine(_scratch, "link_" + i));
                SaveGuest(777);
                byte[] guestBefore = GuestBytes();

                CrashAt(stage, () => AccountSaveSlots.ConfirmLinkGuest(AcctA, Env));

                CollectionAssert.AreEqual(guestBefore, GuestBytes(), stage + ": the guest file must never be damaged.");
                bool committed = i >= committedFrom;
                if (committed)
                {
                    Assert.AreEqual(Key(AcctA), AccountSaveSlots.ActiveSlotKey, stage + ": a committed link is completed on restart.");
                    Assert.AreEqual(777, Gold(), stage);
                }
                else
                {
                    Assert.IsTrue(AccountSaveSlots.IsGuestActive, stage + ": an uncommitted link rolls back to the guest save.");
                    Assert.AreEqual(777, Gold(), stage);
                }

                AssertSlotsAreTidy();

                AccountActivationResult again = committed
                    ? AccountSaveSlots.ActivateForAccount(AcctA, Env)
                    : AccountSaveSlots.ConfirmLinkGuest(AcctA, Env);
                Assert.AreEqual(AccountActivationStatus.Activated, again.Status, stage + ": " + again.Message);
                Assert.AreEqual(Key(AcctA), AccountSaveSlots.ActiveSlotKey, stage);
                Assert.AreEqual(777, Gold(), stage);
                CollectionAssert.AreEqual(guestBefore, GuestBytes(), stage);
                AssertSlotsAreTidy();
            }
        }

        [Test]
        public void CreatingAFreshSlot_CrashedAtEveryApplicableBoundary_IsResumable()
        {
            string[] stages = AccountSaveSlots.CrashStagesForTests
                .Where(s => !s.StartsWith("slot_profile", StringComparison.Ordinal)).ToArray();
            int committedFrom = Array.IndexOf(stages, "association");

            for (int i = 0; i < stages.Length; i++)
            {
                string stage = stages[i];
                UseDirectory(Path.Combine(_scratch, "fresh_" + i));

                CrashAt(stage, () => AccountSaveSlots.ActivateForAccount(AcctA, Env));

                if (i >= committedFrom)
                    Assert.AreEqual(Key(AcctA), AccountSaveSlots.ActiveSlotKey, stage);
                else
                    Assert.IsTrue(AccountSaveSlots.IsGuestActive, stage);
                AssertSlotsAreTidy();

                AccountActivationResult again = AccountSaveSlots.ActivateForAccount(AcctA, Env);
                Assert.IsTrue(again.Status == AccountActivationStatus.Activated
                              || again.Status == AccountActivationStatus.ActivatedFresh, stage + ": " + again.Status);
                Assert.AreEqual(Key(AcctA), AccountSaveSlots.ActiveSlotKey, stage);
                SaveGoldInActive(9);
                Assert.AreEqual(9, GoldOnDisk(SlotFile(Key(AcctA))), stage);
                AssertSlotsAreTidy();
            }
        }

        [Test]
        public void DeletingAnAccountSlot_CrashedAtEveryBoundary_AlwaysFinishesWithoutTouchingTheGuest()
        {
            string[] stages = AccountSaveSlots.DeleteCrashStagesForTests;

            for (int i = 0; i < stages.Length; i++)
            {
                string stage = stages[i];
                UseDirectory(Path.Combine(_scratch, "delete_" + i));
                SaveGuest(60);
                byte[] guestBefore = GuestBytes();
                Assert.AreEqual(AccountActivationStatus.Activated, AccountSaveSlots.ConfirmLinkGuest(AcctA, Env).Status);
                SaveGoldInActive(5);
                Assert.IsTrue(SaveManager.SignOutToGuest());
                Fresh(AcctB);
                SaveGoldInActive(6);
                Assert.AreEqual(AccountActivationStatus.Activated, AccountSaveSlots.ActivateForAccount(AcctA, Env).Status);
                Restart();
                Assert.AreEqual(Key(AcctA), AccountSaveSlots.ActiveSlotKey, stage + ": setup");

                CrashAt(stage, () => AccountSaveSlots.DeleteAccountSlot(AcctA, Env));

                // Recovery runs when the save system is first used after a restart, exactly as it does
                // at boot, so take that first step before looking at the disk.
                string activeAfterRestart = AccountSaveSlots.ActiveSlotKey;

                bool notStarted = stage == "journal:temp";
                if (notStarted)
                {
                    Assert.AreEqual(Key(AcctA), activeAfterRestart, stage + ": nothing had been committed yet.");
                    Assert.IsTrue(Directory.Exists(AccountSaveSlots.SlotDirectoryFor(Key(AcctA))), stage);
                    Assert.IsTrue(AccountSaveSlots.DeleteAccountSlot(AcctA, Env), stage + ": delete must be repeatable");
                }
                else
                {
                    Assert.AreEqual(string.Empty, activeAfterRestart,
                        stage + ": a half-done delete must have finished on restart and left the guest active.");
                }

                Assert.IsFalse(Directory.Exists(AccountSaveSlots.SlotDirectoryFor(Key(AcctA))),
                    stage + ": the deleted account's slot must be gone.");
                Assert.IsTrue(AccountSaveSlots.IsGuestActive, stage);
                Assert.AreEqual(60, Gold(), stage);
                CollectionAssert.AreEqual(guestBefore, GuestBytes(), stage);
                Assert.IsTrue(File.Exists(SlotFile(Key(AcctB))), stage + ": other accounts are untouched.");
                Assert.AreEqual(6, GoldOnDisk(SlotFile(Key(AcctB))), stage);
                AssertSlotsAreTidy();

                AccountActivationResult back = AccountSaveSlots.ActivateForAccount(AcctA, Env);
                Assert.AreEqual(AccountActivationStatus.ActivatedFresh, back.Status,
                    stage + ": a deleted account must come back empty, not with its old data.");
                Assert.AreNotEqual(5, Gold(), stage);
            }
        }

        // ================= Corruption =================

        [Test]
        public void ACorruptAccountProfile_IsQuarantinedInsideItsSlot_AndOnlyThatSlotStartsFresh()
        {
            SaveGuest(15);
            byte[] guestBefore = GuestBytes();
            FreshDecliningGuest(AcctA);
            SaveGoldInActive(400);
            Fresh(AcctB);
            SaveGoldInActive(600);

            AccountSaveSlots.ActivateForAccount(AcctA, Env);
            File.WriteAllText(SlotFile(Key(AcctA)), "{ this is not a profile");
            Restart();

            Assert.AreEqual(Key(AcctA), AccountSaveSlots.ActiveSlotKey);
            Assert.AreEqual(SaveLoadStatus.RecoveredFromCorruption, SaveSystem.CurrentProfile.LoadStatus);
            Assert.AreNotEqual(400, Gold());
            string[] corrupt = Directory.GetFiles(AccountSaveSlots.SlotDirectoryFor(Key(AcctA)), "*.corrupt-*");
            Assert.AreEqual(1, corrupt.Length, "The damaged file must be set aside, not overwritten.");
            CollectionAssert.AreEqual(guestBefore, GuestBytes());
            Assert.AreEqual(600, GoldOnDisk(SlotFile(Key(AcctB))), "Another account's slot must be untouched.");
        }

        [Test]
        public void ACorruptPointer_FallsBackToTheGuest_IsSetAside_AndTheSlotSurvives()
        {
            SaveGuest(15);
            FreshDecliningGuest(AcctA);
            SaveGoldInActive(400);
            File.WriteAllText(PointerPath, "###not json###");
            Restart();

            Assert.IsTrue(AccountSaveSlots.IsGuestActive);
            Assert.AreEqual(15, Gold());
            Assert.IsFalse(File.Exists(PointerPath));
            Assert.AreEqual(1, Directory.GetFiles(_dir, AccountSaveSlots.PointerFileName + ".corrupt-*").Length);

            Assert.AreEqual(AccountActivationStatus.Activated, AccountSaveSlots.ActivateForAccount(AcctA, Env).Status);
            Assert.AreEqual(400, Gold());
        }

        [Test]
        public void APointerToAnUnknownSlot_NeverSelectsAnything()
        {
            SaveGuest(15);
            string ghost = Key("ghost-account-9");
            File.WriteAllText(PointerPath, "{\"formatVersion\":1,\"activeSlotKey\":\"" + ghost + "\"}");
            Restart();
            Assert.IsTrue(AccountSaveSlots.IsGuestActive);
            Assert.AreEqual(15, Gold());
        }

        [Test]
        public void ASlotDirectoryCopiedUnderAnotherAccountsKey_IsQuarantined_NotLoaded()
        {
            Fresh(AcctA);
            SaveGoldInActive(400);
            Assert.IsTrue(SaveManager.SignOutToGuest());
            string forged = AccountSaveSlots.SlotDirectoryFor(Key(AcctB));
            CopyDirectory(AccountSaveSlots.SlotDirectoryFor(Key(AcctA)), forged);
            File.WriteAllText(PointerPath, "{\"formatVersion\":1,\"activeSlotKey\":\"" + Key(AcctB) + "\"}");
            Restart();

            Assert.IsTrue(AccountSaveSlots.IsGuestActive, "A slot whose meta names another account must never load.");
            Assert.IsFalse(Directory.Exists(forged), "The forged directory is moved aside.");
            Assert.IsTrue(Directory.Exists(Path.Combine(_dir, AccountSaveSlots.SlotsDirectoryName,
                AccountSaveSlots.QuarantineDirectoryName)));

            AccountActivationResult b = AccountSaveSlots.ActivateForAccount(AcctB, Env);
            Assert.AreEqual(AccountActivationStatus.ActivatedFresh, b.Status);
            Assert.AreNotEqual(400, Gold());
        }

        [Test]
        public void ACorruptIndex_IsSetAside_AndRebuiltFromSlotsThatProveThemselves()
        {
            Fresh(AcctA);
            SaveGoldInActive(400);
            Assert.IsTrue(SaveManager.SignOutToGuest());
            File.WriteAllText(IndexPath, "][ broken");
            Restart();

            Assert.AreEqual(AccountActivationStatus.Activated, AccountSaveSlots.ActivateForAccount(AcctA, Env).Status);
            Assert.AreEqual(400, Gold());
            Assert.AreEqual(1, Directory.GetFiles(_dir, AccountSaveSlots.IndexFileName + ".corrupt-*").Length);
        }

        [Test]
        public void UnknownSlotDirectories_AreMovedAsideWithTheirContents_NeverLoadedOrDeleted()
        {
            string slots = Path.Combine(_dir, AccountSaveSlots.SlotsDirectoryName);
            string junk = Path.Combine(slots, "not-a-key");
            string noMeta = Path.Combine(slots, Key("orphan-acct-77"));
            Directory.CreateDirectory(junk);
            Directory.CreateDirectory(noMeta);
            File.WriteAllText(Path.Combine(junk, "note.txt"), "keep me");
            File.WriteAllText(Path.Combine(noMeta, SaveSystem.SaveFileName), "{\"avatarLevel\":1,\"gold\":123}");
            Restart();

            Assert.IsTrue(AccountSaveSlots.IsGuestActive);
            Assert.IsEmpty(SlotDirectoryNames());
            string quarantine = Path.Combine(slots, AccountSaveSlots.QuarantineDirectoryName);
            Assert.AreEqual(2, Directory.GetDirectories(quarantine).Length);
            Assert.IsTrue(Directory.GetFiles(quarantine, "note.txt", SearchOption.AllDirectories).Length == 1);
            Assert.IsTrue(Directory.GetFiles(quarantine, SaveSystem.SaveFileName, SearchOption.AllDirectories).Length == 1);
        }

        [Test]
        public void ACorruptJournal_IsSetAside_AndTheGuestSaveSurvives()
        {
            SaveGuest(15);
            byte[] guestBefore = GuestBytes();
            File.WriteAllText(JournalPath, "garbage");
            Restart();
            Assert.IsTrue(AccountSaveSlots.IsGuestActive);
            Assert.AreEqual(15, Gold());
            CollectionAssert.AreEqual(guestBefore, GuestBytes());
            Assert.IsFalse(File.Exists(JournalPath));
        }

        // ================= Deletion =================

        [Test]
        public void DeletingTheActiveAccountSlot_RemovesOnlyThatSlot_AndFallsBackToTheGuest()
        {
            SaveGuest(60);
            byte[] guestBefore = GuestBytes();
            AccountSaveSlots.ConfirmLinkGuest(AcctA, Env);
            SaveGoldInActive(5);
            Assert.IsTrue(SaveManager.SignOutToGuest());
            Fresh(AcctB);
            SaveGoldInActive(6);
            AccountSaveSlots.ActivateForAccount(AcctA, Env);
            PlayerProfile held = SaveSystem.CurrentProfile;

            Assert.IsTrue(SaveManager.DeleteAccountSlot(AcctA, Env));
            Assert.IsFalse(Directory.Exists(AccountSaveSlots.SlotDirectoryFor(Key(AcctA))));
            Assert.IsTrue(AccountSaveSlots.IsGuestActive);
            Assert.AreEqual(60, Gold());
            CollectionAssert.AreEqual(guestBefore, GuestBytes());
            Assert.AreEqual(6, GoldOnDisk(SlotFile(Key(AcctB))));

            LogAssert.Expect(LogType.Error, new Regex("refused to save"));
            Assert.IsFalse(SaveSystem.Save(held), "A deleted account's in-memory profile must not be written anywhere.");
        }

        [Test]
        public void DeletingAnInactiveAccountSlot_DoesNotChangeTheActiveSlot()
        {
            Fresh(AcctA);
            SaveGoldInActive(1);
            Fresh(AcctB);
            SaveGoldInActive(2);
            PlayerProfile held = SaveSystem.CurrentProfile;

            Assert.IsTrue(AccountSaveSlots.DeleteAccountSlot(AcctA, Env));
            Assert.AreEqual(Key(AcctB), AccountSaveSlots.ActiveSlotKey);
            Assert.AreSame(held, SaveSystem.CurrentProfile, "The active profile must not be reloaded.");
            Assert.IsFalse(Directory.Exists(AccountSaveSlots.SlotDirectoryFor(Key(AcctA))));
        }

        [Test]
        public void DeletingAnInvalidOrMissingAccount_ChangesNothing()
        {
            Fresh(AcctA);
            Assert.IsFalse(AccountSaveSlots.DeleteAccountSlot("a@b.com", Env));
            Assert.IsTrue(AccountSaveSlots.DeleteAccountSlot(AcctB, Env), "Deleting an account with no slot is a harmless no-op.");
            Assert.AreEqual(Key(AcctA), AccountSaveSlots.ActiveSlotKey);
            Assert.IsTrue(Directory.Exists(AccountSaveSlots.SlotDirectoryFor(Key(AcctA))));
        }

        private static void CopyDirectory(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (string file in Directory.GetFiles(from))
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)), overwrite: true);
        }
    }
}

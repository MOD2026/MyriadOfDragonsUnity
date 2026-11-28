using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2688: proof gaps. Formation place / remove by real taps (the P2672 raycast rig), and the cinematic / spell clip wiring.</summary>
    public class ProofGapsP2688Tests
    {
        private static Text TextNamed(Transform root, string name) { foreach (Text t in root.GetComponentsInChildren<Text>(true)) if (t.name == name) return t; return null; }

        private static int OnBoard(DeckBuilderPresenter p)
        {
            Text t = TextNamed(p.CanvasObjectForTests.transform, "FormationDeckSummary");
            Assert.IsNotNull(t, "the ON BOARD header exists");
            string[] parts = t.text.Replace("ON BOARD", string.Empty).Trim().Split('/');
            return int.Parse(parts[0].Trim());
        }

        [Test]
        public void Formation_TapTrayCard_ThenLaneSlot_PlacesIt_HeaderCountGrows_AndTapPlacedThenRemoveTakesItOff()
        {
            DeckBuilderPresenter p = null;
            using (var r = new ClickProofP2672Tests.Rig(true, rr => { p = rr.Host("P2688Formation").AddComponent<DeckBuilderPresenter>(); p.Initialize(null, startOnFormation: true); }))
            {
                r.Tap(r.Find("Btn_Reset"), "RESET");
                Assert.AreEqual(0, p.FormationPreviewForTests.PlacedCount, "the board starts empty after RESET");
                Assert.AreEqual(0, OnBoard(p), "the header says ON BOARD 0");
                Button tray = r.Find("DeckStripCard_0");
                Assert.IsNotNull(tray, "a tray card exists");
                r.Tap(tray, "tray card");
                Button slot = r.Find("FormationTile_Front_0");
                Assert.IsNotNull(slot, "the Front lane's first slot exists");
                r.Tap(slot, "Front slot 0");
                Assert.AreEqual(1, p.FormationPreviewForTests.PlacedCount, "the card landed on the board");
                Assert.AreEqual(1, p.FormationPreviewForTests.CardsIn(Lane.Front).Count, "in the lane that was tapped");
                Assert.AreEqual(1, OnBoard(p), "the header count updated to ON BOARD 1");
                // tap the placed card (its slot tile), then REMOVE
                r.Tap(r.Find("FormationTile_Front_0"), "the placed card");
                Button remove = r.Find("Btn_RemoveFromBoard");
                Assert.IsNotNull(remove, "REMOVE appears for the selected placed card");
                r.Tap(remove, "REMOVE");
                Assert.AreEqual(0, p.FormationPreviewForTests.PlacedCount, "the card is off the board");
                Assert.AreEqual(0, OnBoard(p), "the header count is back to ON BOARD 0");
            }
        }

        [Test]
        public void SingleCardDraw_EndState_ButtonsAreEnabled_AndNoLockIconShows()
        {
            using (var r = new ClickProofP2672Tests.Rig(true, rr =>
            {
                MyriadOfDragons.Save.PlayerProfile demo = MyriadOfDragons.Save.SaveSystem.CurrentProfile;
                Canvas shop = MyriadOfDragons.UI.UISharedFoundation.CreateScreenCanvas("ShopCanvas", new Vector2(1920, 1080));
                var result = new MyriadOfDragons.Save.PackReceiptResult { Success = true, SkuId = MyriadOfDragons.Save.CollectionPackCatalog.SingleSigilSkuId };
                result.Draws.Add(new MyriadOfDragons.Save.ResolvedPackDraw { CardId = demo.cardCollection[3], Rarity = 3, DrawKind = MyriadOfDragons.Save.PackDrawKind.Normal });
                PackOpenOverlayPresenter.Show(shop.transform, result, null, onOpenCollection: () => { }, ownershipProfile: null, onDrawAgain: () => { }, drawAgainGems: 150, drawAgainBlockedReason: null);
                PackOpenOverlayPresenter.RevealRunnerForTests(shop.transform).Skip();
                PackOpenKitView.SyncCounterForTests(shop.transform.Find(PackOpenOverlayPresenter.OverlayRootName));
                { var kv = shop.transform.Find(PackOpenOverlayPresenter.OverlayRootName).GetComponent<PackOpenKitView>(); kv.GetType().GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(kv, null); }      // EditMode does not run Update
            }))
            {
                foreach (string n in new[] { "BtnDrawAgain", "BtnContinue", "BtnOpenCollection" })
                {
                    Button b = r.FindAny(n);
                    Assert.IsNotNull(b, n + " exists");
                    Assert.IsTrue(b.interactable, n + " is enabled once the one card is revealed");
                }
                Transform root = GameObject.Find("ShopCanvas").transform;
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == "LockPatch") Assert.IsFalse(t.gameObject.activeSelf, "no flat colour patch is drawn over a button plate (the padlock is painted out of the plate art)");
                Assert.AreEqual(1, root.GetComponentsInChildren<Transform>(true).Count(t => t.name == "PO_MetalFrame"), "the one revealed card keeps its metal frame");
            }
        }

        // ---------------------------------------------------------------- 4. Cinematics and spell clips

        private static string ProjectPath(string relative) => System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", relative));

        private static string AllScriptsText()
        {
            var sb = new System.Text.StringBuilder();
            foreach (string f in System.IO.Directory.GetFiles(Application.dataPath + "/Scripts", "*.cs", System.IO.SearchOption.AllDirectories)) sb.Append(System.IO.File.ReadAllText(f));
            return sb.ToString();
        }

        [Test]
        public void ChapterOneOpeningClips_EveryFileIsReferencedByThePlayingCode_AndExistsAtTheUrlUsed()
        {
            string[] paths =
            {
                MyriadOfDragons.UI.GameBootstrap.OpeningGameplayVideoResourcePath, MyriadOfDragons.UI.GameBootstrap.OpeningOptionalBridgeVideoResourcePath,
                MyriadOfDragons.UI.GameBootstrap.FormationHandoffVideoResourcePath, MyriadOfDragons.UI.GameBootstrap.MandatoryTitanVeinAwakeningResourcePath,
            };
            string[] constants = { "OpeningGameplayVideoResourcePath", "OpeningOptionalBridgeVideoResourcePath", "FormationHandoffVideoResourcePath", "MandatoryTitanVeinAwakeningResourcePath" };
            string code = AllScriptsText();
            for (int i = 0; i < paths.Length; i++)
            {
                string url = MyriadOfDragons.UI.ChapterCinematicSidecar.ResolveUrl(paths[i]);
                Assert.IsNotNull(url, paths[i] + " resolves to a file under StreamingAssets");
                Assert.IsTrue(System.IO.File.Exists(url), "the file exists at " + url);
                Assert.IsTrue(url.Replace((char)92, (char)47).EndsWith("/StreamingAssets/" + paths[i] + ".mp4"), "the URL is the StreamingAssets path");
                int uses = System.Text.RegularExpressions.Regex.Matches(code, constants[i]).Count;
                Assert.GreaterOrEqual(uses, 3, constants[i] + " is declared and used by the player code (declaration + load + path choice); found " + uses);
            }
            // every mp4 in the folder is one of the four: no orphan file ships
            string[] onDisk = System.IO.Directory.GetFiles(Application.dataPath + "/StreamingAssets/Cinematics/Chapter1/Opening", "*.mp4").Select(System.IO.Path.GetFileNameWithoutExtension).OrderBy(x => x).ToArray();
            string[] wired = paths.Select(x => x.Substring(x.LastIndexOf('/') + 1)).OrderBy(x => x).ToArray();
            CollectionAssert.AreEqual(wired, onDisk, "the four wired clips are exactly the four files on disk");
            // the Story prelude plays the gameplay opening and the bridge through the same sidecar
            StringAssert.Contains(MyriadOfDragons.Story.StoryOverlayPresenter.TutorialOpeningGameplayClipResourcePath, paths[0]);
            Assert.AreEqual(paths[1], MyriadOfDragons.Story.StoryOverlayPresenter.TutorialOpeningBridgeClipResourcePath);
        }

        [Test]
        public void SpellClips_EveryCatalogSpellHasAClipEntry_AndEveryShippedClipIsWiredAndPresent()
        {
            var catalog = MyriadOfDragons.Battle.AvatarSpell.CreateCatalog();
            string json = System.IO.File.ReadAllText(Application.dataPath + "/Resources/Config/spell_clips.json");
            var entries = JsonUtility.FromJson<MyriadOfDragons.UI.SpellClipFile>(json).entries;
            string Norm(string v) => (v ?? string.Empty).ToLowerInvariant().Replace("_", string.Empty).Replace(" ", string.Empty);
            var unwiredSpells = catalog.Where(c => !entries.Any(e => Norm(e.spellId) == Norm(c.Id))).Select(c => c.Id).ToList();
            CollectionAssert.IsEmpty(unwiredSpells, "catalog spells with no clip entry");
            var shipped = System.IO.Directory.GetFiles(Application.dataPath + "/Resources/Video/Spells", "*.mp4").Select(System.IO.Path.GetFileNameWithoutExtension).ToList();
            Assert.AreEqual(36, shipped.Count, "36 spell clips ship");
            var orphanFiles = shipped.Where(f => !entries.Any(e => e.clip.EndsWith("/" + f))).ToList();
            CollectionAssert.IsEmpty(orphanFiles, "shipped clip files no spell points at");
            var missingFiles = entries.Where(e => !System.IO.File.Exists(Application.dataPath + "/Resources/" + e.clip + ".mp4")).Select(e => e.spellId).ToList();
            CollectionAssert.IsEmpty(missingFiles, "entries whose clip file is missing");
            // the battle code that plays them reads the config for the cast spell's id or name
            string code = System.IO.File.ReadAllText(Application.dataPath + "/Scripts/UI/GameBootstrap.cs");
            Assert.GreaterOrEqual(System.Text.RegularExpressions.Regex.Matches(code, "SpellClipConfig.Find").Count, 3, "the cast paths look the clip up");
        }
    }
}

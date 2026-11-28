using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-125 (D391, D393): written, NOT run. The Avatar's look is a cosmetic, 3D-only choice: the figure-resolution rule and the layout of the Avatar3DV1 screen.</summary>
    public class AvatarKit3DTests
    {
        private static readonly HashSet<string> Figures = new HashSet<string> { "butcher", "fire_worm", "novice_knight" };
        private static bool Exists(string path) => path.StartsWith(AvatarAppearance.FigureFolder) && Figures.Contains(path.Substring(AvatarAppearance.FigureFolder.Length));
        private static readonly List<string> Owned = new List<string> { "butcher", "warrior", "novice_knight", "archer_elf" };

        // ---------------------------------------------------------------- the figure rule: figure exists -> that figure; missing -> the lady; never 2D
        [Test]
        public void AChosenCard_WithA3DFigure_ShowsThatFigure()
        {
            var look = AvatarAppearance.Resolve("butcher", "novice_knight", Owned, Exists);
            Assert.AreEqual(AvatarAppearance.Kind.Card, look.Kind); Assert.AreEqual("butcher", look.Id);
            Assert.AreEqual("UI/Standees/Figures3D/butcher", look.Resource); Assert.IsNull(look.Notice); Assert.IsFalse(look.IsDefault);
        }

        [Test]
        public void NothingChosen_ShowsTheLady_EvenWhenTheFeaturedCardHasAFigure()
        {
            AvatarAppearance.Look withFigure = AvatarAppearance.Resolve("", "novice_knight", Owned, Exists);      // CR-526 D2: an owned card with a figure does not change the default
            Assert.AreEqual(AvatarAppearance.Kind.Lady, withFigure.Kind); Assert.IsTrue(withFigure.IsDefault);
            AvatarAppearance.Look noFigure = AvatarAppearance.Resolve("", "archer_elf", Owned, Exists);
            Assert.AreEqual(AvatarAppearance.Kind.Lady, noFigure.Kind); Assert.AreEqual(AvatarAppearance.LadyResource, noFigure.Resource);
            Assert.AreEqual(AvatarAppearance.Kind.Lady, AvatarAppearance.Resolve(null, null, Owned, Exists).Kind, "no featured card at all: the lady");
            Assert.IsTrue(noFigure.IsDefault);
        }

        [Test]
        public void TheLady_IsAlwaysAValidChoice()
        {
            var look = AvatarAppearance.Resolve(AvatarAppearance.LadyId, "butcher", new List<string>(), Exists);
            Assert.AreEqual(AvatarAppearance.Kind.Lady, look.Kind); Assert.IsNull(look.Notice);
        }

        [Test]
        public void AStoredChoice_ThatIsNotOwned_OrHasNoFigure_RestoresTheDefault_WithTheNotice()
        {
            AvatarAppearance.Look notOwned = AvatarAppearance.Resolve("fire_worm", "novice_knight", Owned, Exists);
            Assert.AreEqual(AvatarAppearance.Kind.Lady, notOwned.Kind); Assert.AreEqual(AvatarAppearance.UnavailableLine, notOwned.Notice);
            AvatarAppearance.Look noFigure = AvatarAppearance.Resolve("warrior", "novice_knight", Owned, Exists);
            Assert.AreEqual(AvatarAppearance.Kind.Lady, noFigure.Kind); Assert.AreEqual(AvatarAppearance.UnavailableLine, noFigure.Notice);
            AvatarAppearance.Look unknown = AvatarAppearance.Resolve("no_such_card", null, Owned, Exists);
            Assert.AreEqual(AvatarAppearance.Kind.Lady, unknown.Kind); Assert.IsNotNull(unknown.Notice);
        }

        [Test]
        public void TheLook_IsNeverA2DImage_ForAnyInput()
        {
            foreach (string stored in new[] { null, "", "butcher", "warrior", "fire_worm", "zzz", AvatarAppearance.LadyId })
                foreach (string featured in new[] { null, "butcher", "warrior", "zzz" })
                {
                    AvatarAppearance.Look look = AvatarAppearance.Resolve(stored, featured, Owned, Exists);
                    Assert.IsNotNull(look); Assert.IsNotNull(look.Resource);
                    Assert.IsTrue(look.Resource == AvatarAppearance.LadyResource || look.Resource.StartsWith(AvatarAppearance.FigureFolder), "only 3D assets: " + look.Resource);
                    StringAssert.DoesNotContain("CardArt", look.Resource); StringAssert.DoesNotContain("Vaeldrin", look.Resource); StringAssert.DoesNotContain("Portraits", look.Resource);
                }
        }

        [Test]
        public void OnlyOwnedCardsWithA3DFigure_AreSelectable()
        {
            Assert.IsTrue(AvatarAppearance.Selectable("butcher", Owned, Exists));
            Assert.IsFalse(AvatarAppearance.Selectable("warrior", Owned, Exists), "owned but no figure yet: figure coming");
            Assert.IsFalse(AvatarAppearance.Selectable("fire_worm", Owned, Exists), "a figure but not owned");
            Assert.IsFalse(AvatarAppearance.Selectable("", Owned, Exists));
        }

        [Test]
        public void TheStrip_ListsTheLadyFirst_ThenFigureCards_ThenLockedOnes()
        {
            AvatarAppearance.Look look = AvatarAppearance.Resolve("butcher", null, Owned, Exists);
            List<AvatarAppearance.StripSlot> strip = AvatarAppearance.BuildStrip(Owned, look, Exists);
            Assert.AreEqual(Owned.Count + 1, strip.Count, "every collected card is listed");
            Assert.IsTrue(strip[0].IsLady);
            Assert.AreEqual(new[] { "butcher", "novice_knight" }, strip.Skip(1).Where(s => !s.Locked).Select(s => s.Id).ToArray());
            Assert.IsTrue(strip.Skip(1).Where(s => s.Locked).All(s => s.Id == "warrior" || s.Id == "archer_elf"));
            int firstLocked = strip.FindIndex(s => s.Locked);
            Assert.IsTrue(strip.Skip(firstLocked).All(s => s.Locked), "locked slots come last");
            Assert.AreEqual("butcher", strip.Single(s => s.Selected).Id);
        }

        [Test]
        public void TheCosmeticLine_SaysItChangesNothing()
        {
            StringAssert.Contains("Cosmetic only", AvatarAppearance.CosmeticLine);
            StringAssert.Contains("stats", AvatarAppearance.CosmeticLine);
        }

        // ---------------------------------------------------------------- layout
        [Test]
        public void EveryMajorRegion_IsInsideTheSafeArea()
        {
            foreach (Rect r in Avatar3DLayout.MajorRegions)
            {
                Assert.GreaterOrEqual(r.xMin, Avatar3DLayout.Safe.xMin); Assert.LessOrEqual(r.xMax, Avatar3DLayout.Safe.xMax);
                Assert.GreaterOrEqual(r.yMin, Avatar3DLayout.Safe.yMin); Assert.LessOrEqual(r.yMax, Avatar3DLayout.Safe.yMax);
            }
        }

        [Test]
        public void TheMajorRegions_NeverOverlapEachOther()
        {
            Rect[] regions = Avatar3DLayout.MajorRegions;
            for (int a = 0; a < regions.Length; a++)
                for (int b = a + 1; b < regions.Length; b++)
                    Assert.IsFalse(regions[a].Overlaps(regions[b]), "region " + a + " overlaps region " + b);
        }

        [Test]
        public void TheFigureStandsOnTheDais_InFrontOfThePortal()
        {
            Rect box = Avatar3DLayout.FigureBox;
            Assert.GreaterOrEqual(box.yMax, 800f, "the dais spans about y 800-940: the figure's feet are on it");
            Assert.LessOrEqual(box.yMax, 940f);
            Assert.GreaterOrEqual(box.xMin, 200f); Assert.LessOrEqual(box.xMax, 1370f, "inside the dais width");
            float centre = (box.xMin + box.xMax) * 0.5f;
            Assert.That(centre, Is.InRange(390f, 1180f), "centred in front of the portal ring (about x 390-1180)");
        }

        [Test]
        public void TheStripSlot_IsAtLeastTheMinimumTapSize_AndFitsTheStripWidth()
        {
            Assert.LessOrEqual(Avatar3DLayout.StripSlotW, Avatar3DLayout.Strip.width);
            Assert.GreaterOrEqual(Avatar3DLayout.StripSlotW, 44f); Assert.GreaterOrEqual(Avatar3DLayout.StripSlotH, 44f);
            Assert.Greater(Avatar3DLayout.StripPitch, Avatar3DLayout.StripSlotH, "slots do not touch");
        }
    }
}

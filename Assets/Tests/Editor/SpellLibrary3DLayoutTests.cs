using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>WH-50: layout relationships of the Spell Library on the 3D kits: six socket rings, eight plinths, the action buttons and the pills, all inside the safe area and
    /// not overlapping; the seven measured detail rows lie inside the backdrop plate and never share a rect.</summary>
    public class SpellLibrary3DLayoutTests
    {
        private static readonly Rect Safe = SpellLoadoutPickerPresenter.L3SafeArea;

        private static Rect RingRect(Vector2 c)
        {
            float d = SpellLoadoutPickerPresenter.L3SocketRingDiameter;
            return new Rect(c.x - d * 0.5f, c.y - d * 0.5f, d, d);
        }

        private static void AssertInside(Rect r, string what)
        {
            Assert.GreaterOrEqual(r.xMin, Safe.xMin, what); Assert.GreaterOrEqual(r.yMin, Safe.yMin, what);
            Assert.LessOrEqual(r.xMax, Safe.xMax, what); Assert.LessOrEqual(r.yMax, Safe.yMax, what);
        }

        [Test]
        public void SixSocketRings_AreInsideTheSafeArea_AndDoNotOverlap()
        {
            Vector2[] centres = SpellLoadoutPickerPresenter.L3SocketRingCenters;
            Assert.AreEqual(6, centres.Length);
            for (int i = 0; i < centres.Length; i++)
            {
                AssertInside(RingRect(centres[i]), "socket ring " + i);
                for (int j = i + 1; j < centres.Length; j++) Assert.IsFalse(RingRect(centres[i]).Overlaps(RingRect(centres[j])), "rings " + i + " and " + j + " overlap");
            }
        }

        [Test]
        public void EightPlinths_AreInsideTheSafeArea_AndDoNotOverlap()
        {
            float[] xs = SpellLoadoutPickerPresenter.L3PlinthCenterX;
            Assert.AreEqual(8, xs.Length);
            var objects = new List<Rect>();
            var plinths = new List<Rect>();
            const float plinthW = 295f * SpellLoadoutPickerPresenter.L3PlinthScale, plinthH = 131f * SpellLoadoutPickerPresenter.L3PlinthScale;
            foreach (float x in xs)
            {
                objects.Add(new Rect(x - SpellLoadoutPickerPresenter.L3ObjectW * 0.5f, SpellLoadoutPickerPresenter.L3ObjectTop, SpellLoadoutPickerPresenter.L3ObjectW, SpellLoadoutPickerPresenter.L3ObjectH));
                plinths.Add(new Rect(x - plinthW * 0.5f, SpellLoadoutPickerPresenter.L3PlinthTop, plinthW, plinthH));
            }
            for (int i = 0; i < 8; i++)
            {
                AssertInside(objects[i], "row object " + i); AssertInside(plinths[i], "plinth " + i);
                for (int j = i + 1; j < 8; j++)
                {
                    Assert.IsFalse(objects[i].Overlaps(objects[j]), "objects " + i + " and " + j);
                    Assert.IsFalse(plinths[i].Overlaps(plinths[j]), "plinths " + i + " and " + j);
                }
            }
        }

        [Test]
        public void ActionButtons_AndSearchSortPills_AreInsideTheSafeArea_AndDoNotOverlap()
        {
            Vector4[] v = { SpellLoadoutPickerPresenter.L3ButtonBox1, SpellLoadoutPickerPresenter.L3ButtonBox2, SpellLoadoutPickerPresenter.L3ButtonBox3, SpellLoadoutPickerPresenter.L3SearchBox, SpellLoadoutPickerPresenter.L3SortBox };
            var rects = new List<Rect>();
            foreach (Vector4 b in v) rects.Add(new Rect(b.x, b.y, b.z, b.w));
            for (int i = 0; i < rects.Count; i++)
            {
                AssertInside(rects[i], "box " + i);
                for (int j = i + 1; j < rects.Count; j++) Assert.IsFalse(rects[i].Overlaps(rects[j]), "boxes " + i + " and " + j + " overlap");
            }
        }

        [Test]
        public void DetailRows_LieInsideThePlate_AndShareNoRect()
        {
            var rects = new List<Rect>();
            for (int i = 1; i <= 7; i++)
            {
                PlateField f = PlateTextField.Load("SpellLibrary_Backdrop_1920x1080", "stat_row_" + i + "_text", "UI/plate_text_fields_spelllibrary3dv1");
                var r = Rect.MinMaxRect(f.x0, f.y0, f.x1, f.y1);
                Assert.GreaterOrEqual(r.xMin, 0f); Assert.GreaterOrEqual(r.yMin, 0f); Assert.LessOrEqual(r.xMax, 1f); Assert.LessOrEqual(r.yMax, 1f);
                rects.Add(r);
            }
            for (int i = 0; i < rects.Count; i++)
                for (int j = i + 1; j < rects.Count; j++) Assert.IsFalse(rects[i].Overlaps(rects[j]), "rows " + i + " and " + j);
        }

        [Test]
        public void EveryCatalogSpell_IsInExactlyOneCategory_WithTheLockedCounts()
        {
            var catalog = AvatarSpell.CreateCatalog().Where(s => !string.IsNullOrEmpty(s.Id)).ToList();
            Assert.AreEqual(36, catalog.Count);
            var counts = new int[6];
            foreach (AvatarSpell s in catalog)
            {
                Assert.IsTrue(SpellLoadoutPickerPresenter.L3CategoryById.ContainsKey(s.Id), s.Id + " has no category");
                int c = SpellLoadoutPickerPresenter.L3CategoryOf(s.Id);
                Assert.That(c, Is.InRange(1, 5), s.Id);
                counts[c]++;
            }
            Assert.AreEqual(36, SpellLoadoutPickerPresenter.L3CategoryById.Count, "the table holds exactly the catalogue");
            CollectionAssert.AreEqual(new[] { 14, 5, 9, 4, 4 }, new[] { counts[1], counts[2], counts[3], counts[4], counts[5] });
        }

        [Test]
        public void ObjectFit_IsHeightFirst_NeverDistorted_AndNeverWiderThanTheCap()
        {
            foreach (float aspect in new[] { 0.57f, 0.73f, 0.85f, 1.03f })
            {
                SpellLoadoutPickerPresenter.L3FitSize(aspect, out float w, out float h);
                Assert.AreEqual(aspect, w / h, 0.001f, "aspect kept");
                Assert.LessOrEqual(w, SpellLoadoutPickerPresenter.L3ObjectMaxW + 0.01f);
                Assert.LessOrEqual(h, SpellLoadoutPickerPresenter.L3ObjectH + 0.01f);
            }
            SpellLoadoutPickerPresenter.L3FitSize(0.6f, out float w0, out float h0);
            Assert.AreEqual(SpellLoadoutPickerPresenter.L3ObjectH, h0, 0.01f, "a narrow object fills the slot height");
        }

        [Test]
        public void TheSixGroupObjects_LoadForTheLaterGroupChip()
        {
            Assert.AreEqual(6, SpellLoadoutPickerPresenter.L3GroupObjectIds.Length);
            foreach (string id in SpellLoadoutPickerPresenter.L3GroupObjectIds)
                Assert.IsNotNull(SpellLoadoutPickerPresenter.L3GroupObject(id), "group object " + id);
        }
    }
}

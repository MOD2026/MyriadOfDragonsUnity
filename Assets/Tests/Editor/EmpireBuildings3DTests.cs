using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-124: written, NOT run. Castle, Barracks, Gate and Storage use the 3D sprites (Buildings3D, GUI-94); the other seven stay on BuildingsV2 until UX delivers batches 2 and 3. Footprints stay the data truth.</summary>
    public class EmpireBuildings3DTests
    {
        private static EmpireBaseMap Map()
        {
            TextAsset ta = Resources.Load<TextAsset>("Config/empire_base_map");
            Assert.IsNotNull(ta, "Config/empire_base_map is missing");
            return EmpireBaseMap.Parse(ta.text);
        }

        private static EmpireGrid Grid(EmpireBaseMap m)
        {
            TextAsset ta = Resources.Load<TextAsset>("Config/empire_grid");
            EmpireGrid g = EmpireGrid.Parse(ta != null ? ta.text : null);
            m.ApplyFootprints(g);
            return g;
        }

        private static System.Func<string, Vector2?> RealTextures() => path =>
        {
            Texture2D t = Resources.Load<Texture2D>(path);
            return t != null ? new Vector2(t.width, t.height) : (Vector2?)null;
        };

        [Test]
        public void TheTenTieredBuildings_ResolveToThe3DSprite_AndTheOtherToBuildingsV2()
        {
            EmpireBaseMap m = Map();
            Assert.AreEqual(10, m.Register3D(RealTextures()), "all ten Buildings3D textures are in Resources");
            foreach (string kind in EmpireBaseMap.Kinds3D)
            {
                Assert.IsTrue(m.Uses3D(kind), kind);
                Assert.AreEqual("UI/Empire/Buildings3D/" + kind, m.SpriteResFor(kind), kind);
                Assert.AreEqual("UI/Empire/Buildings3D/" + kind + "_T1", m.SpriteResFor(kind, 5), kind); Assert.AreEqual("UI/Empire/Buildings3D/" + kind, m.SpriteResFor(kind, 15), kind); Assert.AreEqual("UI/Empire/Buildings3D/" + kind + "_T3", m.SpriteResFor(kind, 25), kind);      // CR-315: tiers by level
                Assert.IsNotNull(Resources.Load<Texture2D>(m.SpriteResFor(kind)), kind + " 3D texture loads");
            }
            var others = m.Sprites.Keys.Where(k => !EmpireBaseMap.Kinds3D.Contains(k)).ToList();
            Assert.AreEqual(1, others.Count, "eleven buildings in the sprite table, ten of them in 3D: " + string.Join(",", m.Sprites.Keys));
            foreach (string kind in others)
            {
                Assert.IsFalse(m.Uses3D(kind), kind);
                Assert.AreEqual("UI/Empire/BuildingsV2/" + kind, m.SpriteResFor(kind), kind);
            }
        }

        [Test]
        public void AMissing3DTexture_FallsBackToBuildingsV2_ForThatKindOnly()
        {
            EmpireBaseMap m = Map();
            int n = m.Register3D(path => path.EndsWith("/Gate") ? (Vector2?)null : new Vector2(600f, 500f));
            Assert.AreEqual(9, n);
            Assert.AreEqual("UI/Empire/BuildingsV2/Gate", m.SpriteResFor("Gate"));
            Assert.AreEqual("UI/Empire/Buildings3D/Castle", m.SpriteResFor("Castle"));
            Assert.AreEqual(0, Map().Register3D(null), "no loader: nothing is switched");
        }

        [Test]
        public void Footprints_StayTheDataTruth_NotTheSpritePixels()
        {
            EmpireBaseMap m = Map();
            var v2 = m.Sprites.ToDictionary(kv => kv.Key, kv => new Vector2Int(kv.Value.Fw, kv.Value.Fh));
            m.Register3D(RealTextures());
            foreach (string kind in EmpireBaseMap.Kinds3D)
            {
                EmpireSpriteInfo i = m.SpriteOf(kind);
                Assert.AreEqual(v2[kind].x, i.Fw, kind + " Fw"); Assert.AreEqual(v2[kind].y, i.Fh, kind + " Fh");
            }
            EmpireGrid g = Grid(m);
            Assert.AreEqual(v2["Castle"], g.Footprints["Castle"], "the grid takes the data footprint, whichever sprite is drawn");
        }

        [Test]
        public void A3DSprite_StandsOnItsFootprint_BottomCentreOnTheFrontEdge_AndScalesToTheFootprintWidth()
        {
            EmpireBaseMap m = Map();
            m.Register3D(RealTextures());
            EmpireGrid g = Grid(m);
            var placed = new Dictionary<string, Vector2Int>(m.Resolve(g, null)) { { "Storage", new Vector2Int(5, 5) } };      // CR-131 (D394): saved placements are authoritative, so the default Castle / Gate / Barracks are carried over and Storage is placed as a player would
            var resolved = m.Resolve(g, placed);
            int checkedKinds = 0;
            foreach (string kind in EmpireBaseMap.Kinds3D)
            {
                if (!resolved.TryGetValue(kind, out Vector2Int anchor)) continue;      // CR-528: placements are authoritative (CR-131), so a kind the player has not placed has no sprite rect
                checkedKinds++;
                Rect r = m.SpriteRect(g, kind, anchor);
                RectInt fp = g.Footprint(kind, anchor);
                Vector2 centre = g.FootprintCentre(kind, anchor);
                Assert.AreEqual(centre.x, r.center.x, 0.5f, kind + ": centred on the footprint");
                Assert.AreEqual(centre.y + fp.height * g.CellHeight * 0.5f, r.yMax, 0.5f, kind + ": the sprite's bottom edge is the footprint's front-bottom edge");
                float footprintWidth = fp.width * g.CellSize;
                Assert.LessOrEqual(r.width, footprintWidth * m.SpriteFill + 0.5f, kind + ": never wider than the footprint x fill");
                Assert.Greater(r.width, 0f, kind);
            }
            Assert.GreaterOrEqual(checkedKinds, 4, "Castle, Gate, Barracks and the placed Storage");
        }

        [Test]
        public void AV2Sprite_KeepsItsOldPlacement_WhenNo3DIsRegistered()
        {
            EmpireBaseMap a = Map(), b = Map();
            b.Register3D(RealTextures());
            EmpireGrid g = Grid(a);
            Vector2Int anchor = new Vector2Int(5, 5);     // the placement maths only needs a cell
            string kindOnV2 = "GuildHall";      // CR-315 put all ten of EmpireBaseMap.Kinds3D on the 3D art; the one kind still drawn from BuildingsV2 is not in that list
            Assert.IsFalse(System.Array.IndexOf(EmpireBaseMap.Kinds3D, kindOnV2) >= 0, "Setup: this kind must not be a 3D kind");
            Rect before = a.SpriteRect(g, kindOnV2, anchor), after = b.SpriteRect(g, kindOnV2, anchor);
            Assert.AreEqual(before, after, "a building still on BuildingsV2 does not move");
            Assert.AreEqual(a.BaseCentre(g, kindOnV2, anchor), b.SpritePivot(g, kindOnV2, anchor));
        }
    }
}

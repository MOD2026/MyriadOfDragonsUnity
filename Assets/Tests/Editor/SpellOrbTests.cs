using System;
using MyriadOfDragons.Battle;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-485: the plain logic of the 3D spell orb: category and colour per effect and school, the particle budget, the gem mesh. Not compiled or run here.</summary>
    public class SpellOrbTests
    {
        [Test]
        public void EverySpellEffect_BelongsToOneOfTheFiveCategories_AndEveryCategoryHasConfig()
        {
            SpellOrbConfig cfg = SpellOrbConfig.Parse(Resources.Load<TextAsset>(SpellOrbConfig.Resource).text);
            foreach (SpellEffect e in Enum.GetValues(typeof(SpellEffect)))
            {
                string cat = SpellOrbConfig.CategoryOf(e);
                CollectionAssert.Contains(SpellOrbConfig.CategoryIds, cat, e.ToString());
                Assert.AreEqual(cat, cfg.Find(cat).id, "config for " + cat);
            }
            foreach (string id in SpellOrbConfig.CategoryIds) Assert.AreEqual(id, cfg.Find(id).id);
        }

        [Test]
        public void TheFiveCategories_HaveFiveDifferentColours_AndASchoolTintMovesTheColourButKeepsTheCategory()
        {
            SpellOrbConfig cfg = SpellOrbConfig.Parse(Resources.Load<TextAsset>(SpellOrbConfig.Resource).text);
            var seen = new System.Collections.Generic.HashSet<Color>();
            foreach (string id in SpellOrbConfig.CategoryIds) seen.Add(cfg.ColourOf(id, SpellSchool.Andras));
            Assert.AreEqual(5, seen.Count);
            Assert.AreNotEqual(cfg.ColourOf("damage", SpellSchool.Andras), cfg.ColourOf("damage", SpellSchool.Pnevmas), "schools read apart");
            Color heal = cfg.ColourOf("heal", SpellSchool.Ktini); Assert.Greater(heal.g, heal.r, "heal stays green-ish");
            Color dmg = cfg.ColourOf("damage", SpellSchool.Ktini); Assert.Greater(dmg.r, dmg.b, "damage stays warm");
        }

        [Test]
        public void TheParticleBudget_NeverExceeds120_WhateverTheFileSaysAndHowManyOrbsAreAlive()
        {
            SpellOrbConfig big = SpellOrbConfig.Parse("{\"maxParticlesTotal\":5000,\"categories\":[{\"id\":\"damage\",\"count\":500}]}");
            Assert.LessOrEqual(big.maxParticlesTotal, 120);
            SpellOrbConfig cfg = SpellOrbConfig.Parse(Resources.Load<TextAsset>(SpellOrbConfig.Resource).text);
            foreach (string id in SpellOrbConfig.CategoryIds)
                for (int orbs = 1; orbs <= 12; orbs++) Assert.LessOrEqual(orbs * cfg.ParticlesPerOrb(id, orbs), 120, id + " x" + orbs);
            Assert.GreaterOrEqual(cfg.ParticlesPerOrb("damage", 1), cfg.ParticlesPerOrb("damage", 3), "more orbs, fewer particles each");
            Assert.AreEqual(0, SpellOrbConfig.Parse("{\"maxParticlesTotal\":0,\"categories\":[{\"id\":\"damage\",\"count\":9}]}").ParticlesPerOrb("damage", 1));
        }

        [Test]
        public void ABrokenFile_FallsBackToTheBuiltInDefaults()
        {
            Assert.AreEqual(5, SpellOrbConfig.Parse("not json").categories.Length);
            Assert.AreEqual(5, SpellOrbConfig.Parse(null).categories.Length);
            Assert.AreEqual(Color.white, SpellOrbConfig.Hex("zz"));
            Assert.AreEqual(1f, SpellOrbConfig.Hex("FF0000").r, 0.001f);
        }

        [Test]
        public void TheGem_IsATwentyFaceFacetedIcosahedron_WithOutwardFlatNormals()
        {
            OrbMesh.Icosahedron(0.5f, out Vector3[] v, out int[] t, out Vector3[] n);
            Assert.AreEqual(OrbMesh.Vertices, v.Length); Assert.AreEqual(OrbMesh.Faces * 3, t.Length); Assert.AreEqual(v.Length, n.Length);
            foreach (Vector3 p in v) Assert.AreEqual(0.5f, p.magnitude, 0.001f);
            for (int f = 0; f < OrbMesh.Faces; f++)
            {
                Vector3 a = v[f * 3], b = v[f * 3 + 1], c = v[f * 3 + 2], nn = n[f * 3];
                Assert.AreEqual(nn, n[f * 3 + 1]); Assert.AreEqual(nn, n[f * 3 + 2]); Assert.AreEqual(1f, nn.magnitude, 0.001f);
                Assert.Greater(Vector3.Dot(nn, a + b + c), 0f, "outward, face " + f);
                Assert.Greater(Vector3.Dot(Vector3.Cross(b - a, c - a).normalized, nn), 0.99f, "winding matches the normal, face " + f);
            }
        }

        [Test]
        public void TheLibraryOrb_StandsOnADais_TheBattleCastOrbDoesNot()
        {
            SpellOrbConfig cfg = SpellOrbConfig.Parse(Resources.Load<TextAsset>(SpellOrbConfig.Resource).text);
            var root = new GameObject("OrbDaisRoot");
            try
            {
                string cat = SpellOrbConfig.CategoryOf(SpellEffect.LaneDamage);
                SpellOrbRig plain = SpellOrbRig.Build(root.transform, cfg, cat, SpellSchool.Andras, 0, true);
                SpellOrbRig onDais = SpellOrbRig.Build(root.transform, cfg, cat, SpellSchool.Andras, 0, true, true);
                Assert.IsNull(plain.Dais, "the cast orb flies free");
                Assert.NotNull(onDais.Dais, "the library orb has a dais");
                Assert.Less(onDais.Dais.localPosition.y, onDais.Gem.localPosition.y, "the dais is under the gem");
                Assert.IsNull(onDais.Dais.GetComponent<Collider>(), "no collider on a UI prop");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}

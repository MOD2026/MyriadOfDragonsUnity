using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-122 (D383): written, NOT run. The Empire ground is BareLandBase3D (1920x1080) with BareLandBase (1672x941) as the fallback; the map data keeps its own 1672x941 frame, so no plot, path, occluder or overlay moves.</summary>
    public class EmpireGroundSwitchTests
    {
        private static EmpireBaseMap Map()
        {
            TextAsset ta = Resources.Load<TextAsset>("Config/empire_base_map");
            Assert.IsNotNull(ta, "Config/empire_base_map is missing");
            return EmpireBaseMap.Parse(ta.text);
        }

        [Test]
        public void TheNewGround_IsUsedWhenItExists_AndTheOldOneWhenItDoesNot()
        {
            EmpireBaseMap m = Map();
            Assert.AreEqual(EmpireBaseMap.Ground3D2xRes, m.ResolveGroundRes(p => true), "CR-141: the 2x ground wins when it exists");
            Assert.AreEqual("UI/Empire/BareLandBase3D", m.ResolveGroundRes(p => p == "UI/Empire/BareLandBase3D"), "without the 2x file the 1920 ground is used");
            Assert.AreEqual("UI/Empire/BareLandBase3D", m.ResolveGroundRes(p => p != EmpireBaseMap.Ground3D2xRes && p != m.BaseRes));
            Assert.AreEqual(m.BaseRes, m.ResolveGroundRes(p => p == m.BaseRes), "the fallback is the old base image");
            Assert.AreEqual("UI/Empire/BareLandBase", m.BaseRes);
            Assert.AreEqual(m.BaseRes, m.ResolveGroundRes(null));
        }

        [Test]
        public void TheDataFrame_StaysTheOldImage_SoNothingMoves()
        {
            EmpireBaseMap m = Map();
            Assert.AreEqual(new Vector2(1672f, 941f), m.BaseSize, "the json's coordinates are in the 1672x941 frame; they are not rescaled for the new ground");
            Assert.AreEqual(LivingPaths.SceneW / 1672f, m.Scale, 0.0001f);
        }

        [Test]
        public void GroundScale_IsOneForTheNewGround_AndAboutOnePointOneFiveForTheOld()
        {
            Assert.AreEqual(1f, EmpireBaseMap.GroundScale(1920f), 0.0001f);
            Assert.AreEqual(1920f / 1672f, EmpireBaseMap.GroundScale(1672f), 0.0001f);
        }

        [Test]
        public void BothGrounds_CoverTheSameSceneWithTheSameAspect()
        {
            Texture2D n = Resources.Load<Texture2D>("UI/Empire/BareLandBase3D");
            Texture2D o = Resources.Load<Texture2D>("UI/Empire/BareLandBase");
            Assert.IsNotNull(n, "BareLandBase3D is missing"); Assert.IsNotNull(o, "BareLandBase (the fallback) is missing");
            // MT-119 caps the imported texture (1024x576), so the size is not asserted: the ground keeps the 16:9 shape of the scene and is no larger than its 1920x1080 source
            Assert.AreEqual(1920f / 1080f, n.width / (float)n.height, 0.002f);
            Assert.LessOrEqual(n.width, 1920); Assert.LessOrEqual(n.height, 1080);
            Assert.AreEqual(o.width / (float)o.height, n.width / (float)n.height, 0.002f, "the composition is stretched over the same 16:9 scene, so a point keeps its place");
        }

        [Test]
        public void ADataPoint_LandsOnTheSameScenePixel_WhicheverGroundIsDrawn()
        {
            EmpireBaseMap m = Map();
            Vector2 gate = m.FixedSpots["Gate"];
            Vector2 scene = gate * m.Scale;
            float u = gate.x / m.BaseSize.x, v = gate.y / m.BaseSize.y;                     // the point as a fraction of the picture
            Assert.AreEqual(u * LivingPaths.SceneW, scene.x, 0.5f);
            Assert.AreEqual(v * LivingPaths.SceneH, scene.y, 2f, "the old frame is 0.06 percent off 16:9, well under a pixel at the Gate");
        }

        [Test]
        public void TheTextureCheck_NamesBothFiles()
        {
            var i = new EmpireHomeInputs { BaseSceneFlag = true, HomeFlag = true, MapJson = true, BaseTexture = false, CastleTexture = true };
            EmpireHomeTakeover.Decision d = EmpireHomeTakeover.Decide(i);
            Assert.IsFalse(d.Takeover);
            StringAssert.Contains("BareLandBase3D", d.Reason); StringAssert.Contains("BareLandBase", d.Reason);
        }
    }
}

using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-451: weapon sockets. Relationships only (data parse, side selection, offsets applied, no-ops). Written without a Unity run (cr-440 has no Library): NOT compiled or run here.</summary>
    public class BattleFigureWeaponTests
    {
        private BattleMotionData _saved;
        private System.Func<string, GameObject> _loader;
        private GameObject _root;

        [SetUp] public void SetUp() { _saved = BattleMotion.Data; _loader = BattleFigureWeapon.Loader; }
        [TearDown]
        public void TearDown()
        {
            BattleMotion.SetDataForTests(_saved); BattleFigureWeapon.Loader = _loader;
            if (_root != null) Object.DestroyImmediate(_root);
        }

        private static BattleMotionData WithWeapon(string id, string side, Vector3 pos, Vector3 euler, float scale)
        {
            var d = new BattleMotionData();
            d.weapons = new[] { new BattleMotionData.Weapon { figureId = id, handSide = side, localPos = pos, localEuler = euler, scale = scale } };
            return d;
        }

        [Test]
        public void TheWeaponsBlock_ParsesFromJson()
        {
            BattleMotionData d = BattleMotionData.Parse("{\"weapons\":[{\"figureId\":\"cleric\",\"handSide\":\"left\",\"localPos\":{\"x\":1,\"y\":2,\"z\":3},\"localEuler\":{\"x\":10,\"y\":20,\"z\":30},\"scale\":0.5}]}");
            Assert.AreEqual(1, d.weapons.Length);
            Assert.AreEqual("cleric", d.weapons[0].figureId); Assert.AreEqual("left", d.weapons[0].handSide);
            Assert.AreEqual(new Vector3(1, 2, 3), d.weapons[0].localPos); Assert.AreEqual(new Vector3(10, 20, 30), d.weapons[0].localEuler); Assert.AreEqual(0.5f, d.weapons[0].scale);
        }

        [Test]
        public void TheShippedData_GivesEveryWeaponAKnownSide()
        {
            BattleMotionData d = BattleMotionData.Parse(Resources.Load<TextAsset>("Config/battle_motion").text);
            Assert.Greater(d.weapons.Length, 0);
            foreach (BattleMotionData.Weapon w in d.weapons) Assert.IsTrue(w.handSide == "left" || w.handSide == "right", w.figureId);
        }

        [Test]
        public void TheSide_SelectsTheMatchingHandBone()
        {
            Assert.AreEqual(HumanBodyBones.LeftHand, BattleFigureWeapon.BoneFor("left"));
            Assert.AreEqual(HumanBodyBones.LeftHand, BattleFigureWeapon.BoneFor("LEFT"));
            Assert.AreEqual(HumanBodyBones.RightHand, BattleFigureWeapon.BoneFor("right"));
            Assert.AreEqual(HumanBodyBones.RightHand, BattleFigureWeapon.BoneFor(null));
        }

        [Test]
        public void Attach_ParentsToTheChosenHand_AndAppliesTheOffsets()
        {
            _root = new GameObject("root");
            var left = new GameObject("L").transform; var right = new GameObject("R").transform;
            left.SetParent(_root.transform); right.SetParent(_root.transform);
            BattleMotion.SetDataForTests(WithWeapon("axe_man", "left", new Vector3(0.1f, 0.2f, 0.3f), new Vector3(0, 90, 0), 2f));
            BattleFigureWeapon.Loader = id => new GameObject("prefab_" + id);
            Transform w = BattleFigureWeapon.Attach("axe_man", b => b == HumanBodyBones.LeftHand ? left : b == HumanBodyBones.RightHand ? right : null);
            Assert.IsNotNull(w);
            Assert.AreSame(left, w.parent);
            Assert.AreEqual(new Vector3(0.1f, 0.2f, 0.3f), w.localPosition);
            Assert.AreEqual(0f, Quaternion.Angle(Quaternion.Euler(0, 90, 0), w.localRotation), 0.01f);
            Assert.AreEqual(Vector3.one * 2f, w.localScale);
        }

        [Test]
        public void Attach_IsANoOp_WithoutAnAnimator_AnEntry_ABone_OrAPrefab()
        {
            BattleMotion.SetDataForTests(WithWeapon("axe_man", "right", Vector3.zero, Vector3.zero, 1f));
            BattleFigureWeapon.Loader = id => new GameObject("prefab_" + id);
            Assert.IsNull(BattleFigureWeapon.Attach("axe_man", (Animator)null), "no Animator");
            _root = new GameObject("root");
            Assert.IsNull(BattleFigureWeapon.Attach("axe_man", _root.AddComponent<Animator>()), "an Animator with no humanoid avatar has no hand bone");
            Assert.IsNull(BattleFigureWeapon.Attach("nobody", b => _root.transform), "no data entry for that figure");
            Assert.IsNull(BattleFigureWeapon.Attach("axe_man", b => null), "no bone");
            BattleFigureWeapon.Loader = id => null;
            Assert.IsNull(BattleFigureWeapon.Attach("axe_man", b => _root.transform), "no weapon prefab");
        }
    }
}

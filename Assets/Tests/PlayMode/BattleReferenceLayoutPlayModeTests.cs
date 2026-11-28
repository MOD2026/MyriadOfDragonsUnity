using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// The reference Battle layout in a live, running Battle (real frames, real GraphicRaycaster): the frozen Sept 22 board rects still hold, the
    /// enemy is drawn as identity-free card backs, skill orbs sit in the left label column and the reinforcement orb in the right column, and each
    /// control OWNS the tap at its own centre (nothing drawn on top steals it).
    /// </summary>
    public class BattleReferenceLayoutPlayModeTests
    {
        private string _scratch;
        private static GameObject _canvasGo;
        private static Camera _camera;
        private static RenderTexture _rt;
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            _scratch = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "MoDRefLayoutPlay_" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(_scratch);
            SaveSystem.OverrideRootDirectoryForTests(_scratch);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) Object.Destroy(go);
            if (_rt != null) { _rt.Release(); Object.Destroy(_rt); _rt = null; }
            _spawned.Clear();
            BattleEntryPlayModeTests.DestroyEverythingBootstrapMade();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratch != null && System.IO.Directory.Exists(_scratch)) System.IO.Directory.Delete(_scratch, true);
        }

        private static readonly Lane[] Lanes = { Lane.Front, Lane.Middle, Lane.Back };

        private IEnumerator Enter(System.Action<GameBootstrap> ready)
        {
            var go = new GameObject("RefLayoutPlay");
            _spawned.Add(go);
            GameBootstrap b = go.AddComponent<GameBootstrap>();
            b.Initialize();
            b.StartApprovedTutorialBattle();
            b.SkipAllCinematicsForTests();
            BattleController c = b.Battle;
            b.HandCardPressedForTests(c.PlayerState.Hand.First(x => x.Id == "warrior")); b.LanePressedForTests(Lane.Front);
            b.HandCardPressedForTests(c.PlayerState.Hand.First(x => x.Id == "novice_knight")); b.LanePressedForTests(Lane.Middle);
            b.HandCardPressedForTests(c.PlayerState.Hand.First(x => x.Id == "goblin_caster")); b.LanePressedForTests(Lane.Back);
            b.StartBattleForTests();
            yield return null;
            // Render the canvas through a 1920x1080 camera so it has the true reference size whatever the Game view is (batch mode is 640x480).
            var camGo = new GameObject("RefLayoutCamera", typeof(Camera));
            _spawned.Add(camGo);
            _camera = camGo.GetComponent<Camera>();
            _camera.targetTexture = new RenderTexture(1920, 1080, 16);
            _rt = _camera.targetTexture;
            // Every root canvas (the loader may also have made its own) renders through the same 1920x1080 camera.
            foreach (Canvas cv in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!cv.isRootCanvas) continue;
                cv.renderMode = RenderMode.ScreenSpaceCamera;
                cv.worldCamera = _camera;
                var sc = cv.GetComponent<CanvasScaler>();
                if (sc != null) sc.enabled = false;
            }
            GameObject canvasGo = b.SpellRowButtonForTests(0).GetComponentInParent<Canvas>().rootCanvas.gameObject;
            _canvasGo = canvasGo;
            yield return null;
            yield return null;
            yield return new WaitForSeconds(1.5f); // let any entrance motion settle
            b.ApplyBattleLayoutProfileForTests(1920, 1080);
            foreach (RectTransform rt in canvasGo.GetComponentsInChildren<RectTransform>(true).OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            ready(b);
        }

        private static Rect Px(RectTransform r)
        {
            var canvas = (RectTransform)_canvasGo.transform;
            var c = new Vector3[4];
            r.GetWorldCorners(c);
            Vector2[] p = c.Select(v => (Vector2)canvas.InverseTransformPoint(v)).ToArray();
            Rect cr = canvas.rect;
            // The Game view is not always 16:9, so measure in the 1920x1080 reference frame (every rect is anchored fractionally).
            float sx = 1920f / cr.width, sy = 1080f / cr.height;
            return Rect.MinMaxRect((p.Min(v => v.x) - cr.xMin) * sx, (cr.yMax - p.Max(v => v.y)) * sy, (p.Max(v => v.x) - cr.xMin) * sx, (cr.yMax - p.Min(v => v.y)) * sy);
        }

        private static GameObject TopHitAt(Vector2 screenPoint)
        {
            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = screenPoint }, results);
            return results.Count > 0 ? results[0].gameObject : null;
        }

        private static bool InsideOf(RectTransform outer, RectTransform inner)
        {
            var oc = new Vector3[4]; var ic = new Vector3[4];
            outer.GetLocalCorners(oc);
            inner.GetWorldCorners(ic);
            foreach (Vector3 w in ic) { Vector3 l = outer.InverseTransformPoint(w); if (l.x < oc[0].x - 0.5f || l.x > oc[2].x + 0.5f || l.y < oc[0].y - 0.5f || l.y > oc[2].y + 0.5f) return false; }
            return true;
        }

        private static Vector2 Screen(RectTransform r) => RectTransformUtility.WorldToScreenPoint(_camera, r.TransformPoint(r.rect.center));

        [UnityTest]
        public IEnumerator FrozenBoardRects_Hold_AndTheEnemyIsDrawnAsIdentityFreeBacks()
        {
            GameBootstrap gb = null;
            yield return Enter(b => gb = b);
            Transform canvas = _canvasGo.transform;
            float[] rowY = { 174f, 342f, 510f };
            for (int i = 0; i < 3; i++)
            {
                Rect row = Px((RectTransform)canvas.GetComponentsInChildren<Transform>(true).First(t => t.name == "BoardRow_Player_" + Lanes[i]));
                Assert.AreEqual(178f, row.x, 1.6f); Assert.AreEqual(rowY[i], row.y, 1.6f);
                Assert.AreEqual(1246f, row.width, 1.6f); Assert.AreEqual(152f, row.height, 1.6f);

                RectTransform strip = gb.EnemyOccupancyRowForTests(Lanes[i]);
                Assert.IsEmpty(strip.GetComponentsInChildren<Text>(true), "no name, class, rarity, cost, ATK, HP or id");
                foreach (Image img in strip.GetComponentsInChildren<Image>(true))
                {
                    Assert.IsFalse(img.raycastTarget);
                    Assert.IsTrue(img.sprite == null || img.sprite.name == "ArcaneCardBack" || img.sprite.name == "ArcaneRuneWell", img.name);
                }
                Assert.AreEqual(3, strip.childCount, "three slots per lane");
            }
            int backs = Lanes.Sum(l => gb.EnemyOccupancyRowForTests(l).Cast<Transform>().Count(t => t.name == "EnemyOccupied"));
            Assert.AreEqual(Lanes.Sum(l => gb.Battle.EnemyState.Lanes[l].Cards.Where(u => u.IsAlive).Sum(u => u.Definition.SlotWeight)), backs, "occupancy is the real enemy state");
        }

        [UnityTest]
        public IEnumerator SkillOrbs_AreLeft_ReinforcementOrbIsRight_AndEachOwnsItsOwnTap()
        {
            GameBootstrap gb = null;
            yield return Enter(b => gb = b);
            // The full-screen modals (deck-blocked notice, tutorial teaching blocker) are not part of this layout; take them out so the controls are measured bare.
            foreach (Transform t in _canvasGo.GetComponentsInChildren<Transform>(true)) if (t.name == "DeckBlockedOverlay" || t.name == "TutorialTeachingOverlay") t.gameObject.SetActive(false);
            var spellRail = (RectTransform)_canvasGo.GetComponentsInChildren<Transform>(true).First(t => t.name == "SpellRail");
            Rect railRect = Px(spellRail);
            if (gb.TutorialFullScreenBlockerForTests != null) gb.TutorialFullScreenBlockerForTests.raycastTarget = false;
            int active = 0;
            for (int i = 0; i < gb.SpellRailSlotCountForTests; i++)
            {
                if (!gb.SpellRailRowActiveForTests(i)) continue;
                Button orb = gb.SpellRowButtonForTests(i);
                                Assert.IsTrue(InsideOf(spellRail, (RectTransform)orb.transform), "skill orb " + i + " sits inside the label-column rail; chain=" + string.Join("/", orb.transform.GetComponentsInParent<Transform>().Reverse().Select(t => t.name + "@" + t.lossyScale.x.ToString("0.###") + ((RectTransform)t).rect.size)) + " rail@" + spellRail.lossyScale.x);
                Assert.LessOrEqual(railRect.xMax, 178f + 1f, "and the rail is left of the board");
                GameObject hit = TopHitAt(Screen((RectTransform)orb.transform));
                Assert.IsNotNull(hit, "orb " + i);
                Assert.IsTrue(hit.transform.IsChildOf(orb.transform) || hit == orb.gameObject, $"orb {i} owns its tap, not '{string.Join("/", hit.GetComponentsInParent<Transform>().Reverse().Select(t => t.name))}'");
                active++;
            }
            Assert.Greater(active, 0);

            Button reinforce = gb.ReinforcementRailForTests.Find("ReinforcementOrb").GetComponent<Button>();
            Assert.IsTrue(InsideOf(gb.ReinforcementRailForTests, (RectTransform)reinforce.transform), "reinforcement orb sits inside its rail");
            Assert.Greater(Px(gb.ReinforcementRailForTests).xMin, 1400f, "reinforcement rail right of the board");
            if (gb.TutorialFullScreenBlockerForTests != null) gb.TutorialFullScreenBlockerForTests.raycastTarget = false;
            GameObject rh = TopHitAt(Screen((RectTransform)reinforce.transform));
            Assert.IsTrue(rh != null && rh.GetComponentInParent<Button>() != null && rh.GetComponentInParent<Button>().name == "ReinforcementOrb", "reinforcement orb owns its tap, pt=" + Screen((RectTransform)reinforce.transform) + " cam=" + _camera.pixelWidth + "x" + _camera.pixelHeight + " hit=" + (rh == null ? "none" : string.Join("/", rh.GetComponentsInParent<Transform>().Reverse().Select(t => t.name))));
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// P2480: two geometry tests behind the UI gate findings of P2469. (1) The three board lane buttons (Lane_Front, Lane_Middle, Lane_Back) must be tappable in the SHOWN states: formation and combat. The gate captured them right after Initialize(), where they were
    /// zero-area. The rects of the lane buttons, their BoardRow parent and grandparent are logged in every state ("[P2480-LANE]"). If a state other than the pre-show one fails, it is a real bug. (2) The building detail builds for EVERY building with a baked
    /// prefab (the P2475 fix: the baked render goes on its own WindowRender child).
    /// UNVERIFIED when written: the author could not run Unity.
    /// </summary>
    public sealed class P2480UiGeometryTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratch;

        [SetUp]
        public void SetUp()
        {
            GameBootstrap.ForcePhoneLayoutForTests = false; BattleArenaV3Layout.SetPhone(null);
            _scratch = Path.Combine(Path.GetTempPath(), "MyriadP2480_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_scratch);
            SaveSystem.OverrideRootDirectoryForTests(_scratch); SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            GameBootstrap.ForcePhoneLayoutForTests = false; BattleArenaV3Layout.SetPhone(null);
            EmpireBuildingDetailPresenter.ForceGenericShellForTests = false;
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
            foreach (Canvas c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject);
            StringTable.SetLanguage("en"); StringTable.ClearLanguageChosenForTests();
            SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
            if (_scratch != null && Directory.Exists(_scratch)) Directory.Delete(_scratch, true);
        }

        // ---------------- 1) the lane buttons ----------------

        private static void Relayout()
        {
            GameObject canvasGo = GameObject.Find("Canvas");
            if (canvasGo == null) return;
            Canvas.ForceUpdateCanvases();
            foreach (RectTransform rt in canvasGo.GetComponentsInChildren<RectTransform>(true).OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length)) LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>The rect of a transform in the canvas space of the 1920x1080 reference (x to the right, y down from the top), or an empty rect.</summary>
        private static Rect InCanvas(RectTransform rt, RectTransform canvasRect)
        {
            if (rt == null || canvasRect == null) return new Rect();
            var corners = new Vector3[4]; rt.GetWorldCorners(corners);
            Vector2 a = canvasRect.InverseTransformPoint(corners[0]), b = canvasRect.InverseTransformPoint(corners[2]);
            float x0 = Mathf.Min(a.x, b.x), x1 = Mathf.Max(a.x, b.x), y0 = Mathf.Min(a.y, b.y), y1 = Mathf.Max(a.y, b.y);
            return new Rect(x0 - canvasRect.rect.xMin, canvasRect.rect.yMax - y1, x1 - x0, y1 - y0);
        }

        private string LogAndCollect(string state, List<string> problems)
        {
            GameObject canvasGo = GameObject.Find("Canvas");
            var canvasRect = canvasGo.GetComponent<RectTransform>();
            Rect canvas = new Rect(0f, 0f, canvasRect.rect.width, canvasRect.rect.height);
            var log = new StringBuilder("[P2480-LANE] state=" + state + " canvas=" + canvas.width + "x" + canvas.height);
            foreach (string laneName in new[] { "Lane_Front", "Lane_Middle", "Lane_Back" })
            {
                Button button = canvasGo.GetComponentsInChildren<Button>(true).FirstOrDefault(x => x.name == laneName);
                if (button == null) { problems.Add(state + ": no " + laneName + " button"); continue; }
                var rt = (RectTransform)button.transform; var parent = rt.parent as RectTransform; var grand = parent != null ? parent.parent as RectTransform : null;
                Rect r = InCanvas(rt, canvasRect), p = InCanvas(parent, canvasRect), g = InCanvas(grand, canvasRect);
                log.Append("\n  " + laneName + " active=" + button.gameObject.activeInHierarchy + " interactable=" + button.interactable + " rect=" + r + " | parent " + (parent != null ? parent.name : "-") + " " + p + " active=" + (parent != null && parent.gameObject.activeInHierarchy) + " | grandparent " + (grand != null ? grand.name : "-") + " " + g);
                // P2483: the HIT area is the rect grown by the raycast padding of its Graphic (TouchTarget.Expand); the art and the rect do not move. A touch target needs at least 88 x 44 (a small epsilon: the rect of 40 px was compared against 40.0 exactly).
                Graphic hit = button.targetGraphic; Vector4 pad = hit != null ? hit.raycastPadding : Vector4.zero;      // (left, bottom, right, top), negative = grows the area
                float hitW = r.width + Mathf.Abs(pad.x + pad.z), hitH = r.height + Mathf.Abs(pad.y + pad.w);      // r is the normalised (positive) rect; the padding grows it (negative on a normal axis, positive on an inverted one)
                UiHitArea keeper = button.GetComponent<UiHitArea>(); log.Append("\n    targetGraphic=" + (hit != null ? hit.name + " raycastTarget=" + hit.raycastTarget : "NULL") + " keeper=" + (keeper != null ? "Min " + keeper.Min + " enabled " + keeper.enabled : "NONE") + " localRect=" + rt.rect + " lossy=" + rt.lossyScale + " canvasLossy=" + canvasRect.lossyScale + " deviceMin=" + TouchTarget.MinForDevice);
                log.Append("\n    hit area " + hitW.ToString("0.#") + "x" + hitH.ToString("0.#") + " (raycastPadding " + pad + ")");
                if (hitH < 44f - 0.01f || hitW < 88f - 0.01f) problems.Add(state + ": " + laneName + " hit area is " + hitW.ToString("0.#") + "x" + hitH.ToString("0.#") + " (needs at least 88x44)");
                if (r.xMin < canvas.xMin - 1f || r.yMin < canvas.yMin - 1f || r.xMax > canvas.xMax + 1f || r.yMax > canvas.yMax + 1f) problems.Add(state + ": " + laneName + " lies outside the canvas: " + r);
            }
            Debug.Log(log.ToString());
            return log.ToString();
        }

        [Test]
        public void TheLaneButtons_AreTappable_InTheShownFormationAndCombatStates()
        {
            var go = new GameObject("P2480Boot"); _spawned.Add(go);
            GameBootstrap b = go.AddComponent<GameBootstrap>(); b.Initialize();
            foreach (string n in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject c in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) if (c.name == n && !_spawned.Contains(c)) _spawned.Add(c);
            GameObject canvasGo = GameObject.Find("Canvas");
            canvasGo.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
            Relayout();

            var preShow = new List<string>(); LogAndCollect("pre-show (right after Initialize: what the gate captured)", preShow);
            Debug.Log("[P2480-LANE] pre-show problems (informational, the state the gate captured): " + (preShow.Count == 0 ? "none" : string.Join("; ", preShow)));

            b.StartApprovedTutorialBattle(); b.SkipAllCinematicsForTests(); Relayout();
            var shown = new List<string>(); LogAndCollect("shown, formation phase", shown);
            Assert.AreEqual(BattlePhase.Formation, b.Battle.Phase, "setup: the board is in the formation phase");

            b.AutoFormationForTests(); Relayout();
            b.StartBattleForTests(); Relayout();
            var combat = new List<string>(); LogAndCollect("shown, combat phase", combat);

            Assert.IsEmpty(shown, "the lane buttons must be tappable in the SHOWN formation state: " + string.Join("; ", shown));
            Assert.IsEmpty(combat, "and in the combat state: " + string.Join("; ", combat));
            // A pre-show collapse is benign (the gate captures before the board is shown): it is only reported above. If this assertion is ever the only failure, add an exclusion for the pre-show state to the validator (a comment there, not a loosened limit).
        }

        // ---------------- 2) the building detail ----------------

        [Test]
        public void TheBuildingDetailBenefitTexts_FitTheirBoxes_InEveryLanguage_ForEveryBuilding()      // P2483
        {
            var problems = new List<string>(); string worst = string.Empty; float worstOver = 0f; int checkedCount = 0;
            string dir = Path.Combine(Application.dataPath, "Resources", "Localization");
            foreach (string file in Directory.GetFiles(dir, "*.json"))
            {
                string code = Path.GetFileNameWithoutExtension(file);
                StringTable.SetLanguage(code);
                foreach (EmpireBuildingKind kind in Enum.GetValues(typeof(EmpireBuildingKind)))
                {
                    foreach (Canvas old in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (old != null && old.name == EmpireBuildingDetailPresenter.CanvasName) UnityEngine.Object.DestroyImmediate(old.gameObject);
                    var host = new GameObject("P2483Detail_" + code + "_" + kind); _spawned.Add(host);
                    try { host.AddComponent<EmpireBuildingDetailPresenter>().Initialize(kind, onClose: () => { }); } catch (Exception e) { problems.Add(code + "/" + kind + ": threw " + e.GetType().Name); continue; }
                    GameObject canvas = GameObject.Find(EmpireBuildingDetailPresenter.CanvasName); if (canvas == null) continue;
                    Canvas.ForceUpdateCanvases();
                    foreach (Text t in canvas.GetComponentsInChildren<Text>(true))
                    {
                        if ((t.name != "CurrentBenefit" && t.name != "NextBenefit") || !t.gameObject.activeInHierarchy) continue;
                        bool best = t.resizeTextForBestFit; t.resizeTextForBestFit = false; t.fontSize = t.resizeTextMinSize;
                        float need = t.preferredHeight, have = t.rectTransform.rect.height; t.resizeTextForBestFit = best; checkedCount++;
                        if (need - have > worstOver) { worstOver = need - have; worst = code + "/" + kind + "/" + t.name + " needs " + need.ToString("0") + " in " + have.ToString("0") + ": " + t.text; }
                        if (need > have + 1f) problems.Add(code + "/" + kind + "/" + t.name + ": needs " + need.ToString("0") + " px at its floor font " + t.resizeTextMinSize + " in a " + have.ToString("0") + " px box: " + t.text);
                    }
                }
            }
            Debug.Log("[P2483-FIT] checked " + checkedCount + " texts; worst overflow " + worstOver.ToString("0") + " px: " + worst);
            Assert.Greater(checkedCount, 0, "some benefit text was measured");
            Assert.IsEmpty(problems, problems.Count + " texts overflow; first: " + string.Join("\n", problems.Take(8)));
        }

        private static string BakedNameAtLevelOne(EmpireBuildingKind kind) => kind == EmpireBuildingKind.Castle ? "Castle_S1" : kind + "_T1";

        [Test]
        public void TheBuildingDetail_BuildsForEveryBuildingWithABakedPrefab_WithAWindowRenderRawImage_AndTheWindowArtImage()
        {
            var covered = new List<string>(); var noPrefab = new List<string>(); var noRenderer = new List<string>(); var problems = new List<string>();
            foreach (EmpireBuildingKind kind in Enum.GetValues(typeof(EmpireBuildingKind)))
            {
                foreach (Canvas old in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (old != null && old.name == EmpireBuildingDetailPresenter.CanvasName) UnityEngine.Object.DestroyImmediate(old.gameObject);
                GameObject prefab = Resources.Load<GameObject>("Baked3D/" + BakedNameAtLevelOne(kind));
                var host = new GameObject("P2480Detail_" + kind); _spawned.Add(host);
                var detail = host.AddComponent<EmpireBuildingDetailPresenter>();
                try { detail.Initialize(kind, onClose: () => { }); }
                catch (Exception e) { problems.Add(kind + ": the detail threw " + e.GetType().Name + ": " + e.Message); continue; }
                GameObject canvas = GameObject.Find(EmpireBuildingDetailPresenter.CanvasName);
                if (canvas == null) { problems.Add(kind + ": no detail canvas"); continue; }
                Canvas.ForceUpdateCanvases();
                Transform art = canvas.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "WindowArt");
                if (prefab == null) { noPrefab.Add(kind.ToString()); continue; }
                if (art == null) { problems.Add(kind + ": has a baked prefab but no WindowArt"); continue; }
                Assert.IsNotNull(art.GetComponent<Image>(), kind + ": the WindowArt Image is still there");
                if (prefab.GetComponentInChildren<Renderer>() == null) { noRenderer.Add(kind.ToString()); continue; }
                Transform render = art.Find("WindowRender");
                if (render == null) { problems.Add(kind + ": no WindowRender child"); continue; }
                var raw = render.GetComponent<RawImage>();
                if (raw == null) { problems.Add(kind + ": WindowRender has no RawImage"); continue; }
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)art); LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)render);
                Rect r = ((RectTransform)render).rect;
                if (r.width <= 0f || r.height <= 0f) problems.Add(kind + ": the WindowRender rect has no size (" + r + ")");
                if (raw.texture == null) problems.Add(kind + ": the RawImage has no render texture");
                covered.Add(kind.ToString());
            }
            Debug.Log("[P2480-DETAIL] covered (baked prefab, build, WindowRender + WindowArt): " + string.Join(", ", covered) + " | no baked prefab: " + string.Join(", ", noPrefab) + " | prefab without a Renderer (no render by design): " + string.Join(", ", noRenderer));
            Assert.IsEmpty(problems, string.Join("\n", problems));
            Assert.Greater(covered.Count, 0, "at least one building has a baked prefab and was covered");
        }
    }
}

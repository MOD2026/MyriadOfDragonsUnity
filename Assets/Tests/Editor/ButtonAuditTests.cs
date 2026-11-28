using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Dead / blocked button audit at the owner's window size (1257x707). Builds every screen the owner capture harness builds (every public Owner_ method of MockProofCapture, invoked by reflection so the screen builders are reused, not copied),
    /// then for every active Button: (1) DEAD = no persistent and no runtime onClick listener and no other pointer handler on or under the button, (2) BLOCKED = the first GraphicRaycaster hit at the button centre is not the button or one of its descendants,
    /// plus zero size / off screen / no raycast graphic. Writes artifacts/button_audit_1257.tsv (and button_audit_1257_summary.txt). Never fails on a finding: it asserts only that it ran.
    /// </summary>
    public class ButtonAuditTests
    {
        private const int AW = 1257, AH = 707, Parts = 4;
        private const string Header = "screen\tbutton path\tlabel\tDEAD?\tBLOCKED by\trect (x,y,w,h px top-left)\tnotes";

        private static string ArtDir() { string d = Path.Combine(Directory.GetCurrentDirectory(), "artifacts"); Directory.CreateDirectory(d); return d; }
        private static string TsvPath() { return Path.Combine(ArtDir(), "button_audit_1257.tsv"); }
        private static string SummaryPath() { return Path.Combine(ArtDir(), "button_audit_1257_summary.txt"); }

        [Test]
        public void ButtonAudit_SelfCheck()
        {
            var go = new GameObject("AuditSelfCheck", typeof(RectTransform), typeof(Button));
            try
            {
                Button b = go.GetComponent<Button>();
                Assert.AreEqual(0, CountListeners(b.onClick), "a fresh button has no listeners");
                b.onClick.AddListener(() => { });
                b.onClick.AddListener(() => { });
                Assert.AreEqual(2, CountListeners(b.onClick), "two runtime listeners must be counted");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void ButtonAudit_Part(int part)
        {
            var screens = ListScreens();
            var mp = new MockProofCapture();
            var tsv = new StringBuilder();
            var sum = new StringBuilder();
            int shown = 0;
            for (int i = 0; i < screens.Count; i++)
            {
                if (i % Parts != part) continue;
                shown++;
                var sc = screens[i];
                var rows = new StringBuilder();
                string note = "";
                int buttons = 0, dead = 0, blocked = 0, modal = 0, canvasesFound = 0;
                DateTime start = DateTime.Now.AddSeconds(-1);
                RenderTexture rt = null;
                try
                {
                    mp.SetUp();
                    try { sc.Method.Invoke(mp, sc.Args); }
                    catch (TargetInvocationException tie) { note = "INVOKE EXCEPTION: " + Flat(tie.InnerException != null ? tie.InnerException.GetType().Name + ": " + tie.InnerException.Message : tie.Message); }
                    string be = FindBuildError(start);
                    if (be != null) note = (note.Length > 0 ? note + " | " : "") + be;
                    rt = new RenderTexture(AW, AH, 24);
                    AuditCanvases(sc.Name, rt, rows, ref buttons, ref dead, ref blocked, ref modal, ref canvasesFound);
                }
                catch (Exception e) { note = (note.Length > 0 ? note + " | " : "") + "AUDIT EXCEPTION: " + Flat(e.GetType().Name + ": " + e.Message); }
                finally
                {
                    try { CleanupScene(rt); mp.TearDown(); CleanupScene(null); } catch (Exception e2) { note += " | CLEANUP EXCEPTION: " + Flat(e2.Message); }
                }
                if (note.Length > 0) rows.AppendLine(sc.Name + "\t(screen)\t\t\t\t\t" + note);
                tsv.Append(rows);
                sum.AppendLine(sc.Name + "\tcanvases=" + canvasesFound + "\tbuttons=" + buttons + "\tdead=" + dead + "\tblocked=" + blocked + "\tmodalCovered=" + modal + (note.Length > 0 ? "\tERR" : ""));
            }
            lock (typeof(ButtonAuditTests))
            {
                if (!File.Exists(TsvPath())) File.WriteAllText(TsvPath(), Header + "\n");
                File.AppendAllText(TsvPath(), tsv.ToString());
                File.AppendAllText(SummaryPath(), sum.ToString());
            }
            Assert.Greater(shown, 0, "this part audited at least one screen");
        }

        private class ScreenCase { public string Name; public MethodInfo Method; public object[] Args; }

        private static List<ScreenCase> ListScreens()
        {
            var list = new List<ScreenCase>();
            foreach (MethodInfo m in typeof(MockProofCapture).GetMethods(BindingFlags.Public | BindingFlags.Instance).OrderBy(x => x.Name, StringComparer.Ordinal))
            {
                if (!m.Name.StartsWith("Owner_", StringComparison.Ordinal) || m.Name.Contains("Loc_") || m.Name.Contains("FalseColour")) continue;
                ParameterInfo[] ps = m.GetParameters();
                var options = new List<object[]> { new object[ps.Length] };
                bool ok = true;
                for (int p = 0; p < ps.Length && ok; p++)
                {
                    if (ps[p].ParameterType != typeof(int)) { ok = false; break; }
                    var vals = new List<object>();
                    if (ps[p].Name == "w") vals.Add(AW);
                    else if (ps[p].Name == "h") vals.Add(AH);
                    else
                    {
                        foreach (object a in ps[p].GetCustomAttributes(typeof(ValuesAttribute), false)) { FieldInfo df = typeof(ValuesAttribute).GetField("data", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public); object[] dv = df != null ? df.GetValue(a) as object[] : null; if (dv != null) foreach (object v in dv) vals.Add(v); }
                        if (vals.Count == 0) { ok = false; break; }
                    }
                    var next = new List<object[]>();
                    foreach (object[] o in options) foreach (object v in vals) { var c = (object[])o.Clone(); c[p] = v; next.Add(c); }
                    options = next;
                }
                if (!ok) continue;
                foreach (object[] o in options)
                {
                    string name = m.Name.Substring("Owner_".Length);
                    for (int p = 0; p < ps.Length; p++) if (ps[p].Name != "w" && ps[p].Name != "h") name += "_" + ps[p].Name + o[p];
                    list.Add(new ScreenCase { Name = name, Method = m, Args = o });
                }
            }
            return list;
        }

        private static string FindBuildError(DateTime since)
        {
            try
            {
                foreach (string f in Directory.GetFiles(ArtDir(), "owner_*_" + AW + ".txt"))
                {
                    if (File.GetLastWriteTime(f) < since) continue;
                    string t = File.ReadAllText(f);
                    if (t.StartsWith("BUILD ERROR", StringComparison.Ordinal)) return Flat(t.Substring(0, Math.Min(260, t.Length)));
                }
            }
            catch (Exception) { }
            return null;
        }

        private static void CleanupScene(RenderTexture rt)
        {
            foreach (Camera c in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (c != null && (c.name == "OwnerCamera" || c.name == "AuditCamera")) { c.targetTexture = null; UnityEngine.Object.DestroyImmediate(c.gameObject); }
            foreach (Canvas cv in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (cv != null && cv.transform.parent == null) UnityEngine.Object.DestroyImmediate(cv.gameObject);
            if (rt != null) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
        }

        private static void AuditCanvases(string screen, RenderTexture rt, StringBuilder rows, ref int buttons, ref int dead, ref int blocked, ref int modal, ref int canvasesFound)
        {
            var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(c => c != null && c.isRootCanvas && c.renderMode != RenderMode.WorldSpace && c.gameObject.activeInHierarchy).ToList();
            canvasesFound = canvases.Count;
            Camera shared = null;
            foreach (Canvas cv in canvases)
            {
                if (cv.renderMode == RenderMode.ScreenSpaceCamera && cv.worldCamera != null)
                {
                    if (cv.worldCamera.targetTexture == null) cv.worldCamera.targetTexture = rt;
                    continue;
                }
                if (shared == null)
                {
                    shared = new GameObject("AuditCamera").AddComponent<Camera>();
                    shared.orthographic = true; shared.clearFlags = CameraClearFlags.SolidColor; shared.targetTexture = rt;
                }
                cv.renderMode = RenderMode.ScreenSpaceCamera; cv.worldCamera = shared; cv.planeDistance = 1f;
                foreach (CanvasGroup g in cv.GetComponents<CanvasGroup>()) if (g.alpha < 1f) g.alpha = 1f;
                cv.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
            }
            Canvas.ForceUpdateCanvases();

            var raycasters = new List<GraphicRaycaster>();
            foreach (Canvas cv in canvases) raycasters.AddRange(cv.GetComponentsInChildren<GraphicRaycaster>(true));
            var sb = new StringBuilder();
            foreach (Canvas cv in canvases)
            {
                bool hasRaycaster = cv.GetComponent<GraphicRaycaster>() != null;
                foreach (Button btn in cv.GetComponentsInChildren<Button>(false))
                {
                    if (btn == null || !btn.isActiveAndEnabled) continue;
                    buttons++;
                    string notes = "";
                    if (!hasRaycaster) notes += "canvas has no GraphicRaycaster; ";
                    if (!btn.IsInteractable()) notes += "NOT interactable (button.interactable=" + btn.interactable + "); ";
                    string dead1 = DeadState(btn);
                    if (dead1 == "DEAD") dead++;
                    var rect = (RectTransform)btn.transform;
                    Camera ccam = cv.worldCamera != null ? cv.worldCamera : shared;
                    string rectText = "n/a", blk;
                    if (ccam == null) blk = "NO CAMERA";
                    else
                    {
                        var corners = new Vector3[4]; rect.GetWorldCorners(corners);
                        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                        foreach (Vector3 c in corners) { Vector3 s = ccam.WorldToScreenPoint(c); minX = Mathf.Min(minX, s.x); maxX = Mathf.Max(maxX, s.x); minY = Mathf.Min(minY, s.y); maxY = Mathf.Max(maxY, s.y); }
                        rectText = Mathf.RoundToInt(minX) + "," + Mathf.RoundToInt(AH - maxY) + "," + Mathf.RoundToInt(maxX - minX) + "," + Mathf.RoundToInt(maxY - minY);
                        if (maxX - minX < 1f || maxY - minY < 1f) blk = "ZEROSIZE";
                        else if (maxX < 0f || minX > AW || maxY < 0f || minY > AH) blk = "OFFSCREEN";
                        else blk = Raycast(btn, rect, ccam, raycasters, cv, ref modal, ref notes);
                        if (blk.StartsWith("BLOCKED", StringComparison.Ordinal)) blocked++;
                    }
                    if (btn.targetGraphic == null || !btn.targetGraphic.raycastTarget) notes += "targetGraphic missing or raycastTarget off; ";
                    sb.AppendLine(screen + "\t" + PathOf(btn.transform, cv.transform) + "\t" + Flat(LabelOf(btn)) + "\t" + dead1 + "\t" + blk + "\t" + rectText + "\t" + notes.Trim());
                }
            }
            rows.Append(sb);
        }

        private static string Raycast(Button btn, RectTransform rect, Camera cam, List<GraphicRaycaster> raycasters, Canvas cv, ref int modal, ref string notes)
        {
            Vector2 sp = cam.WorldToScreenPoint(rect.TransformPoint(rect.rect.center));
            var ped = new PointerEventData(null) { position = sp };
            var hits = new List<RaycastResult>();
            foreach (GraphicRaycaster gr in raycasters)
            {
                if (gr == null) continue;
                var part = new List<RaycastResult>();
                gr.Raycast(ped, part);
                hits.AddRange(part);
            }
            hits.Sort((a, b) => a.sortingLayer != b.sortingLayer ? b.sortingLayer.CompareTo(a.sortingLayer) : a.sortingOrder != b.sortingOrder ? b.sortingOrder.CompareTo(a.sortingOrder) : b.depth.CompareTo(a.depth));
            if (hits.Count == 0) return "BLOCKED by NOTHING (no raycast graphic at centre; clipped, no target graphic or no raycaster)";
            GameObject top = hits[0].gameObject;
            if (top.transform == btn.transform || top.transform.IsChildOf(btn.transform)) return "";
            string tp = PathOf(top.transform, null);
            string low = top.name.ToLowerInvariant();
            if (low.Contains("dimmer") || low.Contains("backdrop"))
            {
                modal++;
                Graphic g = top.GetComponent<Graphic>();
                notes += "dimmer alpha=" + (g != null ? g.color.a.ToString("0.00") : "?") + "; ";
                return "covered by modal: " + tp;
            }
            return "BLOCKED by " + tp;
        }

        private static string DeadState(Button btn)
        {
            int persistent = btn.onClick.GetPersistentEventCount();
            int runtime = CountListeners(btn.onClick);
            if (persistent + Mathf.Max(0, runtime) > 0) return "no";
            foreach (MonoBehaviour mb in btn.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || mb is Selectable || mb is Graphic) continue;
                if (mb is IPointerClickHandler || mb is IPointerDownHandler || mb is IPointerUpHandler || mb is ISubmitHandler || mb is EventTrigger) return "handler:" + mb.GetType().Name;
            }
            return runtime < 0 ? "UNKNOWN" : "DEAD";
        }

        /// <summary>Runtime (AddListener) listener count of a UnityEvent: UnityEventBase.m_Calls (InvokableCallList) -> m_RuntimeCalls. -1 when the layout is unknown.</summary>
        private static int CountListeners(UnityEventBase ev)
        {
            const BindingFlags all = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            FieldInfo f = typeof(UnityEventBase).GetField("m_Calls", all);
            object calls = f != null ? f.GetValue(ev) : null;
            if (calls == null) return -1;
            FieldInfo rf = calls.GetType().GetField("m_RuntimeCalls", all);
            if (rf != null && rf.GetValue(calls) is ICollection col) return col.Count;
            PropertyInfo cp = calls.GetType().GetProperty("Count", all);
            if (cp != null) return (int)cp.GetValue(calls) - ev.GetPersistentEventCount();
            return -1;
        }

        private static string LabelOf(Button btn)
        {
            foreach (Text t in btn.GetComponentsInChildren<Text>(true)) if (t != null && !string.IsNullOrWhiteSpace(t.text)) return t.text;
            Image im = btn.targetGraphic as Image;
            if (im != null && im.sprite != null) return "[sprite " + im.sprite.name + "]";
            return "[" + btn.name + "]";
        }

        private static string PathOf(Transform t, Transform root)
        {
            string p = t.name;
            for (Transform q = t.parent; q != null && q != root; q = q.parent) p = q.name + "/" + p;
            return p;
        }

        private static string Flat(string s)
        {
            if (s == null) return "";
            return s.Replace("\r", " ").Replace("\n", " / ").Replace("\t", " ");
        }
    }
}

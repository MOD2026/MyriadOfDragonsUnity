using System.Text;
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System;

namespace MyriadOfDragons.UI
{
    /// <summary>Diagnostic (CC12, 2026-10-14): two frames after a canvas appears, logs the hierarchy path of every Image that is visible as a flat
    /// rectangle (no sprite, alpha above 0.5) and every RawImage with no texture. Writes to the player log only; changes nothing on screen.</summary>
    public sealed class UiWhiteImageAudit : MonoBehaviour
    {
        public string Label = "UI";
        private int _frames;

        private void Update()
        {
            if (++_frames < 3) return;
            enabled = false;
            var sb = new StringBuilder();
            int n = 0;
            foreach (Image img in GetComponentsInChildren<Image>(true))
            {
                if (img.sprite != null || img.color.a <= 0.5f || !img.gameObject.activeInHierarchy) continue;
                sb.AppendLine("  FLAT " + PathOf(img.transform) + " color=" + img.color + " rect=" + img.rectTransform.rect);
                n++;
            }
            foreach (RawImage raw in GetComponentsInChildren<RawImage>(true))
            {
                if (raw.texture != null || raw.color.a <= 0.5f || !raw.gameObject.activeInHierarchy) continue;
                sb.AppendLine("  RAW-NO-TEXTURE " + PathOf(raw.transform) + " rect=" + raw.rectTransform.rect);
                n++;
            }
            Debug.Log("[WhiteImageAudit:" + Label + "] " + n + " flat images\n" + sb);
            LayoutAudit.Report report = LayoutAudit.Scan(transform);
            Debug.Log("[LayoutAudit:" + Label + "] texts=" + report.TextCount + " textOverlaps=" + report.TextOverlaps
                + " textOutsidePlate=" + report.TextOutsidePlate + " buttonLabelsOutside=" + report.ButtonLabelsOutside
                + " outsideSafe=" + report.OutsideSafeArea + " oldLayers=" + report.ActiveOldLayers);
        }

        private static string PathOf(Transform t)
        {
            string p = t.name;
            while (t.parent != null) { t = t.parent; p = t.name + "/" + p; }
            return p;
        }
    }

    /// <summary>Coverage hook for procedurally-created legacy-uGUI screens. Presenters create
    /// canvases at runtime, so discovering Canvas instances avoids a fragile list of presenter
    /// call sites and guarantees one audit component per screen canvas.</summary>
    public sealed class LayoutAuditCoverageDriver : MonoBehaviour
    {
        private static LayoutAuditCoverageDriver _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (_instance != null) return;
            GameObject go = new GameObject("MetagameLayoutAuditCoverage");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<LayoutAuditCoverageDriver>();
        }

        private void Update()
        {
            foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (canvas == null || canvas.gameObject == gameObject) continue;
                UiWhiteImageAudit audit = canvas.GetComponent<UiWhiteImageAudit>();
                if (audit == null) audit = canvas.gameObject.AddComponent<UiWhiteImageAudit>();
                if (string.IsNullOrEmpty(audit.Label) || audit.Label == "UI") audit.Label = LabelFor(canvas.name);
            }
        }

        private static string LabelFor(string canvasName)
        {
            if (string.IsNullOrEmpty(canvasName)) return "Metagame";
            string label = canvasName.EndsWith("Canvas") ? canvasName.Substring(0, canvasName.Length - 6) : canvasName;
            return label.Replace("Presenter", string.Empty);
        }
    }

    /// <summary>Demo audit-tour order. Screen presenters retain ownership of navigation;
    /// entries without a safe public opener are deliberately reported as skipped.</summary>
    public static class ScreenTour
    {
        public static readonly string[] Order =
        {
            "Quests", "Missions", "Guild", "GuildLanding", "GuildOffices", "GuildExpedition",
            "Cargo", "VeinRelay", "Expedition", "Memory", "CommandCircuit", "WarRoom",
            "Cards", "Deck", "Lineup", "Settings", "Campaign", "Story", "Events", "BattlePass",
            "Avatar", "SpellLoadout", "Shop", "Bazaar"
        };

        public static bool IsAuditTourRequested()
        {
#if MOD_DEMO_DATA
            return string.Equals(Environment.GetEnvironmentVariable("MOD_AUDIT_TOUR"), "1", StringComparison.Ordinal);
#else
            return false;
#endif
        }
    }

    /// <summary>Pure hierarchy audit used by Metagame screens. It reports layout defects without
    /// changing presentation or interaction, so EditMode callers can feed it deterministic rects.</summary>
    public static class LayoutAudit
    {
        public struct Report
        {
            public int TextCount, TextOverlaps, TextOutsidePlate, ButtonLabelsOutside, OutsideSafeArea, ActiveOldLayers;
        }

        private static readonly Rect SafeArea = new Rect(48f, 32f, 1824f, 1016f);

        public static Report Scan(Transform root)
        {
            Report result = new Report();
            if (root == null) return result;
            // only texts that can be SEEN are audited: an inactive or disabled text, or an empty one, overlaps nothing on screen (WH-54: tabbed sections keep the others hidden)
            Text[] texts = System.Array.FindAll(root.GetComponentsInChildren<Text>(true), t => t.isActiveAndEnabled && !string.IsNullOrEmpty(t.text));
            result.TextCount = texts.Length;
            for (int i = 0; i < texts.Length; i++)
            {
                Rect a = ScreenRect(texts[i].rectTransform);
                if (!SafeArea.Contains(a.min) || !SafeArea.Contains(a.max)) result.OutsideSafeArea++;
                if (texts[i].transform.parent != null && texts[i].transform.parent.GetComponent<Image>() != null
                    && !Contains(ScreenRect(texts[i].transform.parent.GetComponent<RectTransform>()), a))
                {
                    result.TextOutsidePlate++;
                    Debug.LogWarning("[LayoutAudit] text outside plate: " + PathOf(texts[i].transform, root) + " " + a + " plate " + ScreenRect(texts[i].transform.parent.GetComponent<RectTransform>()) + " [text a=" + texts[i].rectTransform.anchorMin + texts[i].rectTransform.anchorMax + " o=" + texts[i].rectTransform.offsetMin + texts[i].rectTransform.offsetMax + " plate a=" + ((RectTransform)texts[i].transform.parent).anchorMin + ((RectTransform)texts[i].transform.parent).anchorMax + " o=" + ((RectTransform)texts[i].transform.parent).offsetMin + ((RectTransform)texts[i].transform.parent).offsetMax + "]");
                }
                for (int j = i + 1; j < texts.Length; j++)
                    if (a.Overlaps(ScreenRect(texts[j].rectTransform)))
                    {
                        result.TextOverlaps++;
                        Debug.LogWarning("[LayoutAudit] texts overlap: " + PathOf(texts[i].transform, root) + " " + a + " vs " + PathOf(texts[j].transform, root) + " " + ScreenRect(texts[j].rectTransform));
                    }
            }
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                Text label = button.GetComponentInChildren<Text>(true);
                Image image = button.GetComponent<Image>();
                if (label != null && image != null && !Contains(ScreenRect(image.rectTransform), ScreenRect(label.rectTransform)))
                {
                    result.ButtonLabelsOutside++;
                    Debug.LogWarning("[LayoutAudit] button label outside: " + PathOf(button.transform, root) + " " + ScreenRect(image.rectTransform) + " label " + PathOf(label.transform, root) + " " + ScreenRect(label.rectTransform));
                }
                Rect b = ScreenRect(button.transform as RectTransform);
                if (!SafeArea.Contains(b.min) || !SafeArea.Contains(b.max)) result.OutsideSafeArea++;
            }
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (child.gameObject.activeInHierarchy && (child.name.Contains("Old") || child.name.Contains("Legacy") || child.name.Contains("V1"))) result.ActiveOldLayers++;
            return result;
        }

        private static string PathOf(Transform t, Transform root)
        {
            string path = t.name;
            for (Transform p = t.parent; p != null && p != root; p = p.parent) path = p.name + "/" + path;
            return path;
        }

        private static Rect ScreenRect(RectTransform rect)
        {
            if (rect == null) return new Rect();
            Vector3[] corners = new Vector3[4]; rect.GetWorldCorners(corners);
            Vector2 min = corners[0], max = corners[2];
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>CR-156: inclusive on every edge (half a pixel of slack). Rect.Contains is exclusive on the max edges, so a text that fills its plate exactly (a label stretched over its button) was reported as outside it.</summary>
        private static bool Contains(Rect outer, Rect inner) =>
            inner.xMin >= outer.xMin - 0.5f && inner.yMin >= outer.yMin - 0.5f && inner.xMax <= outer.xMax + 0.5f && inner.yMax <= outer.yMax + 0.5f;
    }
}

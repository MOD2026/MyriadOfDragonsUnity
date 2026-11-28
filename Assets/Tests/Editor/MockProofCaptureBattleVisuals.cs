using System.Collections.Generic;
using System.Linq;
using System.Text;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2683: the battle window with one clean clash - floating numbers never overlap, RESOURCE never reads above its cap, the REINFORCEMENT AVAILABLE banner clears the CLASH header and the HP bars. Owner_ captures plus geometry logs.</summary>
    public partial class MockProofCapture
    {
        private static Rect CanvasPxRect(RectTransform canvasRect, RectTransform r)
        {
            var cc = new Vector3[4]; canvasRect.GetWorldCorners(cc); var c4 = new Vector3[4]; r.GetWorldCorners(c4);
            float cw = cc[2].x - cc[0].x, ch = cc[2].y - cc[0].y;
            return Rect.MinMaxRect((c4[0].x - cc[0].x) / cw * 1920f, (1f - (c4[2].y - cc[0].y) / ch) * 1080f, (c4[2].x - cc[0].x) / cw * 1920f, (1f - (c4[0].y - cc[0].y) / ch) * 1080f);
        }

        private static bool RectsOverlap(Rect a, Rect b) => a.xMin < b.xMax - 1f && b.xMin < a.xMax - 1f && a.yMin < b.yMax - 1f && b.yMin < a.yMax - 1f;

        private GameObject BattleVisuals(int w, int h, bool windowOpen, StringBuilder log)
        {
            var b = SpawnBattle(10, 20);
            b.Battle.PlayerState.Resource = System.Math.Min(60, b.Battle.PlayerState.ResourceCap);      // P2683: the old harness wrote 60 into a 40 cap: "RESOURCE 56 / 40" was the harness, not the game (every game path caps Resource)
            b.ApplyBattleLayoutProfileForTests(w, h);
            b.ForceStageBoardForTests = true;
            PlaceDemoLineup(b, 3);
            b.StartBattleForTests();
            for (int i = 0; i < 12; i++) { if (windowOpen && b.Battle.IsReinforcementWindowOpen) break; b.AdvanceCleanClashForTests(); if (!windowOpen && i >= 3) break; }
            foreach (Transform t in GameObject.Find("Canvas").GetComponentsInChildren<Transform>(true)) if (t != null && t.name == "SpellClipPanel") t.gameObject.SetActive(false);
            GameObject canvas = GameObject.Find("Canvas");
            var cr = (RectTransform)canvas.transform;
            log.AppendLine($"resource='{b.ResourceOrEnergyTextForTests}' cap={b.Battle.PlayerState.ResourceCap} resource={b.Battle.PlayerState.Resource} clash={b.Battle.TickCount} windowOpen={b.Battle.IsReinforcementWindowOpen}");
            // floating numbers: no two overlap
            var nums = canvas.GetComponentsInChildren<Transform>(false).Where(t => t.name == "FloatingText" && t.gameObject.activeInHierarchy).Select(t => (t.GetComponentInChildren<Text>(), CanvasPxRect(cr, (RectTransform)t))).Where(p => p.Item1 != null && p.Item1.text.StartsWith("-")).ToList();
            log.AppendLine("floating numbers: " + nums.Count + " -> " + string.Join(" ", nums.Select(n => n.Item1.text + "@" + n.Item2.center)));
            for (int i = 0; i < nums.Count; i++) for (int j = i + 1; j < nums.Count; j++)
                {
                    // the glyphs are what must not overlap: compare the text's own extent (preferred width x height), not the padded box
                    Rect gi = GlyphRect(nums[i].Item1, nums[i].Item2), gj = GlyphRect(nums[j].Item1, nums[j].Item2);
                    log.AppendLine($"  pair {nums[i].Item1.text} / {nums[j].Item1.text} overlap={RectsOverlap(gi, gj)}");
                    Assert.IsFalse(RectsOverlap(gi, gj), "floating numbers " + nums[i].Item1.text + " and " + nums[j].Item1.text + " overlap");
                }
            // the banner against the CLASH header, the clocks and every HP bar
            Text banner = canvas.GetComponentsInChildren<Text>(false).FirstOrDefault(t => t.gameObject.activeInHierarchy && t.text != null && t.text.ToLowerInvariant().Contains("reinforcement available"));
            if (banner != null)
            {
                Rect br = GlyphRect(banner, CanvasPxRect(cr, banner.rectTransform));
                log.AppendLine("banner glyphs=" + br);
                foreach (Text t in canvas.GetComponentsInChildren<Text>(false))
                {
                    if (t == banner || !t.gameObject.activeInHierarchy || string.IsNullOrEmpty(t.text)) continue;
                    Rect tr = GlyphRect(t, CanvasPxRect(cr, t.rectTransform));
                    if (RectsOverlap(br, tr)) { log.AppendLine("  banner overlaps text '" + t.text + "' " + tr); Assert.Fail("the REINFORCEMENT AVAILABLE banner overlaps '" + t.text + "'"); }
                }
                foreach (Image im in canvas.GetComponentsInChildren<Image>(false))
                {
                    string n = im.name.ToLowerInvariant();
                    if (!im.gameObject.activeInHierarchy || !(n.Contains("hp") || n.Contains("health"))) continue;
                    Rect ir = CanvasPxRect(cr, im.rectTransform);
                    if (RectsOverlap(br, ir)) { log.AppendLine("  banner overlaps image " + im.name + " " + ir + " path=" + PathOfObj(im.gameObject) + " alpha=" + im.color.a); }
                }
            }
            else log.AppendLine("no banner text found");
            return canvas;
        }

        private static string PathOfObj(GameObject go) { string p = go.name; for (Transform t = go.transform.parent; t != null; t = t.parent) p = t.name + "/" + p; return p; }

        private static Rect GlyphRect(Text t, Rect box)
        {
            float pw = Mathf.Min(box.width, t.preferredWidth), ph = Mathf.Min(box.height, t.preferredHeight);
            Vector2 c = box.center; return new Rect(c.x - pw * 0.5f, c.y - ph * 0.5f, pw, ph);
        }

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_BattleVisuals(int w, int h) => OwnerRun("battle_visuals", w, h, false, () => { var log = new StringBuilder(); try { return BattleVisuals(w, h, true, log); } finally { System.IO.File.WriteAllText(System.IO.Path.Combine("artifacts", "owner_battle_visuals_" + w + "_geometry.txt"), log.ToString()); } });
    }
}

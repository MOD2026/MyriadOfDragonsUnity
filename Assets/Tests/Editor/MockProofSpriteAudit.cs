using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2541 one-off: builds each shipped screen through its existing Owner_ capture and writes, per screen, which sprite asset every active Image resolved to
    /// (artifacts/sprite_audit_&lt;screen&gt;.txt). Reads only; no presenter is touched.</summary>
    public partial class MockProofCapture
    {
        private void SpriteAuditOne(string screen, Action build)
        {
            var sb = new StringBuilder();
            try
            {
                var before = new HashSet<Canvas>(UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None));
                build();
                var groups = new Dictionary<string, List<string>>();
                var seen = new HashSet<Image>();
                var fresh = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(c => !before.Contains(c)).ToList();
                foreach (Canvas c in fresh)
                {
                    foreach (Image img in c.GetComponentsInChildren<Image>(false))
                    {
                        if (!seen.Add(img)) continue;
                        if (!img.enabled || img.color.a < 0.02f) continue;
                        string key;
                        if (img.sprite == null) key = "(no sprite: procedural flat colour)";
                        else
                        {
                            string path = AssetDatabase.GetAssetPath(img.sprite);
                            if (string.IsNullOrEmpty(path)) path = AssetDatabase.GetAssetPath(img.sprite.texture);
                            key = string.IsNullOrEmpty(path) ? "(generated sprite, no asset: procedural) " + img.sprite.name : path;
                        }
                        if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<string>();
                        list.Add(HierarchyOf(img.transform));
                    }
                }
                sb.AppendLine("canvases: " + string.Join(", ", fresh.Select(c => c.name)));
                foreach (Canvas c in fresh) if (c != null && c.transform.parent == null) UnityEngine.Object.DestroyImmediate(c.gameObject);
                foreach (var kv in groups.OrderBy(k => k.Key))
                    sb.AppendLine(kv.Value.Count + "x | " + kv.Key + " | e.g. " + kv.Value[0]);
            }
            catch (Exception e) { sb.AppendLine("BUILD ERROR: " + e.GetType().Name + ": " + e.Message); }
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "sprite_audit_" + screen + ".txt"), sb.ToString());
            TearDown();
        }

        private static string HierarchyOf(Transform t)
        {
            var parts = new List<string>(); int n = 0;
            while (t != null && n++ < 5) { parts.Add(t.name); t = t.parent; }
            parts.Reverse(); return string.Join("/", parts);
        }

        [Test]
        public void GeClaimRectProbe()
        {
            var sb = new StringBuilder();
            try
            {
                var g = Host("ProbeGuildExp").AddComponent<MyriadOfDragons.UI.GuildExpeditionPresenter>();
                g.Initialize(onBack: () => { });
                GameObject canvas = GameObject.Find(MyriadOfDragons.UI.GuildExpeditionPresenter.CanvasName);
                foreach (Component comp in canvas.GetComponentsInChildren<Component>(true))
                    if (comp is MonoBehaviour mb && mb != null && comp.transform.name.StartsWith("Btn_Claim", StringComparison.Ordinal) || (comp is MonoBehaviour && (comp.transform.name == "MilestoneStrip" || comp.transform.name == "ExpeditionPanel" || comp.transform == canvas.transform)))
                        sb.AppendLine("COMPONENT " + comp.transform.name + " : " + comp.GetType().FullName);
                foreach (Transform t in canvas.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name != "Btn_ClaimMilestone" && t.name != "MilestoneStrip" && t.name != "LadderPanel" && t.name != "ExpeditionPanel" && t.name != "Btn_SubmitObjective") continue;
                    RectTransform rt = (RectTransform)t; var c = new Vector3[4]; rt.GetWorldCorners(c);
                    sb.AppendLine(t.name + " parent=" + t.parent.name + " anchors=" + rt.anchorMin + rt.anchorMax + " pivot=" + rt.pivot + " anchoredPos=" + rt.anchoredPosition + " size=" + rt.sizeDelta + " worldBL=" + c[0] + " TR=" + c[2] + " active=" + t.gameObject.activeInHierarchy);
                }
            }
            catch (Exception e) { sb.AppendLine("ERR " + e.Message); }
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts"); Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "ge_claim_rect.txt"), sb.ToString());
            TearDown();
        }

        [Test]
        public void SpriteAudit_AllShippedScreens()
        {
            const int W = 1920, H = 1080;
            SpriteAuditOne("home", () => Owner_Home(W, H));
            SpriteAuditOne("avatar_tabs", () => Owner_AvatarTabs(W, H));
            SpriteAuditOne("avatar_deck", () => Owner_AvatarDeckTab(W, H));
            SpriteAuditOne("events", () => Owner_Events(W, H));
            SpriteAuditOne("tavern", () => Owner_Tavern(W, H));
            SpriteAuditOne("cards", () => Owner_Cards(W, H));
            SpriteAuditOne("deck", () => Owner_Deck(W, H));
            SpriteAuditOne("formation", () => Owner_Formation(W, H));
            SpriteAuditOne("pack_reveal", () => Owner_PackReveal(W, H));
            SpriteAuditOne("shop_featured", () => Owner_ShopFeatured(W, H));
            SpriteAuditOne("shop_packs", () => Owner_ShopPacks(W, H));
            SpriteAuditOne("shop_supplies", () => Owner_ShopSupplies(W, H));
            SpriteAuditOne("shop_gems", () => Owner_ShopGems(W, H));
            SpriteAuditOne("building_training", () => Owner_BuildingTrainingGrounds(W, H));
            SpriteAuditOne("building_academy", () => Owner_BuildingAcademy(W, H));
            SpriteAuditOne("battle_combat", () => Owner_BattleCombat(W, H));
        }
    }
}

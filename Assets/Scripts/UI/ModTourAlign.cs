using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-602: the tour's alignment audit. For the screen that is open it measures, in canvas pixels (top-left origin), the Back button, the wallet strip, the title and the content extent, and lists violations against <see cref="ScreenFrame"/>:
    /// Back or wallet not at the frame position (8 px), an interactable or plate outside the safe area (full-bleed backdrops excepted), two sibling plates closer than 12 px, and a control covered more than 30 percent by a plate drawn after it.
    /// It only reads: it changes nothing on screen.
    /// </summary>
    public static class ModTourAlign
    {
        private const int MaxListed = 10;
        private static readonly string[] BackdropWords = { "Backdrop", "Background", "Shield", "Dim", "Bg", "Vignette", "Fade", "Gradient", "Glow", "Shadow" };

        private struct Item { public Graphic G; public Rect R; public bool Interactable, Plate; public int Order; public string Path; }

        /// <summary>Audits the open screen and logs one [ALIGN] line; returns the violation count.</summary>
        public static int Audit(int idx, string target, bool home)
        {
            var violations = new List<string>(); int count = 0;
            var items = new List<Item>();
            Rect back = Rect.zero, wallet = Rect.zero; bool hasBack = false, hasWallet = false; Vector2 title = Vector2.zero; bool hasTitle = false;
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;

            Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            System.Array.Sort(canvases, (a, b) => a.sortingOrder.CompareTo(b.sortingOrder));
            foreach (Canvas c in canvases)
            {
                if (c == null || !c.gameObject.activeInHierarchy || !c.isRootCanvas) continue;
                string n = c.name;
                if (n == "ModTourRunner" || n == "HomePageCanvas" || n == "GuidedTutorialCanvas") continue;
                if ((n == "EmpireCanvas") != home) continue;
                if (!home && n.StartsWith("Battle", System.StringComparison.Ordinal)) continue;
                var crt = (RectTransform)c.transform;
                int order = 0;
                foreach (Graphic g in c.GetComponentsInChildren<Graphic>(false))
                {
                    order++;
                    if (g == null || !g.enabled || !g.gameObject.activeInHierarchy || g.canvasRenderer == null || g.canvasRenderer.GetAlpha() < 0.01f) continue;
                    if (g is Text t && string.IsNullOrWhiteSpace(t.text)) continue;
                    if (g.color.a < 0.02f && !(g is Text)) continue;      // invisible hit areas are not plates
                    Rect r = CanvasRect(crt, g.rectTransform);
                    if (r.width < 1f || r.height < 1f) continue;
                    Selectable sel = g.GetComponentInParent<Selectable>();
                    bool inter = sel != null && sel.interactable && sel.targetGraphic == g;
                    bool backdrop = ScreenFrame.IsFullBleed(r) || NameHas(g.name);
                    bool plate = !backdrop && g is Image && r.width >= 120f && r.height >= 60f;
                    items.Add(new Item { G = g, R = r, Interactable = inter && !backdrop, Plate = plate, Order = order, Path = Path(g.transform, c.transform) });
                    if (backdrop) continue;
                    minX = Mathf.Min(minX, r.xMin); maxX = Mathf.Max(maxX, r.xMax); minY = Mathf.Min(minY, r.yMin); maxY = Mathf.Max(maxY, r.yMax);
                }
                foreach (Button b in c.GetComponentsInChildren<Button>(false))
                    if (b != null && !hasBack && ModTourRunner.IsOwnBack(b.name) && b.targetGraphic != null) { back = CanvasRect(crt, (RectTransform)b.transform); hasBack = true; }
                if (!hasWallet) foreach (MetagameWalletStrip w in c.GetComponentsInChildren<MetagameWalletStrip>(false)) { wallet = CanvasRect(crt, (RectTransform)w.transform); hasWallet = true; break; }
                if (!hasTitle) foreach (Text t in c.GetComponentsInChildren<Text>(false))
                    if (IsScreenTitleName(t.name) && !string.IsNullOrWhiteSpace(t.text)) { Rect tr = CanvasRect(crt, t.rectTransform); if (tr.center.y < 220f) { title = tr.center; hasTitle = true; break; } }
            }

            if (!home)
            {
                if (hasBack && !ScreenFrame.BackMatches(back)) { count++; violations.Add("back at " + Fmt(back) + " (frame " + Fmt(ScreenFrame.BackRect) + ")"); }
                if (!hasBack) { count++; violations.Add("no Back button found"); }
                if (hasWallet && !ScreenFrame.WalletMatches(wallet)) { count++; violations.Add("wallet at " + Fmt(wallet) + " (frame right edge " + ScreenFrame.WalletRight + ", top " + ScreenFrame.WalletTop + ")"); }
                if (hasTitle && !ScreenFrame.TitleMatches(title)) { count++; violations.Add("title centre (" + title.x.ToString("0") + "," + title.y.ToString("0") + ") (frame " + ScreenFrame.TitleCenterX.ToString("0") + "," + ScreenFrame.TitleCenterY.ToString("0") + ")"); }
            }
            // outside the safe area
            int offside = 0;
            foreach (Item it in items)
                if ((it.Interactable || it.Plate) && !ScreenFrame.InsideSafe(it.R)) { offside++; count++; if (violations.Count < MaxListed) violations.Add("outside safe area: " + it.Path + " " + Fmt(it.R)); }
            // sibling plates too close
            int crowded = 0;
            for (int i = 0; i < items.Count; i++)
            {
                if (!items[i].Plate) continue;
                for (int j = i + 1; j < items.Count; j++)
                {
                    if (!items[j].Plate || items[i].G.transform.parent != items[j].G.transform.parent) continue;
                    float gap = ScreenFrame.GapBetween(items[i].R, items[j].R);
                    if (!float.IsNaN(gap) && gap >= 0f && gap < ScreenFrame.MinGap) { crowded++; count++; if (violations.Count < MaxListed) violations.Add("plates " + gap.ToString("0") + " px apart: " + items[i].Path + " | " + items[j].Path); }
                }
            }
            // a control hidden under a plate drawn after it
            int covered = 0;
            for (int i = 0; i < items.Count; i++)
            {
                if (!items[i].Interactable) continue;
                for (int j = 0; j < items.Count; j++)
                {
                    if (items[j].Order <= items[i].Order || !items[j].Plate) continue;
                    if (items[j].G.transform.IsChildOf(items[i].G.transform) || items[i].G.transform.IsChildOf(items[j].G.transform)) continue;
                    float cover = ScreenFrame.CoverFraction(items[i].R, items[j].R);
                    if (cover > ScreenFrame.CoverLimit) { covered++; count++; if (violations.Count < MaxListed) violations.Add("covered " + (cover * 100f).ToString("0") + "%: " + items[i].Path + " under " + items[j].Path); break; }
                }
            }

            string extent = items.Count == 0 || minX > maxX ? "none" : "contentMinX/MaxX/MinY/MaxY=" + minX.ToString("0") + "/" + maxX.ToString("0") + "/" + minY.ToString("0") + "/" + maxY.ToString("0");
            Debug.Log("[ALIGN] " + idx.ToString("00") + " " + target + " back=" + (hasBack ? Fmt(back) : "none") + " wallet=" + (hasWallet ? Fmt(wallet) : "none") + " title=" + (hasTitle ? "(" + title.x.ToString("0") + "," + title.y.ToString("0") + ")" : "none")
                      + " " + extent + " offside=" + offside + " crowded=" + crowded + " covered=" + covered + " violations=[" + string.Join("; ", violations) + "]" + (count > violations.Count ? " (+" + (count - violations.Count) + " more not listed)" : string.Empty));
            return count;
        }

        private struct TextItem { public Text T; public Rect R, Ink; public Transform Plate; public string Path; }

        /// <summary>CR-604: the text-on-plate audit. For every visible Text it logs, in one [TEXTFIT] line: text that sticks out of the plate it sits on, text cut off or wider than its own rect, and two texts of one plate whose ink overlaps. It only reads.</summary>
        public static int TextFit(int idx, string target, bool home)
        {
            var items = new List<TextItem>(); var violations = new List<string>(); int count = 0, outside = 0, clipped = 0, overlap = 0, hidden = 0;
            Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            foreach (Canvas c in canvases)
            {
                if (c == null || !c.gameObject.activeInHierarchy || !c.isRootCanvas) continue;
                string n = c.name;
                if (n == "ModTourRunner" || n == "HomePageCanvas" || n == "GuidedTutorialCanvas") continue;
                if ((n == "EmpireCanvas") != home) continue;
                if (!home && n.StartsWith("Battle", System.StringComparison.Ordinal)) continue;
                var crt = (RectTransform)c.transform;
                foreach (Text t in c.GetComponentsInChildren<Text>(false))
                {
                    if (t == null || !t.enabled || !t.gameObject.activeInHierarchy || string.IsNullOrWhiteSpace(t.text) || t.canvasRenderer == null || t.canvasRenderer.GetAlpha() < 0.01f) continue;
                    Rect r = CanvasRect(crt, t.rectTransform);
                    if (r.width < 1f || r.height < 1f) continue;
                    Transform plate = null; Rect plateRect = Rect.zero;
                    for (Transform q = t.transform.parent; q != null && q != c.transform; q = q.parent)
                    {
                        Image im = q.GetComponent<Image>();
                        if (im == null || !im.enabled || im.color.a < 0.1f) continue;
                        Rect pr = CanvasRect(crt, (RectTransform)q);
                        if (pr.width >= 40f && pr.height >= 20f && !ScreenFrame.IsFullBleed(pr)) { plate = q; plateRect = pr; break; }
                    }
                    float pw = Mathf.Min(r.width, t.preferredWidth), ph = Mathf.Min(r.height, t.preferredHeight);
                    float ix = t.alignment == TextAnchor.UpperLeft || t.alignment == TextAnchor.MiddleLeft || t.alignment == TextAnchor.LowerLeft ? r.xMin : t.alignment == TextAnchor.UpperRight || t.alignment == TextAnchor.MiddleRight || t.alignment == TextAnchor.LowerRight ? r.xMax - pw : r.center.x - pw * 0.5f;
                    float iy = t.alignment <= TextAnchor.UpperRight ? r.yMin : t.alignment >= TextAnchor.LowerLeft ? r.yMax - ph : r.center.y - ph * 0.5f;
                    var item = new TextItem { T = t, R = r, Ink = new Rect(ix, iy, pw, ph), Plate = plate, Path = Path(t.transform, c.transform) };
                    items.Add(item);
                    if (plate != null && !(t.name.EndsWith("_Label", System.StringComparison.Ordinal) && t.transform.parent != null && t.transform.parent.name.StartsWith("Btn_", System.StringComparison.Ordinal)) && (r.xMin < plateRect.xMin - 2f || r.xMax > plateRect.xMax + 2f || r.yMin < plateRect.yMin - 2f || r.yMax > plateRect.yMax + 2f)) { outside++; count++; if (violations.Count < MaxListed) violations.Add("outside plate: " + item.Path + " " + Fmt(r) + " plate " + Fmt(plateRect)); }
                    if (TextSizeStep.HiddenByTruncate(r.height, t.resizeTextForBestFit ? t.resizeTextMinSize : t.fontSize, t.verticalOverflow == VerticalWrapMode.Truncate) && t.text.IndexOf('\n') < 0) { hidden++; count++; if (violations.Count < MaxListed) violations.Add("hidden by Truncate (box " + r.height.ToString("0") + " px < one line): " + item.Path + " text=\"" + t.text + "\""); }
                    if (!t.resizeTextForBestFit && (t.preferredWidth > r.width + 2f && t.horizontalOverflow == HorizontalWrapMode.Overflow || t.preferredHeight > r.height + 2f && t.verticalOverflow == VerticalWrapMode.Truncate)) { clipped++; count++; if (violations.Count < MaxListed) violations.Add("wider/taller than its rect: " + item.Path + " text " + t.preferredWidth.ToString("0") + "x" + t.preferredHeight.ToString("0") + " rect " + Fmt(r)); }
                }
            }
            for (int i = 0; i < items.Count; i++)
                for (int j = i + 1; j < items.Count; j++)
                {
                    if (items[i].Plate == null || items[i].Plate != items[j].Plate) continue;
                    Rect a = items[i].Ink, b = items[j].Ink;
                    float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                    if (w > 2f && h > 2f) { overlap++; count++; if (violations.Count < MaxListed) violations.Add("texts overlap: " + items[i].Path + " | " + items[j].Path + " by " + w.ToString("0") + "x" + h.ToString("0")); }
                }
            Debug.Log("[TEXTFIT] " + idx.ToString("00") + " " + target + " texts=" + items.Count + " outsidePlate=" + outside + " clipped=" + clipped + " hidden=" + hidden + " overlap=" + overlap + " violations=[" + string.Join("; ", violations) + "]" + (count > violations.Count ? " (+" + (count - violations.Count) + " more not listed)" : string.Empty));
            return count;
        }

        /// <summary>CR-612: the touch-size audit (docs/UI_QUALITY_TARGETS_2026-11-11.md: 56 x 56 px minimum). One "[TOUCH] NN Screen path size=(w,h)" line per Button / Toggle / Slider of the open screen whose smaller side is under 56 px, then "[TOUCH] NN Screen TOTAL n". Returns n. It only reads.</summary>
        public static int TouchAudit(int idx, string target, bool home)
        {
            int count = 0; int listed = 0; int under88 = 0, listed88 = 0;      // CR-494 (P494): the owner target is 88 px; the 56 px floor stays the pass/fail line, the 88 count is reported beside it
            Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            foreach (Canvas c in canvases)
            {
                if (c == null || !c.gameObject.activeInHierarchy || !c.isRootCanvas) continue;
                string n = c.name;
                if (n == "ModTourRunner" || n == "HomePageCanvas" || n == "GuidedTutorialCanvas") continue;
                if ((n == "EmpireCanvas") != home) continue;
                if (!home && n.StartsWith("Battle", System.StringComparison.Ordinal)) continue;
                var crt = (RectTransform)c.transform;
                foreach (Selectable s in c.GetComponentsInChildren<Selectable>(false))
                {
                    if (s == null || !s.interactable || !s.gameObject.activeInHierarchy) continue;
                    if (!(s is Button) && !(s is Toggle) && !(s is Slider)) continue;
                    Graphic g = s.targetGraphic; if (g != null && (!g.raycastTarget || g.color.a < 0.01f && !(g is Text))) { if (g.color.a < 0.01f) continue; }
                    Rect r = CanvasRect(crt, (RectTransform)s.transform);
                    if (r.width < 1f || r.height < 1f) continue;
                    if (ScreenFrame.IsFullBleed(r)) continue;      // a full-screen shield / dismiss area is not a control
                    Vector2 eff = TouchTarget.EffectiveSize(s, r);      // CR-503: the hit area, rect plus any TouchTarget.Expand padding
                    if (Mathf.Min(eff.x, eff.y) < 88f) { under88++; if (listed88++ < 40) Debug.Log("[TOUCH88] " + idx.ToString("00") + " " + target + " " + Path(s.transform, c.transform) + " size=(" + eff.x.ToString("0") + "," + eff.y.ToString("0") + ")"); }
                    if (Mathf.Min(eff.x, eff.y) >= 56f) continue;
                    count++;
                    if (listed < 40) { listed++; Debug.Log("[TOUCH] " + idx.ToString("00") + " " + target + " " + Path(s.transform, c.transform) + " size=(" + r.width.ToString("0") + "," + r.height.ToString("0") + ")"); }
                }
            }
            Debug.Log("[TOUCH] " + idx.ToString("00") + " " + target + " under88=" + under88 + " TOTAL " + count + (count > listed ? " (+" + (count - listed) + " more not listed)" : string.Empty));
            return count;
        }

        /// <summary>CR-618: the stretch audit. One "[ASPECT] NN Screen path rect=(w,h) sprite=name native=(w,h) stretch=r" line for every active plain Image (and RawImage) whose rect ratio differs from its sprite's native ratio by more than 8 percent
        /// (stretch = rectAspect / spriteAspect outside 0.92..1.08; 9-sliced / tiled / filled Images, transparent ones and full-screen backdrops are skipped), the 25 worst of the screen, and "[ASPECT] NN Screen TOTAL stretched=a fixed=b": a = still drawn stretched,
        /// b = put back to the sprite's ratio by AspectGuard (stretched before the guard ran). before = a + b.</summary>
        // ---- CR-650: accessibility audits. Font floor: the effective size of every visible Text (best-fit text uses the size the generator really settled on); contrast: the WCAG ratio of the text colour against the colour of the plate behind it.
        private static readonly Dictionary<Sprite, Color> _avgCache = new Dictionary<Sprite, Color>();

        /// <summary>The alpha-weighted average colour of a sprite (16 x 16 readback through a render texture; white when it cannot be read).</summary>
        private static Color AverageColour(Sprite sp)
        {
            if (sp == null || sp.texture == null) return Color.clear;
            if (_avgCache.TryGetValue(sp, out Color c)) return c;
            c = Color.gray;
            try
            {
                Texture t = sp.texture; Rect r = sp.rect;
                RenderTexture rt = RenderTexture.GetTemporary(16, 16, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(t, rt, new Vector2(r.width / t.width, r.height / t.height), new Vector2(r.x / t.width, r.y / t.height));
                RenderTexture prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false); tex.ReadPixels(new Rect(0, 0, 16, 16), 0, 0); RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                Color32[] px = tex.GetPixels32(); Object.Destroy(tex);
                float rs = 0, gs = 0, bs = 0, ws = 0;
                foreach (Color32 p in px) { float w = p.a / 255f; rs += p.r * w; gs += p.g * w; bs += p.b * w; ws += w; }
                c = ws > 0.01f ? new Color(rs / ws / 255f, gs / ws / 255f, bs / ws / 255f, ws / px.Length) : Color.clear;
            }
            catch (System.Exception) { c = Color.gray; }
            _avgCache[sp] = c; return c;
        }

        private static float Luminance(Color c)
        {
            float R(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
            return 0.2126f * R(c.r) + 0.7152f * R(c.g) + 0.0722f * R(c.b);
        }

        /// <summary>The colour of the plate behind a text: the first ancestor Image (or the text's own parent chain) with a visible fill; sprite average times tint. Clear when nothing is found.</summary>
        private static Color BackdropOf(Text t)
        {
            for (Transform p = t.transform.parent; p != null; p = p.parent)
            {
                Image im = p.GetComponent<Image>(); if (im == null || !im.enabled || im.color.a < 0.1f) continue;
                Color baseC = im.sprite != null ? AverageColour(im.sprite) : Color.white;
                if (im.sprite != null && baseC.a < 0.3f) continue;      // a mostly transparent frame: look further back
                return new Color(baseC.r * im.color.r, baseC.g * im.color.g, baseC.b * im.color.b, 1f);
            }
            return Color.clear;
        }

        /// <summary>"[TEXTFIT] NN Screen minFont=n below18=k" and "[CONTRAST] NN Screen path text=... ratio=r" (ratio below 4.5; first 25 per screen). Returns the number of text elements under 18 px plus the number of low-contrast texts.</summary>
        /// <summary>CR-669: true for the "Name" text of a card face (<c>.../CardTile/Name</c>): the card-name exception to the 18 px floor. Numbers on card art are NOT exempt (they are 22 px and up); every other text keeps the floor.</summary>
        public static bool IsCardNameException(UnityEngine.UI.Text t)
        {
            return t != null && t.name == "Name" && t.transform.parent != null && t.transform.parent.name == CardFaceKitV2.RootName;
        }

        /// <summary>CR-752 (P752): the BUILD stamp overlay (dev builds only).</summary>
        public static bool IsDevStamp(UnityEngine.UI.Text t) { for (Transform p = t != null ? t.transform : null; p != null; p = p.parent) if (p.name == "BuildStampOverlay") return true; return false; }

        /// <summary>CR-752: a text covered by an open first-time help card (VanguardHowToCard) is not read: its contrast is not measured (the Expedition screen was audited under that card).</summary>
        private static bool CoveredByHelpCard(UnityEngine.UI.Text t)
        {
            Transform root = t.transform; while (root.parent != null) root = root.parent;
            Transform card = root.Find(VanguardHowTo.CardName); if (card == null || !card.gameObject.activeInHierarchy) return false;
            for (Transform p = t.transform; p != null; p = p.parent) if (p == card) return false;
            return true;
        }

        private static bool _colorBlindLogged;

        public static int AccessibilityAudit(int idx, string target, bool home, out int below18, out int lowContrast, out int minFont)
        {
            below18 = 0; lowContrast = 0; minFont = int.MaxValue; int listedFont = 0, listedContrast = 0, count = 0;
            if (!_colorBlindLogged) { _colorBlindLogged = true; foreach (string l in ColorSafety.AuditLines()) Debug.Log(l); }      // CR-509: once per run
            foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (c == null || !c.gameObject.activeInHierarchy || !c.isRootCanvas) continue;
                string n = c.name;
                if (n == "ModTourRunner" || n == "HomePageCanvas" || n == "GuidedTutorialCanvas") continue;
                if ((n == "EmpireCanvas") != home) continue;
                if (!home && n.StartsWith("Battle", System.StringComparison.Ordinal)) continue;
                foreach (Text t in c.GetComponentsInChildren<Text>(false))
                {
                    if (t == null || !t.enabled || string.IsNullOrWhiteSpace(t.text) || t.color.a < 0.1f) continue;
                    Rect r = CanvasRect((RectTransform)c.transform, t.rectTransform); if (r.width < 4f || r.height < 4f) continue;
                    count++;
                    int eff = t.fontSize;
                    if (t.resizeTextForBestFit && t.cachedTextGenerator != null && t.cachedTextGenerator.fontSizeUsedForBestFit > 0) eff = Mathf.RoundToInt(t.cachedTextGenerator.fontSizeUsedForBestFit / Mathf.Max(0.01f, t.pixelsPerUnit));
                    bool nameException = IsCardNameException(t) || IsDevStamp(t);      // CR-752: the dev BUILD stamp (16 px, hidden in a release build) is not a player text      // CR-669 (P669): the one listed exception (docs/UI_QUALITY_TARGETS): card names on collection / deck tiles keep a 14 px floor; matched by path, never by size
                    if (eff < minFont && !nameException) minFont = eff;
                    if (eff < 18 && !nameException) { below18++; if (listedFont++ < 10) Debug.Log("[TEXTFIT] " + idx.ToString("00") + " " + target + " font " + eff + " px (<18) " + Path(t.transform, c.transform) + " text=\"" + t.text.Replace('\n', ' ') + "\""); }
                    if (nameException && IsDevStamp(t)) continue; if (CoveredByHelpCard(t)) continue;
                    Color bg = BackdropOf(t); if (bg.a < 0.5f) continue;
                    float l1 = Luminance(t.color), l2 = Luminance(bg), ratio = (Mathf.Max(l1, l2) + 0.05f) / (Mathf.Min(l1, l2) + 0.05f);
                    if (ratio < 4.5f) { lowContrast++; if (listedContrast++ < 25) Debug.Log("[CONTRAST] " + idx.ToString("00") + " " + target + " " + Path(t.transform, c.transform) + " text=\"" + t.text.Replace('\n', ' ') + "\" fg=#" + ColorUtility.ToHtmlStringRGB(t.color) + " bg=#" + ColorUtility.ToHtmlStringRGB(bg) + " ratio=" + ratio.ToString("0.0")); }
                }
            }
            if (minFont == int.MaxValue) minFont = 0;
            Debug.Log("[TEXTFIT] " + idx.ToString("00") + " " + target + " minFont=" + minFont + " below18=" + below18 + " texts=" + count + " lowContrast=" + lowContrast);
            return below18 + lowContrast;
        }

        /// <summary>CR-652: a text counts as the SCREEN title only when its name says title and is not a sub-line or a panel heading. The tour43 [ALIGN] "title centre (1635,122)" on Shop was the detail panel's DetailTitle ("SINGLE SIGIL") and "(668,125)" on Guild Hall was GuildSubtitle (the Leader / Members line): neither is a screen title, so neither is moved to the frame slot (that would put a heading over the Shop tabs and the Guild header banner).</summary>
        private static bool IsScreenTitleName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.IndexOf("Title", System.StringComparison.OrdinalIgnoreCase) < 0) return false;
            foreach (string bad in new[] { "Sub", "Detail", "Info", "Pity", "Permit", "How", "Modal", "Section", "Card", "Feat", "Evo" }) if (name.IndexOf(bad, System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return true;
        }

        private static bool IsProceduralSprite(Image im, Rect native)
        {
            string sn = im.sprite.name, gn = im.gameObject.name;
            if (string.IsNullOrEmpty(sn) || sn == "ArcaneDisc" || sn.StartsWith("Procedural", System.StringComparison.Ordinal)) return true;      // generated at run time
            if (native.width <= 64f && native.height <= 64f) return true;      // a tiny generated tile (white, disc, 2 x 64 gradient)
            foreach (string w in new[] { "Scrim", "Gradient", "Shine", "Fog", "Shade", "Vignette", "Glow" }) if (gn.IndexOf(w, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        public static int AspectAudit(int idx, string target, bool home, out int fixedCount)
        {
            fixedCount = 0; var rows = new List<KeyValuePair<float, string>>(); int stretched = 0;
            foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (c == null || !c.gameObject.activeInHierarchy || !c.isRootCanvas) continue;
                string n = c.name;
                if (n == "ModTourRunner" || n == "HomePageCanvas" || n == "GuidedTutorialCanvas") continue;
                if ((n == "EmpireCanvas") != home) continue;
                if (!home && n.StartsWith("Battle", System.StringComparison.Ordinal)) continue;
                var crt = (RectTransform)c.transform;
                foreach (Image im in c.GetComponentsInChildren<Image>(false))
                {
                    if (im == null || im.sprite == null || !im.enabled || im.color.a < 0.02f) continue;
                    if (im.type == Image.Type.Sliced || im.type == Image.Type.Tiled || im.type == Image.Type.Filled) continue;
                    Rect r = CanvasRect(crt, im.rectTransform); Rect s = im.sprite.rect;
                    if (r.width < 8f || r.height < 8f || s.width < 1f || s.height < 1f || ScreenFrame.IsFullBleed(r)) continue;
                    if (IsProceduralSprite(im, s)) continue;      // CR-621: code-made gradients / discs / scrims are stretched on purpose
                    float st = (r.width / r.height) / (s.width / s.height);
                    if (st >= 0.92f && st <= 1.08f) continue;
                    if (im.GetComponent<AspectFixed>() != null && im.preserveAspect) { fixedCount++; continue; }
                    if (im.preserveAspect) continue;      // drawn at its own ratio
                    stretched++;
                    rows.Add(new KeyValuePair<float, string>(Mathf.Abs(Mathf.Log(st)), "[ASPECT] " + idx.ToString("00") + " " + target + " " + Path(im.transform, c.transform) + " rect=(" + r.width.ToString("0") + "," + r.height.ToString("0") + ") sprite=" + im.sprite.name + " native=(" + s.width.ToString("0") + "," + s.height.ToString("0") + ") stretch=" + st.ToString("0.00")));
                }
                foreach (RawImage ri in c.GetComponentsInChildren<RawImage>(false))
                {
                    if (ri == null || ri.texture == null || !ri.enabled || ri.color.a < 0.02f) continue;
                    Rect r = CanvasRect(crt, ri.rectTransform); Rect uv = ri.uvRect; float tw = ri.texture.width * Mathf.Abs(uv.width), th = ri.texture.height * Mathf.Abs(uv.height);
                    if (r.width < 8f || r.height < 8f || tw < 1f || th < 1f || ScreenFrame.IsFullBleed(r)) continue;
                    float st = (r.width / r.height) / (tw / th);
                    if (st >= 0.92f && st <= 1.08f) continue;
                    stretched++;
                    rows.Add(new KeyValuePair<float, string>(Mathf.Abs(Mathf.Log(st)), "[ASPECT] " + idx.ToString("00") + " " + target + " " + Path(ri.transform, c.transform) + " rect=(" + r.width.ToString("0") + "," + r.height.ToString("0") + ") texture=" + ri.texture.name + " native=(" + tw.ToString("0") + "," + th.ToString("0") + ") stretch=" + st.ToString("0.00")));
                }
            }
            rows.Sort((a, b) => b.Key.CompareTo(a.Key));
            for (int i = 0; i < rows.Count && i < 25; i++) Debug.Log(rows[i].Value);
            Debug.Log("[ASPECT] " + idx.ToString("00") + " " + target + " TOTAL stretched=" + stretched + " fixed=" + fixedCount + (rows.Count > 25 ? " (25 worst listed)" : string.Empty));
            return stretched;
        }

        // ---- CR-619: the kit audit. Which art kit each tour screen really draws from, counted from the sprites of its ACTIVE Images (each distinct sprite once, matched by reference to the pieces of a kit folder under Resources/UI).
        private static readonly Dictionary<string, string[][]> KitMap = new Dictionary<string, string[][]>(System.StringComparer.OrdinalIgnoreCase)
        {
            { "Settings", new[] { new[] { "SettingsKit" }, new[] { "Settings3DV1", "SettingsKit3DV1" } } },
            { "Chat", new[] { new[] { "SocialKit", "ChatSocialV1" }, new[] { "MailChat3DV1" } } },
            { "Building_Castle", new[] { new[] { "EmpireBuildingDetailV1" }, new[] { "EmpireBuildingSheet3DV1" } } },
            { "Building_Barracks", new[] { new[] { "EmpireBuildingDetailV1" }, new[] { "EmpireBuildingSheet3DV1" } } },
            { "Building_Academy", new[] { new[] { "EmpireBuildingDetailV1" }, new[] { "EmpireBuildingSheet3DV1" } } },
            { "Building_Gate", new[] { new[] { "EmpireBuildingDetailV1" }, new[] { "EmpireBuildingSheet3DV1" } } },
            { "Cards", new[] { new[] { "DeckBuilderKit" }, new[] { "Cards3DV1", "Chrome3DV1" } } },
            { "Deck", new[] { new[] { "DeckBuilderKit" }, new[] { "Cards3DV1", "Chrome3DV1" } } },
            { "Formation", new[] { new[] { "DeckBuilderKit" }, new[] { "Cards3DV1", "Chrome3DV1", "Lineup3DV1" } } },
            { "Home", new[] { new[] { "RevampV2Approved/Home", "HomeV3" }, new[] { "Home3DV1", "Empire3DV1" } } },
            { "Battle", new[] { new[] { "BattleKit", "BattleKitV2", "BattleArenaV3" }, new[] { "Battle4DV1", "BattlePlate", "Battle3DV1" } } },      // CR-630: Battle3DV1 is the same 3D generation as Battle4DV1 (dark metal and gold): it counts as NEW
        };
        private static readonly Dictionary<string, HashSet<Sprite>> KitSprites = new Dictionary<string, HashSet<Sprite>>();

        private static HashSet<Sprite> SpritesOf(string folder)
        {
            if (KitSprites.TryGetValue(folder, out HashSet<Sprite> set)) return set;
            set = new HashSet<Sprite>(Resources.LoadAll<Sprite>("UI/" + folder)); KitSprites[folder] = set; return set;
        }

        /// <summary>"[KIT] Screen old=a new=b": a = distinct sprites of the screen that come from the OLD kit folders of the migration (docs/ART_GENERATION_AUDIT_2026-11-11.md), b = from the NEW ones; then the old sprite names (first 12). For Battle "old" = the Battle3DV1 / BattleArenaV3 / BattleKit tiers and "new" = Battle4DV1 + BattlePlate (CR-619: Battle4DV1 first).</summary>
        public static int KitAudit(int idx, string target, bool home)
        {
            if (!KitMap.TryGetValue(target, out string[][] kits)) return 0;
            var usedOld = new HashSet<Sprite>(); var usedNew = new HashSet<Sprite>(); var oldNames = new List<string>();
            foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (c == null || !c.gameObject.activeInHierarchy || !c.isRootCanvas) continue;
                string n = c.name;
                if (n == "ModTourRunner" || n == "HomePageCanvas" || n == "GuidedTutorialCanvas") continue;
                if (target != "Battle" && (n == "EmpireCanvas") != home) continue;
                if (target != "Battle" && n.StartsWith("Battle", System.StringComparison.Ordinal)) continue;
                foreach (Image im in c.GetComponentsInChildren<Image>(false))
                {
                    if (im == null || im.sprite == null || !im.enabled || im.color.a < 0.02f) continue;
                    foreach (string f in kits[0]) if (SpritesOf(f).Contains(im.sprite)) { if (usedOld.Add(im.sprite)) oldNames.Add(f + "/" + im.sprite.name); }
                    foreach (string f in kits[1]) if (SpritesOf(f).Contains(im.sprite)) usedNew.Add(im.sprite);
                }
            }
            Debug.Log("[KIT] " + target + " old=" + usedOld.Count + " new=" + usedNew.Count + (oldNames.Count > 0 ? " oldPieces=[" + string.Join(", ", oldNames.GetRange(0, Mathf.Min(12, oldNames.Count))) + "]" : string.Empty));
            return usedOld.Count;
        }

        private static bool NameHas(string name)
        {
            foreach (string w in BackdropWords) if (name.IndexOf(w, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static string Fmt(Rect r) => "(" + r.x.ToString("0") + "," + r.y.ToString("0") + "," + r.width.ToString("0") + "," + r.height.ToString("0") + ")";

        private static string Path(Transform t, Transform root)
        {
            string p = t.name;
            for (Transform q = t.parent; q != null && q != root; q = q.parent) p = q.name + "/" + p;
            return root.name + "/" + p;
        }

        /// <summary>The rect of <paramref name="rt"/> in the canvas's own 1920 x 1080 pixel space (top-left origin, y down), whatever the scaler does.</summary>
        public static Rect CanvasRect(RectTransform canvas, RectTransform rt)
        {
            var corners = new Vector3[4]; rt.GetWorldCorners(corners);
            Rect cr = canvas.rect; float sx = ScreenFrame.Width / Mathf.Max(1f, cr.width), sy = ScreenFrame.Height / Mathf.Max(1f, cr.height);
            Vector3 a = canvas.InverseTransformPoint(corners[0]), b = canvas.InverseTransformPoint(corners[2]);
            float x0 = (a.x - cr.xMin) * sx, x1 = (b.x - cr.xMin) * sx, yTop0 = (cr.yMax - a.y) * sy, yTop1 = (cr.yMax - b.y) * sy;
            return Rect.MinMaxRect(Mathf.Min(x0, x1), Mathf.Min(yTop0, yTop1), Mathf.Max(x0, x1), Mathf.Max(yTop0, yTop1));
        }
    }
}

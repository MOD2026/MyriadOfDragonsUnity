using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-618: marks an Image the guard has put back to its sprite's ratio (the audit counts these as "fixed", not "stretched").</summary>
    public sealed class AspectFixed : MonoBehaviour { public float StretchBefore; }

    /// <summary>
    /// CR-618: "the UI is not to ratio". A stretched card frame, plate, button or avatar is a rect whose ratio differs from its sprite's. The proper cure is a layout with the sprite's ratio; where a screen's rects were drawn for other art
    /// the guard puts the Image back to the sprite's ratio (preserveAspect, which fits the sprite inside the rect centred, never stretching it). It touches only plain (Simple) Images of art pieces named like a card / frame / plate / button / avatar / portrait / medallion / badge / chip / tile / slot / icon / orb / ring,
    /// whose stretch is outside 0.92..1.08 but inside 0.4..2.5 (a strip or a divider is MEANT to be stretched), never a filled bar, glow, scrim, backdrop or a full-screen image, and never an Image with a 9-slice border or a Sliced / Tiled / Filled type.
    /// It runs about once a second over the active root canvases in Play Mode; each fix is one "[ASPECT-FIX]" log line. <see cref="IsCandidate"/> and <see cref="Stretch"/> are plain functions so the audit (ModTourAlign.AspectAudit) and tests use the same rule.
    /// </summary>
    public sealed class AspectGuard : MonoBehaviour
    {
        public const float Lo = 0.92f, Hi = 1.08f, Floor = 0.4f, Ceil = 2.5f;
        private static readonly string[] Wanted = { "Card", "Frame", "Plate", "Btn", "Button", "Avatar", "Portrait", "Medallion", "Badge", "Chip", "Tile", "Slot", "Icon", "Orb", "Ring" };
        private static readonly string[] Never = { "Fill", "Bar", "Glow", "Scrim", "Shade", "Fade", "Divider", "Line", "Backdrop", "Background", "Dim", "Shield", "Track", "Rail", "Strip", "Banner", "Header", "Footer", "Shadow", "Vignette", "Mask", "Hit" };
        private readonly HashSet<Image> _seen = new HashSet<Image>();
        public static int FixedCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var go = new GameObject("AspectGuard"); DontDestroyOnLoad(go); go.hideFlags = HideFlags.HideInHierarchy;
            go.AddComponent<AspectGuard>().StartCoroutine(go.GetComponent<AspectGuard>().Loop());
        }

        private IEnumerator Loop()
        {
            var wait = new WaitForSecondsRealtime(1f);
            while (true) { yield return wait; try { Sweep(); } catch (System.Exception e) { Debug.Log("[ASPECT-FIX] sweep failed: " + e.Message); } }
        }

        private void Sweep()
        {
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (c == null || !c.isRootCanvas || !c.gameObject.activeInHierarchy || c.name == "ModTourRunner") continue;
                foreach (Image im in c.GetComponentsInChildren<Image>(false))
                {
                    if (im == null) continue;
                    if (_seen.Contains(im)) continue;
                    if (!IsCandidate(im, out float stretch)) continue;
                    _seen.Add(im);
                    im.preserveAspect = true; im.gameObject.AddComponent<AspectFixed>().StretchBefore = stretch; FixedCount++;
                    Debug.Log("[ASPECT-FIX] " + im.name + " sprite=" + im.sprite.name + " stretch=" + stretch.ToString("0.00") + " -> preserveAspect");
                }
            }
        }

        public static float Stretch(Image im)
        {
            if (im == null || im.sprite == null) return 1f;
            RectTransform rt = im.rectTransform; Rect r = rt.rect; Rect s = im.sprite.rect;
            if (r.width < 1f || r.height < 1f || s.width < 1f || s.height < 1f) return 1f;
            return (r.width / r.height) / (s.width / s.height);
        }

        /// <summary>True for a plain art piece that is drawn at the wrong ratio and may be put back to its own (see the class summary).</summary>
        public static bool IsCandidate(Image im, out float stretch)
        {
            stretch = 1f;
            if (im == null || im.sprite == null || !im.enabled || im.preserveAspect || im.type != Image.Type.Simple || im.color.a < 0.02f) return false;
            if (im.GetComponent<AspectFixed>() != null || im.GetComponent<Mask>() != null) return false;
            Rect r = im.rectTransform.rect; if (r.width < 24f || r.height < 24f || (r.width >= 1800f && r.height >= 1000f)) return false;
            if (im.sprite.border.sqrMagnitude > 0.01f) return false;
            stretch = Stretch(im);
            if (stretch >= Lo && stretch <= Hi) return false;
            if (stretch < Floor || stretch > Ceil) return false;
            string n = im.name; bool want = false;
            foreach (string w in Wanted) if (n.IndexOf(w, System.StringComparison.OrdinalIgnoreCase) >= 0) { want = true; break; }
            if (!want) return false;
            foreach (string w in Never) if (n.IndexOf(w, System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return true;
        }
    }
}

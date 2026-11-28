using System;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>MT-69 item 2: the small profile popup a leaderboard row opens: portrait, name, rank and event score, CLOSE. A tap on the dimmed area closes it as well.</summary>
    public static class PlayerProfilePopup
    {
        public const string Name = "PlayerProfilePopup";
        private static readonly Color Gold = new Color(1f, 0.88f, 0.55f), Ivory = new Color(0.96f, 0.92f, 0.80f);

        public static GameObject Build(Transform canvasRoot, string playerName, int rank, int score, Action onClose)
        {
            var root = new GameObject(Name, typeof(RectTransform));
            root.transform.SetParent(canvasRoot, false);
            UISharedFoundation.StretchFull((RectTransform)root.transform);
            Action close = () => { if (root != null) { if (Application.isPlaying) { root.SetActive(false); UnityEngine.Object.Destroy(root); } else UnityEngine.Object.DestroyImmediate(root); } onClose?.Invoke(); };

            var dimGo = new GameObject("Dim", typeof(RectTransform), typeof(Image));
            dimGo.transform.SetParent(root.transform, false);
            UISharedFoundation.StretchFull((RectTransform)dimGo.transform);
            Image dim = dimGo.GetComponent<Image>(); dim.color = new Color(0f, 0f, 0f, 0.62f); dim.raycastTarget = true;
            Button db = dimGo.AddComponent<Button>(); db.targetGraphic = dim; db.transition = Selectable.Transition.None; db.onClick.AddListener(() => close());

            Transform r = root.transform;
            const float X = 680f, Y = 280f, W = 560f, H = 520f;
            Image plate = Guild3D.Piece(r, "Plate", Guild3D.Settings, "Rail_Row_Normal", X, Y, W, H, true);
            plate.sprite = null; plate.color = new Color(0.04f, 0.07f, 0.10f, 0.98f);

            var pic = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
            pic.transform.SetParent(r, false);
            Image pi = pic.GetComponent<Image>(); pi.sprite = Resources.Load<Sprite>("UI/Portraits/Sovereign"); pi.preserveAspect = true; pi.raycastTarget = false; pi.enabled = pi.sprite != null;
            Guild3D.PlaceTopLeft(pi.rectTransform, X + (W - 180f) * 0.5f, Y + 24f, 180f, 180f);

            Guild3D.Label(r, "PlayerName", playerName, X + 24f, Y + 214f, W - 48f, 52f, 36, Gold, true);
            Guild3D.Label(r, "Rank", StringTable.F("playerprofilepopup.rank", "Rank {0}", rank.ToString()), X + 24f, Y + 272f, W - 48f, 44f, 28, Ivory, false);
            Guild3D.Label(r, "Score", StringTable.F("playerprofilepopup.score", "Event score {0}", score.ToString("N0")), X + 24f, Y + 320f, W - 48f, 44f, 28, Ivory, false);

            Button closeBtn = Guild3D.PieceButton(r, "Btn_Close", Guild3D.Settings, "Header_Primary", X + (W - 240f) * 0.5f, Y + H - 96f, 240f, 64f, () => close());
            Guild3D.Field(closeBtn.GetComponent<Image>(), Guild3D.Settings, "Header_Primary", "title", StringTable.T("shopoddsoverlay.close", "CLOSE"), 24, Gold, true, TextAnchor.MiddleCenter, "Text");
            return root;
        }
    }
}

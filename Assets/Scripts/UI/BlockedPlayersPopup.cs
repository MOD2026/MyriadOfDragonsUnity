using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MyriadOfDragons.Social;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>MT-86 item 3: the block list, reached from Settings > Account. It lists the accounts this player blocked (the id's short form, since the list keeps ids only) with UNBLOCK on each. UNBLOCK goes through the same safety service as BLOCK; if it cannot reach the server the line says to try again and the player stays blocked.</summary>
    public static class BlockedPlayersPopup
    {
        public const string Name = "BlockedPlayersPopup";
        private static readonly Color Gold = new Color(1f, 0.88f, 0.55f), Ivory = new Color(0.96f, 0.92f, 0.80f), Dim = new Color(0.80f, 0.78f, 0.70f);

        public static string ShortId(string id) => string.IsNullOrEmpty(id) ? string.Empty : (id.Length <= 8 ? id : id.Substring(0, 8));

        public static GameObject Build(Transform parent, Action onClose, Func<string, Task<bool>> unblock = null)
        {
            unblock = unblock ?? DefaultUnblock;
            var root = new GameObject(Name, typeof(RectTransform));
            root.transform.SetParent(parent, false);
            UISharedFoundation.StretchFull((RectTransform)root.transform);
            Action close = () => { if (root != null) { if (Application.isPlaying) { root.SetActive(false); UnityEngine.Object.Destroy(root); } else UnityEngine.Object.DestroyImmediate(root); } onClose?.Invoke(); };
            var dimGo = new GameObject("Dim", typeof(RectTransform), typeof(Image));
            dimGo.transform.SetParent(root.transform, false);
            UISharedFoundation.StretchFull((RectTransform)dimGo.transform);
            Image dim = dimGo.GetComponent<Image>(); dim.color = new Color(0f, 0f, 0f, 0.7f); dim.raycastTarget = true;
            Button db = dimGo.AddComponent<Button>(); db.targetGraphic = dim; db.transition = Selectable.Transition.None; db.onClick.AddListener(() => close());
            Render(root.transform, close, unblock);
            return root;
        }

        private static void Render(Transform root, Action close, Func<string, Task<bool>> unblock)
        {
            Transform old = root.Find("Panel");
            if (old != null) { if (Application.isPlaying) { old.gameObject.SetActive(false); UnityEngine.Object.Destroy(old.gameObject); } else UnityEngine.Object.DestroyImmediate(old.gameObject); }
            var panelGo = new GameObject("Panel", typeof(RectTransform));
            panelGo.transform.SetParent(root, false);
            UISharedFoundation.StretchFull((RectTransform)panelGo.transform);
            Transform r = panelGo.transform;
            const float X = 560f, Y = 140f, W = 800f, H = 800f;
            Image plate = Guild3D.Piece(r, "Plate", Guild3D.Settings, "Rail_Row_Normal", X, Y, W, H, true);
            plate.sprite = null; plate.color = new Color(0.04f, 0.07f, 0.10f, 0.98f);
            Guild3D.Label(r, "Title", StringTable.T("blockedplayers.title", "BLOCKED PLAYERS"), X + 40f, Y + 24f, W - 80f, 60f, 38, Gold, true, TextAnchor.MiddleLeft);
            Text status = Guild3D.Label(r, "Status", string.Empty, X + 40f, Y + H - 168f, W - 80f, 40f, 22, Gold, false, TextAnchor.MiddleLeft);

            List<string> ids = BlockedPlayers.All();
            if (ids.Count == 0)
                Guild3D.Label(r, "Empty", StringTable.T("blockedplayers.empty", "You have not blocked anyone."), X + 40f, Y + 120f, W - 80f, 60f, 28, Dim, false, TextAnchor.MiddleLeft);
            const int Max = 8;
            for (int i = 0; i < ids.Count && i < Max; i++)
            {
                string id = ids[i];
                float y = Y + 110f + i * 72f;
                Guild3D.Label(r, "Name_" + i, StringTable.F("blockedplayers.player", "Player {0}", ShortId(id)), X + 40f, y, 460f, 60f, 28, Ivory, false, TextAnchor.MiddleLeft);
                Button ub = Guild3D.PieceButton(r, "Btn_Unblock_" + i, Guild3D.Settings, "Header_Secondary_Grey", X + W - 40f - 220f, y, 220f, 56f, async () =>
                {
                    bool ok = false;
                    try { ok = await unblock(id); } catch (Exception) { }
                    if (root == null) return;
                    if (ok) Render(root, close, unblock);
                    else if (status != null) status.text = StringTable.T("blockedplayers.retry", "We could not reach the server. Try again in a moment.");
                });
                Guild3D.Field(ub.GetComponent<Image>(), Guild3D.Settings, "Header_Secondary_Grey", "title", StringTable.T("blockedplayers.unblock", "UNBLOCK"), 22, Ivory, true, TextAnchor.MiddleCenter, "Text");
            }
            Button closeBtn = Guild3D.PieceButton(r, "Btn_Close", Guild3D.Settings, "Header_Primary", X + (W - 240f) * 0.5f, Y + H - 100f, 240f, 64f, () => close());
            Guild3D.Field(closeBtn.GetComponent<Image>(), Guild3D.Settings, "Header_Primary", "title", StringTable.T("shopoddsoverlay.close", "CLOSE"), 24, Gold, true, TextAnchor.MiddleCenter, "Text");
        }

        private static async Task<bool> DefaultUnblock(string id)
        {
            try { await new SafetyGatewayAdapter(SafetyServices.Safety()).UnblockAccountAsync(id, System.Threading.CancellationToken.None); return !BlockedPlayers.IsBlocked(id); }
            catch (Exception) { return false; }
        }
    }
}

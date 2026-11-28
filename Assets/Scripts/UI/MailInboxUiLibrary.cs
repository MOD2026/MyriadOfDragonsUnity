using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    public static class MailInboxUiLibrary
    {
        public const string ResourceRoot = "UI/MailChat3DV1/pieces/";
        public const string InboxShellName = "Frame_InboxList8";

        public static Sprite Load(string fileNameWithoutExtension)
        {
            if (string.IsNullOrEmpty(fileNameWithoutExtension)) return null;
            return Resources.Load<Sprite>(ResourceRoot + fileNameWithoutExtension);
        }

        public static bool HasMailInboxV1Pack => Load(InboxShellName) != null;

        // WH-76.3: both frames at their native aspect (Frame_InboxList8 575:907, Frame_MessagePanel 590:617), canvas px (left, top, width, height)
        public static readonly Vector4 InboxFrameBox = new Vector4(190f, 150f, 520f, 820f);
        public static readonly Vector4 MessageFrameBox = new Vector4(780f, 150f, 900f, 900f * 493f / 658f);      // CR-214: Panel_Letter (parchment with its four attachment slots)

        /// <summary>CR-214 (UX62): the eight parchment rows stand in one column on the backdrop (pitch 98, height 92); the letter's measured body field is the reading pane.</summary>
        public static void ApplyLayout()
        {
            SocialBoardShell.ListRows = new Vector4(190f, 150f, 560f, 8 * 98f);
            SocialBoardShell.RowPitch = 98f; SocialBoardShell.RowHeight = 92f;
            PlateField c = PlateTextField.Load("Panel_Letter", "body", "UI/plate_text_fields_mailchat3dv1");
            Vector4 m = MessageFrameBox;
            SocialBoardShell.DetailBody = new Vector4(m.x + c.x0 * m.z, m.y + c.y0 * m.w, (c.x1 - c.x0) * m.z, (c.y1 - c.y0) * m.w);
        }

        public static void BuildLayer(Transform canvas)
        {
            GameObject layer = new GameObject("MailChat3DLayer", typeof(RectTransform));
            layer.transform.SetParent(canvas, false);
            UISharedFoundation.StretchFull(layer.GetComponent<RectTransform>());
            Add(layer.transform, "MessageFrame", "Panel_Letter", MessageFrameBox);
        }

        public static Image Add(Transform parent, string objectName, string piece, Vector4 box)
        {
            GameObject go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            SocialBoardShell.Place(go.GetComponent<RectTransform>(), box);
            Image image = go.GetComponent<Image>();
            image.sprite = Load(piece);
            image.type = Image.Type.Simple;
            image.preserveAspect = false;
            image.color = image.sprite != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            image.raycastTarget = false;
            if (image.sprite == null) Debug.LogWarning($"[MailInbox] Missing MailChat3DV1 piece '{piece}'.");
            return image;
        }

        public static Image EnsureRowPlate(Transform row, bool selected, bool unread = false)
        {
            Transform existing = row.Find("MailChat3DRow");
            GameObject go = existing != null ? existing.gameObject : new GameObject("MailChat3DRow", typeof(RectTransform), typeof(Image));
            if (existing == null) { go.transform.SetParent(row, false); go.transform.SetAsFirstSibling(); UISharedFoundation.StretchFull(go.GetComponent<RectTransform>()); }
            Image image = go.GetComponent<Image>();
            image.sprite = Load("Row_Message_Dark");
            image.type = Image.Type.Sliced;
            image.preserveAspect = false;
            image.color = image.sprite != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            image.raycastTarget = false;
            return image;
        }

        /// <summary>The sender emblem in a row's measured icon window: the channel medallion of the message kind.</summary>
        public static void SetRowIcon(Transform row, string kind)
        {
            Transform t = row.Find("SenderIcon");
            Image im;
            if (t == null)
            {
                var g = new GameObject("SenderIcon", typeof(RectTransform), typeof(Image)); g.transform.SetParent(row, false);
                PlateField f = PlateTextField.Load("Row_Parchment_Normal", "icon_window", "UI/plate_text_fields_mailchat3dv1");
                RectTransform r = (RectTransform)g.transform; r.anchorMin = new Vector2(f.x0, 1f - f.y1); r.anchorMax = new Vector2(f.x1, 1f - f.y0); r.offsetMin = r.offsetMax = Vector2.zero;
                im = g.GetComponent<Image>(); im.preserveAspect = true; im.raycastTarget = false;
            }
            else im = t.GetComponent<Image>();
            string k = (kind ?? string.Empty).ToLowerInvariant();
            string piece = k == "guild" ? "Medallion_Channel_Guild" : k == "event" ? "Medallion_Channel_Banner" : k == "friend" ? "Medallion_Channel_World" : "Medallion_Channel_Announce";
            im.sprite = Load(piece); im.enabled = im.sprite != null;
        }

        public static void ApplyFullscreenShell(Image target, Color fallback)
        {
            if (target == null) return;
            Sprite sprite = Load(InboxShellName);
            if (sprite != null)
            {
                target.sprite = sprite;
                target.type = Image.Type.Simple;
                target.preserveAspect = true;
                target.color = Color.white;
            }
            else
            {
                target.sprite = null;
                target.color = fallback;
                Debug.LogWarning($"[MailInbox] Failed to load shell sprite '{InboxShellName}'.");
            }
            target.raycastTarget = false;
        }
    }
}

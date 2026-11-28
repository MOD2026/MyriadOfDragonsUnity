using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    public enum SocialScreen { Chat, Mail, Friends }

    /// <summary>MS-19: binds the approved Social kits (KIT_SOCIAL_V2 for Chat and Mail, KIT_FRIENDS_V1 for Friends, imported unchanged under
    /// Resources/UI/SocialKit) to the three Social drawer screens. One non-raycast layer per screen sits under every existing control, so child names,
    /// hit regions and logic are untouched. A missing sprite draws nothing (never a black box). Owner rule D34: every Social screen uses the 3-tab header
    /// CHAT / MAIL / FRIENDS - that header belongs to the drawer (HomePagePresenter), not to this layer.</summary>
    public static class SocialKit
    {
        public const string Root = "UI/SocialKit/";
        public const string LayerName = "SocialKitLayer";
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static readonly Color PanelFill = new Color(0.035f, 0.06f, 0.09f, 0.94f);

        /// <summary>WH-76.3: the Chat pieces now come from MailChat3DV1 (the old KIT_SOCIAL_V2 names map to their 3D piece). A map value is "piece" or "piece|left|bottom|right|top" for a 9-sliced copy.</summary>
        private static readonly Dictionary<string, string> Kit3D = new Dictionary<string, string>
        {
            { "Chat_ChannelRow_Normal_Empty", "Row_Read" },
            { "Chat_ChannelRow_Selected_Empty", "Row_Unread" },
            { "Chat_SendButton_Empty", "Button_Send_Normal" },
            { "Chat_InputBar_Empty", "Field_Input|110|0|110|0" },
            { "Chat_ChannelList_FrameRing", "Frame_InboxList8" },
            { "Chat_MessageArea_FrameRing", "Frame_MessagePanel|190|190|190|190" },
            // CR-619: the rest of the Chat / Mail names that have a MailChat3DV1 twin (Friends pieces and the unread dot / arrow / add button have none and stay)
            { "Chat_Bubble_Incoming_Empty", "Row_Message_Dark" },
            { "Chat_Bubble_Outgoing_Empty", "Row_Message_Dark" },
            { "Mail_InboxRow_Normal_Empty", "Row_Parchment_Normal" },
            { "Mail_InboxRow_Selected_Empty", "Row_Parchment_Selected" },
            { "Mail_ListPanel_FrameRing", "Frame_InboxList8" },
            { "Mail_SearchBar_Empty", "Field_Input|110|0|110|0" },
            { "Social_Tab_Chat_Idle_Empty", "Chrome3D:TabTrio_Normal" },
            { "Social_Tab_Friends_Idle_Empty", "Chrome3D:TabTrio_Normal" },
            { "Social_Tab_Mail_Selected_Empty", "Chrome3D:TabTrio_Selected" },
            { "Chat_ChannelIcon_Global", "Medallion_Channel_World" },
            { "Chat_ChannelIcon_Guild", "Medallion_Channel_Guild" },
            { "Chat_ChannelIcon_System", "Medallion_Channel_Announce" },
            { "Chat_ChannelIcon_Trading", "Medallion_Channel_Trade" },
            { "Chat_ChannelIcon_Broadcast", "Medallion_Channel_Banner" },
            { "Chat_ChannelIcon_Event", "Medallion_Channel_Battle" },
        };

        public static Sprite Get(string name)
        {
            if (Cache.TryGetValue(name, out Sprite s) && s != null) return s;
            if (Kit3D.TryGetValue(name, out string spec))
            {
                string[] parts = spec.Split('|');
                string root = parts[0].StartsWith("Chrome3D:", System.StringComparison.Ordinal) ? "UI/Chrome3DV1/pieces/" : "UI/MailChat3DV1/pieces/";
                string piece = parts[0].StartsWith("Chrome3D:", System.StringComparison.Ordinal) ? parts[0].Substring(9) : parts[0];
                Sprite src = Resources.Load<Sprite>(root + piece);
                if (src != null)
                {
                    s = parts.Length == 5
                        ? Sprite.Create(src.texture, src.rect, new Vector2(0.5f, 0.5f), src.pixelsPerUnit, 0, SpriteMeshType.FullRect, new Vector4(float.Parse(parts[1]), float.Parse(parts[2]), float.Parse(parts[3]), float.Parse(parts[4])))
                        : src;
                    Cache[name] = s;
                    return s;
                }
            }
            s = Resources.Load<Sprite>(Root + name);
            Cache[name] = s;
            return s;
        }

        /// <summary>A kit piece at a canvas-pixel box (left, top, width, height); non-raycast. Frame rings are 9-sliced (their borders are set in the import).</summary>
        public static Image Add(Transform parent, string name, string sprite, Vector4 box, bool sliced = false)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            SocialBoardShell.Place((RectTransform)go.transform, box);
            Image img = go.GetComponent<Image>();
            Sprite sp = Get(sprite);
            img.sprite = sp;
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.preserveAspect = false;
            img.color = sp != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            img.raycastTarget = false;
            return img;
        }

        public static Image AddFill(Transform parent, string name, Vector4 box, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            SocialBoardShell.Place((RectTransform)go.transform, box);
            Image img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Same as <see cref="Add"/> for a child of a row/box that occupies canvas box <paramref name="parentBox"/>.</summary>
        public static Image AddIn(Transform parent, string name, string sprite, Vector4 box, Vector4 parentBox, bool sliced = false)
        {
            Image img = Add(parent, name, sprite, box, sliced);
            SocialBoardShell.PlaceIn(img.rectTransform, box, parentBox);
            return img;
        }

        // Backdrop props sit at their native positions in the approved partial backdrop (matched pixel-exact against it).
        private static void AddBackdropStrips(Transform layer)
        {
            // CR-621: the three SocialKit props were matched pixel-exact to the old partial backdrop; the screen now stands on the MailChat3DV1 backdrop (its own scene), so the old props are not drawn (Chat: [KIT] old=0)
            if (Resources.Load<Sprite>("UI/MailChat3DV1/pieces/Backdrop_Chat_1920x1080") != null) return;
            Add(layer, "Backdrop_Left", "Social_Backdrop_Prop_Left_LanternDove", new Vector4(0f, 90f, 182f, 990f));
            Add(layer, "Backdrop_Right", "Social_Backdrop_Prop_Right_WindowLanternDoveQuill", new Vector4(1742f, 90f, 178f, 990f));
            Add(layer, "Backdrop_Bottom", "Social_Backdrop_Prop_Bottom_ParchmentShelf", new Vector4(0f, 928f, 1920f, 152f));
        }

        // Canvas-pixel boxes per screen (left, top, width, height), taken from the approved references (Friends: reference x 1.149).
        public static readonly Vector4 MailListPanel = new Vector4(182f, 146f, 560f, 780f);
        public static readonly Vector4 MailOpenPanel = new Vector4(744f, 146f, 996f, 780f);
        public static readonly Vector4 ChatChannelPanel = new Vector4(164f, 228f, 466f, 746f);
        public static readonly Vector4 ChatMessagePanel = new Vector4(630f, 228f, 1124f, 742f);
        public static readonly Vector4 ChatInputBar = new Vector4(722f, 978f, 772f, 66f);
        public static readonly Vector4 FriendsHeaderStrip = new Vector4(2f, 2f, 1915f, 122f);
        public static readonly Vector4 FriendsProfilePanel = new Vector4(1308f, 149f, 583f, 677f);
        public static readonly Vector4 FriendsSafetyPanel = new Vector4(1308f, 843f, 583f, 197f);

        /// <summary>Points the shared well constants at this screen's kit boxes. Called before the presenter places its content.</summary>
        public static void ApplyLayout(SocialScreen screen)
        {
            switch (screen)
            {
                case SocialScreen.Chat:
                    SocialBoardShell.ListRows = new Vector4(716f, 452f, 940f, 430f);        // message stream (inside the frame, below its crest)
                    SocialBoardShell.DetailHeader = new Vector4(716f, 392f, 940f, 52f);    // open channel's name, below the crest
                    SocialBoardShell.DetailBody = new Vector4(175f, 248f, 443f, 722f);      // the seven channel rows
                    SocialBoardShell.DetailStatus = new Vector4(1160f, 244f, 560f, 200f);   // context facts are not drawn in the kit layout
                    SocialBoardShell.Composer = new Vector4(722f, 978f, 1012f, 68f);        // input bar + SEND
                    break;
                case SocialScreen.Mail:
                    SocialBoardShell.ListRows = new Vector4(192f, 160f, 540f, 744f);
                    SocialBoardShell.RowPitch = 124f; SocialBoardShell.RowHeight = 122f;
                    SocialBoardShell.DetailBody = new Vector4(764f, 166f, 956f, 740f);
                    break;
                case SocialScreen.Friends:
                    SocialBoardShell.ListRows = new Vector4(253f, 149f, 1020f, 880f);
                    SocialBoardShell.RowPitch = 148f; SocialBoardShell.RowHeight = 133f;
                    SocialBoardShell.DetailBody = new Vector4(1308f, 340f, 583f, 440f);
                    SocialBoardShell.DetailStatus = FriendsSafetyPanel;
                    break;
            }
        }

        /// <summary>Builds the screen's kit layer as the first child group of the canvas (under every control).</summary>
        public static Transform BuildLayer(Transform canvas, SocialScreen screen)
        {
            GameObject layerObj = new GameObject(LayerName, typeof(RectTransform));
            layerObj.transform.SetParent(canvas, false);
            UISharedFoundation.StretchFull((RectTransform)layerObj.transform);
            Transform layer = layerObj.transform;

            if (screen != SocialScreen.Friends) AddBackdropStrips(layer);

            switch (screen)
            {
                case SocialScreen.Mail:
                    // WH-76.3: the Mail frames are the MailChat3DV1 pieces MailInboxUiLibrary.BuildLayer draws; the old fills and rings are not drawn
                    break;
                case SocialScreen.Chat:
                    // WH-76.3: MailChat3DV1 frames (the channel list at its native aspect, the message area as a 9-slice) and the input field piece
                    // the channel rows carry their own Row_Read / Row_Unread plates: the 8-slot inbox frame is not drawn behind them (its baked slots would not line up with seven rows)
                    Add(layer, "ChatMessageRing", "Chat_MessageArea_FrameRing", ChatMessagePanel, true);
                    Add(layer, "ChatInputPlate", "Chat_InputBar_Empty", ChatInputBar, true);
                    break;
                case SocialScreen.Friends:
                    AddFill(layer, "FriendsHeaderFill", FriendsHeaderStrip, PanelFill);
                    Add(layer, "FriendsHeaderRing", "Friends_HeaderStrip_FrameRing", FriendsHeaderStrip, true);
                    // The rail keeps only the Friends section: Requests and Find Player stay retired (FriendsOpenValues refuses them).
                    Add(layer, "FriendsRailTab", "Friends_Rail_Tab_Friends_Selected_Empty", new Vector4(28f, 131f, 198f, 207f));
                    Text railLabel = SocialBoardShell.MakeText(layer, "FriendsRailLabel", "Friends", 26, TextAnchor.MiddleCenter, SocialBoardShell.Ivory, true);
                    railLabel.font = HomeArtBoundLayout.CinzelBold();
                    SocialBoardShell.Place(railLabel.rectTransform, new Vector4(28f, 276f, 198f, 40f));
                    Add(layer, "FriendsRailOrnament", "Friends_Rail_Ornament_Bottom", new Vector4(25f, 880f, 202f, 177f));
                    AddFill(layer, "FriendsProfileFill", FriendsProfilePanel, PanelFill);
                    AddFill(layer, "FriendsSafetyFill", FriendsSafetyPanel, PanelFill);
                    Add(layer, "FriendsProfileRing", "Friends_ProfilePanel_FrameRing", FriendsProfilePanel, true);
                    Add(layer, "FriendsSafetyRing", "Friends_SafetyPanel_FrameRing", FriendsSafetyPanel, true);
                    break;
            }
            return layer;
        }

        /// <summary>Lays a row plate (kit sprite) under a row's content as its first child; <paramref name="selected"/> swaps the sprite.</summary>
        public static Image EnsureRowPlate(Transform row, string normalSprite, string selectedSprite, bool selected, bool sliced)
        {
            Transform t = row.Find("KitPlate");
            Image img;
            if (t == null)
            {
                GameObject go = new GameObject("KitPlate", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(row, false);
                go.transform.SetAsFirstSibling();
                UISharedFoundation.StretchFull((RectTransform)go.transform);
                img = go.GetComponent<Image>();
                img.raycastTarget = false;
                img.preserveAspect = false;
            }
            else img = t.GetComponent<Image>();
            Sprite sp = Get(selected ? selectedSprite : normalSprite);
            img.sprite = sp;
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.color = sp != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            return img;
        }

        /// <summary>The screen's own title text is replaced by the drawer's 3-tab header; the Text stays (value intact) but is not drawn. The identity line moves to
        /// the free top-right corner.</summary>
        public static void QuietHeader(Transform header)
        {
            Transform title = header.Find("Title");
            if (title != null) { Text t = title.GetComponent<Text>(); if (t != null) t.enabled = false; }
            Transform who = header.Find("SelfIdentity");
            if (who != null)
            {
                Text wt = who.GetComponent<Text>();
                if (wt != null) { wt.alignment = TextAnchor.MiddleRight; wt.fontSize = 22; }
                SocialBoardShell.PlaceIn((RectTransform)who, new Vector4(1480f, 44f, 392f, 40f), SocialBoardShell.Header);
            }
        }
    }
}

using System;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-584: the four Vanguard modes.</summary>
    public enum VanguardMode { VeinRelay, CommandCircuit, Expedition, WarRoom, GuildExpedition, Missions }      // CR-1520 (P1520 F): Missions = the Missions & Cargo (Tavern) screen; Expedition = the Empire Expedition (attempts per UTC day)

    /// <summary>CR-584: ONE short how-to-play card per Vanguard mode. It opens by itself the first time the mode is entered (a device-only flag per mode, PlayerPrefs, no save-shape change) and a "?" on the
    /// screen reopens it. Copy is StringTable keys (vanguard.howto.[mode].title / .body) with English defaults; MS and ZH come from ST-7. The card is the approved Login kit's Frame_Panel and primary button.</summary>
    public static class VanguardHowTo
    {
        public const string CardName = "VanguardHowToCard", HelpButtonName = "Btn_HowTo";
        private const string Login = "UI/LoginOnboarding3DV1/pieces/";

        private static string Key(VanguardMode m) => "mod.howto." + m.ToString().ToLowerInvariant() + ".v1";
        public static bool Seen(VanguardMode m) { try { return PlayerPrefs.GetInt(Key(m), 0) == 1; } catch (Exception) { return false; } }
        public static void MarkSeen(VanguardMode m) { try { PlayerPrefs.SetInt(Key(m), 1); PlayerPrefs.Save(); } catch (Exception) { } }
        public static void ResetForTests(VanguardMode m) { try { PlayerPrefs.DeleteKey(Key(m)); } catch (Exception) { } }

        private static string KeyOf(VanguardMode m) => "vanguard.howto." + m.ToString().ToLowerInvariant();

        public static string TitleOf(VanguardMode m)
        {
            switch (m)
            {
                case VanguardMode.VeinRelay: return StringTable.T(KeyOf(m) + ".title", "Vein Relay");
                case VanguardMode.CommandCircuit: return StringTable.T(KeyOf(m) + ".title", "Command Circuit");
                case VanguardMode.Expedition: return StringTable.T(KeyOf(m) + ".title", "Expedition");
                case VanguardMode.Missions: return StringTable.T(KeyOf(m) + ".title", "Missions & Cargo");
                case VanguardMode.GuildExpedition: return StringTable.T(KeyOf(m) + ".title", "Guild Expedition");      // CR-616 (C15)
                default: return StringTable.T(KeyOf(m) + ".title", "War Room");
            }
        }

        public static string BodyOf(VanguardMode m)
        {
            switch (m)
            {
                case VanguardMode.VeinRelay:
                    return StringTable.T(KeyOf(m) + ".body", "A beam points at one of the three lanes.\nWhen it ends, tap that lane. Chain correct taps for a combo.");
                case VanguardMode.CommandCircuit:
                    return StringTable.T(KeyOf(m) + ".body", "Three trials a day, each a battle with your saved deck.\nWin a trial, then claim its 800 Materials.");
                case VanguardMode.Expedition:
                    return StringTable.T(KeyOf(m) + ".body", "Use up to 3 attempts per UTC day.\nUnused attempts bank up to 6.");
                case VanguardMode.Missions:
                    return StringTable.T(KeyOf(m) + ".body", "Pick a mission and tap ASSIGN to send your heroes. It costs Stamina and takes time.\nWhen it ends, collect the Gold and Materials. More slots open as the Tavern levels up.");
                case VanguardMode.GuildExpedition:
                    return StringTable.T(KeyOf(m) + ".body", "Your guild works on one objective together.\nPick an objective, join its battle, and claim a reward at each milestone.");      // CR-616 (C15)
                default:
                    return StringTable.T(KeyOf(m) + ".body", "Rebuild a recovered record under its rule.\nUse a hint, then reset when needed.");
            }
        }

        /// <summary>The "?" on the screen, and the card the first time the mode is entered (Play Mode only: an EditMode screen test never gets the card).</summary>
        public static void Attach(Transform parent, VanguardMode mode)
        {
            if (parent == null) return;
            AttachHelp(parent, mode);
            if (Application.isPlaying && !Seen(mode)) Show(parent, mode);
        }

        /// <summary>Just the "?" (a screen that shows the card itself at another moment).</summary>
        public static void AttachHelp(Transform parent, VanguardMode mode)
        {
            if (parent == null) return;
            Transform old = parent.Find(HelpButtonName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var go = new GameObject(HelpButtonName, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Guild3D.PlaceTopLeft((RectTransform)go.transform, 1806f, 156f, 64f, 64f);
            Image img = go.GetComponent<Image>();
            img.sprite = Resources.Load<Sprite>("UI/VeinRelay3DV1/pieces/Badge_Orb_Blue"); img.preserveAspect = true; img.raycastTarget = true;
            Button b = go.GetComponent<Button>(); b.targetGraphic = img; b.transition = Selectable.Transition.None; TouchTarget.Expand(img);      // CR-658: the 64 px "?" has an 88 px hit area
            b.onClick.AddListener(() => Show(parent, mode));
            Text q = Guild3D.Label(go.transform, "Q", "?", 0f, 0f, 64f, 64f, 36, Color.white, true);
            q.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        /// <summary>Opens the card over the screen (one at a time); GOT IT closes it and records that the mode's card was seen.</summary>
        public static GameObject Show(Transform parent, VanguardMode mode, Action onClosed = null)
        {
            if (parent == null) return null;
            Transform old = parent.Find(CardName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var dim = new GameObject(CardName, typeof(RectTransform), typeof(Image));
            dim.transform.SetParent(parent, false);
            var dr = (RectTransform)dim.transform; dr.anchorMin = Vector2.zero; dr.anchorMax = Vector2.one; dr.offsetMin = dr.offsetMax = Vector2.zero;
            Image di = dim.GetComponent<Image>(); di.color = new Color(0f, 0f, 0f, 0.62f); di.raycastTarget = true;      // absorbs every tap behind the card
            dim.transform.SetAsLastSibling();

            // Frame_Panel 861 x 886 at 700 x 721: its open window is about 16.5 to 84 percent across and 19 to 83 percent down
            var frame = new GameObject("Frame", typeof(RectTransform), typeof(Image));
            frame.transform.SetParent(dim.transform, false);
            Guild3D.PlaceTopLeft((RectTransform)frame.transform, 610f, 170f, 700f, 721f);
            Image fi = frame.GetComponent<Image>(); fi.sprite = EmpireSpriteLoader.Load(Login + "Frame_Panel"); fi.preserveAspect = false; fi.raycastTarget = false; fi.enabled = fi.sprite != null;
            Color gold = new Color(1f, 0.84f, 0.42f, 1f), ivory = new Color(0.949f, 0.898f, 0.788f, 1f);
            Text title = Guild3D.Label(dim.transform, "Title", TitleOf(mode), 726f, 322f, 472f, 62f, 30, gold, true);
            title.horizontalOverflow = HorizontalWrapMode.Wrap; title.verticalOverflow = VerticalWrapMode.Truncate;
            Text body = Guild3D.Label(dim.transform, "Body", BodyOf(mode), 726f, 396f, 472f, 270f, 26, ivory, false);
            body.horizontalOverflow = HorizontalWrapMode.Wrap; body.verticalOverflow = VerticalWrapMode.Truncate;

            var btn = new GameObject("Btn_GotIt", typeof(RectTransform), typeof(Image), typeof(Button));
            btn.transform.SetParent(dim.transform, false);
            Guild3D.PlaceTopLeft((RectTransform)btn.transform, 835f, 690f, 250f, 60f);
            Image bi = btn.GetComponent<Image>(); bi.sprite = EmpireSpriteLoader.Load(Login + "Button_Primary_Normal"); bi.preserveAspect = false; bi.raycastTarget = true;
            Button bb = btn.GetComponent<Button>(); bb.targetGraphic = bi; bb.transition = Selectable.Transition.None;
            bb.onClick.AddListener(() =>
            {
                MarkSeen(mode);
                if (dim != null) UnityEngine.Object.DestroyImmediate(dim);
                onClosed?.Invoke();
            });
            Text t = Guild3D.Label(btn.transform, "Text", StringTable.T("vanguard.howto.got_it", "GOT IT"), 20f, 4f, 210f, 52f, 28, Color.white, true);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return dim;
        }
    }
}

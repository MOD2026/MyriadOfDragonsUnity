using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>LOGIN-2: the shell the six login screens share (UX91_LoginOnboarding on LoginOnboarding3DV1): a dimmed canvas, the framed panel at the same place as the age, link and delete modals,
    /// the title with its rule, a text-only secondary action and Close. Positions are 1920x1080 top-left px; text is 22 px or larger (Login3D.Label).</summary>
    public abstract class LoginModalBase : MonoBehaviour
    {
        protected const float PanelX = 440f, PanelY = 40f, PanelW = 1040f, PanelH = 1000f;

        protected GameObject CanvasObj;
        protected Transform Root;
        protected Rect Usable;

        public GameObject CanvasObjectForTests => CanvasObj;

        /// <summary>MT-74: a dialog that is only information (Cloud Save) is dismissed by a tap on its dimmed area or Esc / Android back, so it can never sit over the screen below. Consent, age and similar gates keep this false.</summary>
        protected virtual bool DismissOnDim => false;

        public bool CanBeDismissed => DismissOnDim;

        public void Dismiss() { OnDismissed(); Close(); }

        protected virtual void OnDismissed() { }

        private void Update()
        {
            if (DismissOnDim && CanvasObj != null && Input.GetKeyDown(KeyCode.Escape)) Dismiss();
        }

        public const string SceneCastleMoon = "Scene_Castle_Moon", SceneHeroSunrise = "Scene_Hero_Sunrise", SceneHeroCloak = "Scene_Hero_Cloak", SceneBridgeNight = "Scene_Bridge_Night";

        protected void BuildShell(string canvasName, string scenePiece = null)
        {
            Canvas canvas = UISharedFoundation.CreateScreenCanvas(canvasName, new Vector2(1920, 1080));
            CanvasObj = canvas.gameObject;
            canvas.sortingOrder = 160;
            CinzelScreenSkin.Attach(CanvasObj);
            Image dim = new GameObject("Dim", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            dim.transform.SetParent(CanvasObj.transform, false);
            UISharedFoundation.StretchFull(dim.rectTransform);
            dim.color = new Color(0f, 0f, 0f, 0.78f);
            if (DismissOnDim)
            {
                Button dimButton = dim.gameObject.AddComponent<Button>();
                dimButton.targetGraphic = dim; dimButton.transition = Selectable.Transition.None;
                dimButton.onClick.AddListener(Dismiss);
            }
            Root = CanvasObj.transform;
            Usable = Login3D.Usable(PanelX, PanelY, PanelW, PanelH);
            Sprite scene = string.IsNullOrEmpty(scenePiece) ? null : Guild3D.Get(Login3D.Kit, scenePiece);
            if (scene != null)
            {
                // the Landing's night castle backdrop full screen behind the plate, 40 percent dark scrim (replaces the plain black dim)
                Sprite night = Resources.Load<Sprite>("UI/StartupSoftLanding/Runtime/Startup_Finished_Backdrop_1920x1080");
                dim.color = new Color(0f, 0f, 0f, night != null ? 0.4f : 0.78f);
                if (night != null)
                {
                    var bg = new GameObject("NightBackdrop", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    bg.transform.SetParent(CanvasObj.transform, false); bg.transform.SetSiblingIndex(0);
                    UISharedFoundation.StretchFull(bg.rectTransform);
                    bg.sprite = night; bg.raycastTarget = false; bg.preserveAspect = false;
                }
            }
            if (scene == null)
            {
                Login3D.Frame(Root, "Panel", PanelX, PanelY, PanelW, PanelH);      // no scene for this screen (or it is missing): the plain frame
                return;
            }
            // GUI-172: the painted scene is the panel (it carries its own frame, banners and torches). A dark scrim sits behind the text so copy stays readable over the painting.
            float sh = PanelH, sw = sh * scene.rect.width / scene.rect.height;
            Guild3D.Piece(Root, "Scene", Login3D.Kit, scenePiece, 960f - sw * 0.5f, PanelY, sw, sh);
            Image scrim = new GameObject("TextScrim", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            scrim.transform.SetParent(Root, false); scrim.raycastTarget = false; scrim.color = new Color(0.02f, 0.03f, 0.07f, 0.66f);
            Guild3D.PlaceTopLeft((RectTransform)scrim.transform, Usable.x - 36f, Usable.y - 20f, Usable.width + 72f, Usable.height + 40f);
        }

        /// <summary>The title, its rule and an optional one-line subtitle. Returns the y below them.</summary>
        protected float Title(string title, string subtitle = null)
        {
            Login3D.Label(Root, "Title", title, Usable.x, Usable.y, Usable.width, 54f, 36, Login3D.Gold, true);
            // the divider sits BELOW the lettering (never over it): about 30 px under the title, and under the subtitle when there is one
            const float dw = 150f, dh = dw * 154f / 480f;      // Divider_Flourish is a half; the pair meets at the centre
            float textBottom = Usable.y + 54f;
            if (!string.IsNullOrEmpty(subtitle)) { Login3D.Label(Root, "Subtitle", subtitle, Usable.x, Usable.y + 54f, Usable.width, 30f, 22, Login3D.Dim, false); textBottom = Usable.y + 84f; }
            float cx = Usable.x + Usable.width * 0.5f, dy = textBottom + 4f;
            Guild3D.Piece(Root, "TitleRuleL", Login3D.Kit, "Divider_Flourish", cx - dw, dy, dw, dh);
            Guild3D.Piece(Root, "TitleRuleR", Login3D.Kit, "Divider_Flourish", cx + dw, dy, dw, dh).transform.localScale = new Vector3(-1f, 1f, 1f);      // top-left pivot: a flipped piece extends LEFT of its x, so it is placed at the far edge
            return dy + dh + 6f;
        }

        /// <summary>A text-only action (SWITCH ACCOUNT, CANCEL, PLAY AS GUEST): a near-invisible hit plate with the label on it, as NOT NOW is built.</summary>
        protected Button TextAction(string name, string label, float centreX, float y, float w, UnityAction onClick)
        {
            Button b = Guild3D.PieceButton(Root, name, Login3D.Kit, "Rule_Or", centreX - w * 0.5f, y, w, 40f, onClick);
            UiHitArea.Ensure(b);
            Image im = b.GetComponent<Image>(); im.sprite = null; im.color = new Color(1f, 1f, 1f, 0.004f);
            Login3D.Label(b.transform, "Text", label, 0f, 0f, w, 40f, 22, Login3D.Ivory, true);
            return b;
        }

        private static Sprite _circle;

        private static Sprite CircleSprite()
        {
            if (_circle != null) return _circle;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float r = n * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dist = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - dist)));
                }
            tex.Apply();
            _circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return _circle;
        }

        /// <summary>A portrait medallion: the Avatar3DV1 Ring_Large with the default portrait masked to its window. x, y = top-left in 1920x1080 px, w = ring width.</summary>
        protected void AddMedallion(string name, float x, float y, float w)
        {
            const float aspect = 451f / 432f;      // Avatar_Medallion_Frame (GUI-172)
            float h = w * aspect;
            Guild3D.Piece(Root, name + "Ring", Login3D.Kit, "Avatar_Medallion_Frame", x, y, w, h);
            PlateField pw = PlateTextField.Load("Avatar_Medallion_Frame", "avatar_window", Guild3D.FieldsPath(Login3D.Kit));
            float px = x + pw.x0 * w, py = y + pw.y0 * h, pwid = (pw.x1 - pw.x0) * w, phei = (pw.y1 - pw.y0) * h;
            float s = Mathf.Min(pwid, phei);
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Mask));
            go.transform.SetParent(Root, false);
            Image m = go.GetComponent<Image>(); m.sprite = CircleSprite(); m.raycastTarget = false;
            go.GetComponent<Mask>().showMaskGraphic = false;
            Guild3D.PlaceTopLeft((RectTransform)go.transform, px + (pwid - s) * 0.5f, py + (phei - s) * 0.5f, s, s);
            var pic = new GameObject("Picture", typeof(RectTransform), typeof(Image));
            pic.transform.SetParent(go.transform, false);
            Image pi = pic.GetComponent<Image>(); pi.sprite = Resources.Load<Sprite>("UI/Portraits/Sovereign"); pi.raycastTarget = false; pi.preserveAspect = true;
            var pr = (RectTransform)pic.transform;
            pr.anchorMin = Vector2.zero; pr.anchorMax = Vector2.one; pr.offsetMin = new Vector2(-s * 0.25f, -s * 0.9f); pr.offsetMax = new Vector2(s * 0.25f, s * 0.1f);
        }

        public void Close()
        {
            if (CanvasObj != null)
            {
                CanvasObj.SetActive(false);
                if (Application.isPlaying) Destroy(CanvasObj); else DestroyImmediate(CanvasObj);
                CanvasObj = null;
            }
            if (Application.isPlaying) Destroy(this); else DestroyImmediate(this);
        }
    }
}

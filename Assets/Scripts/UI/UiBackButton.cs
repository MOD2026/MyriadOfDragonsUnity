using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>The one Back button every full screen uses: same position (top-left, inside the safe area), size, plate and label.
    /// The plate is the existing approved secondary bronze button sprite (HomeV3UiLibrary.ApplyNeutralActionButton), the same look Campaign
    /// already has. Nothing here is screen-specific: callers pass only the parent and the click action.</summary>
    public static class UiBackButton
    {
        /// <summary>1920x1080 canvas pixels, top-left origin. Inside the safe area (48,32)-(1872,1048).</summary>
        public const float LeftPx = 48f;
        public const float TopPx = 32f;
        public const float WidthPx = 160f;
        public const float HeightPx = 96f;
        public const string DefaultName = "Btn_Back";

        /// <summary>Builds the shared Back button under <paramref name="parent"/> (a 1920x1080-space container) and returns its Button.</summary>
        public static Button Create(Transform parent, UnityEngine.Events.UnityAction onClick, string name = DefaultName)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            Vector4 safe = CanvasFit.SafeInsetsNow();      // MT-77: clear of a notch or rounded corner
            rect.anchoredPosition = new Vector2(Mathf.Max(LeftPx, safe.x + 16f), -Mathf.Max(TopPx, safe.y + 16f));
            rect.sizeDelta = new Vector2(WidthPx, HeightPx);

            Image img = obj.GetComponent<Image>();
            img.raycastTarget = true;
            Button button = obj.GetComponent<Button>();
            button.targetGraphic = img;
            Sprite normal = EmpireSpriteLoader.Load("UI/Chrome3DV1/pieces/Back_Normal");
            Sprite pressed = EmpireSpriteLoader.Load("UI/Chrome3DV1/pieces/Back_Pressed");
            if (normal != null)
            {
                img.sprite = normal;
                img.type = Image.Type.Sliced;
                img.preserveAspect = false;
                img.color = Color.white;
                button.transition = Selectable.Transition.SpriteSwap;
                button.spriteState = new SpriteState { pressedSprite = pressed, highlightedSprite = normal, selectedSprite = normal };
            }
            else HomeV3UiLibrary.ApplyNeutralActionButton(button, img);
            TouchTarget.Expand(button);
            if (onClick != null) button.onClick.AddListener(onClick);
            obj.AddComponent<InteractionStateController>().Tier = UIDesignTokens.FrameTier.Tier3Utility;

            Text label = UISharedFoundation.CreateText(obj.transform, "Text", StringTable.T("uibackbutton.back", "< BACK"), UITextRole.Body, TextAnchor.MiddleCenter,
                Color.white, true, new Vector2(150f, 36f));
            label.fontSize = 22;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.raycastTarget = false;
            UISharedFoundation.ApplyTextShadow(label);
            RectTransform lr = label.rectTransform;
            // Inside the plate interior (the bevel is ~16 px): label band y 50-78 of 96, centred; the icon above it at y 18-46.
            lr.anchorMin = new Vector2(0.5f, 0.5f);
            lr.anchorMax = new Vector2(0.5f, 0.5f);
            lr.pivot = new Vector2(0.5f, 0.5f);
            lr.anchoredPosition = new Vector2(0f, -16f);
            lr.sizeDelta = new Vector2(140f, 28f);
            // The plate carries the arrow icon: showing "< BACK" as well overlapped it low on the plate (owner screenshots, MS-24). The label keeps
            // its value (screen readers and tests look it up) but is not drawn.
            label.enabled = false;

            Sprite icon = Resources.Load<Sprite>("UI/Icons3D/Icon_Back");
            if (icon != null)
            {
                GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconObj.transform.SetParent(obj.transform, false);
                Image iconImg = iconObj.GetComponent<Image>();
                iconImg.sprite = icon;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
                RectTransform ir = iconImg.rectTransform;
                ir.anchorMin = new Vector2(0.5f, 0.5f);
                ir.anchorMax = new Vector2(0.5f, 0.5f);
                ir.pivot = new Vector2(0.5f, 0.5f);
                ir.anchoredPosition = Vector2.zero;
                ir.sizeDelta = new Vector2(44f, 44f);
            }
            return button;
        }
    }
}

using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    public sealed class HomeAmbientLayer : MonoBehaviour
    {
        private readonly Image[] _dragons = new Image[2];
        private readonly RawImage[] _clouds = new RawImage[2];
        private Image _shafts;
        private HomeAmbientLogic _logic;
        private Sprite[][] _dragonFrames;
        private RectTransform _root;
        private RectTransform _skyBand;

        public static void AddTo(Transform parent)
        {
            GameObject go = new GameObject("HomeAmbientLayer", typeof(RectTransform), typeof(HomeAmbientLayer));
            go.transform.SetParent(parent, false);
            go.transform.SetSiblingIndex(1);
            go.GetComponent<HomeAmbientLayer>().Initialize();
        }

        public void Initialize()
        {
            _root = (RectTransform)transform;
            _root.anchorMin = Vector2.zero; _root.anchorMax = Vector2.one; _root.offsetMin = Vector2.zero; _root.offsetMax = Vector2.zero;
            GameObject sky = new GameObject("HomeAmbientSkyBand", typeof(RectTransform), typeof(RectMask2D));
            sky.transform.SetParent(transform, false);
            _skyBand = (RectTransform)sky.transform;
            _skyBand.anchorMin = new Vector2(0f, 0.6f); _skyBand.anchorMax = Vector2.one; _skyBand.offsetMin = Vector2.zero; _skyBand.offsetMax = Vector2.zero;
            _logic = new HomeAmbientLogic();
            _dragonFrames = new Sprite[3][];
            string[] dragonNames = { "HOME_Dragon_Red_Flight_384x256", "HOME_Dragon_Crimson_Flight_384x256", "HOME_Dragon_Far_Flight_384x256" };
            for (int s = 0; s < dragonNames.Length; s++)
            {
                Texture2D texture = Resources.Load<Texture2D>("UI/Home/Ambient/" + dragonNames[s]);
                _dragonFrames[s] = new Sprite[HomeAmbientLogic.DragonFrameCount];
                if (texture == null) continue;
                for (int f = 0; f < _dragonFrames[s].Length; f++) _dragonFrames[s][f] = Sprite.Create(texture, new Rect(f * texture.width / 8f, 0f, texture.width / 8f, texture.height), new Vector2(0.5f, 0.5f), 100f);
            }
            for (int i = 0; i < _dragons.Length; i++) { _dragons[i] = NewImage("Dragon" + i); _dragons[i].color = new Color(1f, 1f, 1f, i == 1 ? 0.38f : 0.78f); }
            _clouds[0] = NewRaw("CloudNear", "HOME_Cloud_Layer_1_2103x748", 0.24f);
            _clouds[1] = NewRaw("CloudFar", "HOME_Cloud_Layer_2_2172x724", 0.20f);
            _shafts = NewImage("LightShafts", _skyBand); _shafts.sprite = Resources.Load<Sprite>("UI/Home/Ambient/HOME_Light_Shafts_1672x941"); _shafts.color = new Color(1f, 0.94f, 0.9f, 0.18f);
            // CC12 (D276): the cloud and shaft sprites carry a dark opaque matte and show as hard-edged rectangles; off until re-cut with a true alpha
            _shafts.gameObject.SetActive(false); _clouds[0].gameObject.SetActive(false); _clouds[1].gameObject.SetActive(false);
        }

        private Image NewImage(string name, Transform parent = null) { GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent != null ? parent : transform, false); Image image = go.GetComponent<Image>(); image.raycastTarget = false; return image; }
        private RawImage NewRaw(string name, string resource, float alpha) { GameObject go = new GameObject(name, typeof(RectTransform), typeof(RawImage)); go.transform.SetParent(_skyBand, false); RawImage image = go.GetComponent<RawImage>(); image.texture = Resources.Load<Texture2D>("UI/Home/Ambient/" + resource); image.uvRect = new Rect(0f, 0f, 2f, 1f); image.color = new Color(1.12f, 0.88f, 0.92f, alpha); image.raycastTarget = false; RectTransform rt = (RectTransform)go.transform; rt.anchorMin = new Vector2(0f, 0.5f); rt.anchorMax = new Vector2(0f, 0.5f); rt.pivot = new Vector2(0f, 0.5f); rt.sizeDelta = new Vector2(1920f, 682f); return image; }

        private void Update()
        {
            float width = _root.rect.width > 0f ? _root.rect.width : 1920f;
            float height = _root.rect.height > 0f ? _root.rect.height : 1080f;
            float skyHeight = height * 0.4f;
            _logic.Step(Time.deltaTime, width, height, MotionPolicy.ReduceMotion);
            if (MotionPolicy.ReduceMotion) { _shafts.color = new Color(1f, 0.94f, 0.9f, 0.18f); return; }
            for (int i = 0; i < _dragons.Length; i++) { HomeAmbientDragon d = _logic.GetDragon(i); RectTransform rt = (RectTransform)_dragons[i].transform; rt.anchoredPosition = new Vector2(d.X - width * 0.5f, d.Y - height * 0.5f); rt.sizeDelta = new Vector2(d.Width, d.Width * 0.67f); if (_dragonFrames[i == 1 ? 2 : 0][d.SpriteIndex] != null) _dragons[i].sprite = _dragonFrames[i == 1 ? 2 : 0][d.SpriteIndex]; }
            _shafts.color = new Color(1f, 0.94f, 0.9f, _logic.ShaftAlpha);
            RectTransform shaftRect = _shafts.rectTransform; shaftRect.anchorMin = Vector2.zero; shaftRect.anchorMax = Vector2.one; shaftRect.offsetMin = Vector2.zero; shaftRect.offsetMax = Vector2.zero;
            for (int i = 0; i < _clouds.Length; i++) { RectTransform rt = (RectTransform)_clouds[i].transform; rt.anchoredPosition = new Vector2((i == 0 ? _logic.NearCloudOffset : _logic.FarCloudOffset) - width * 0.5f, -skyHeight * 0.18f + i * 18f); }
        }
    }
}

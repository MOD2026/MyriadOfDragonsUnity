using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CC13 2026-11-08: a tiny build stamp (commit + build time) in the bottom-left corner of every screen of a REVIEW build, so each owner screenshot
    /// says which build it came from. The text comes from StreamingAssets/build_stamp.txt, written by the Windows build; no file means no label.
    /// Never shown in a store build (ReviewBuild.IsOn is false there). Not interactive.
    /// </summary>
    public static class BuildStampOverlay
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (!Application.isPlaying || !MyriadOfDragons.Metagame.ReviewBuild.IsOn) return;
            if (ModReel.Active) return;      // CR-650: the demo reel shows no BUILD stamp
            string text = null;
            try
            {
                string path = System.IO.Path.Combine(Application.streamingAssetsPath, "build_stamp.txt");
                if (System.IO.File.Exists(path)) text = System.IO.File.ReadAllText(path).Trim();
            }
            catch (System.Exception) { }
            if (string.IsNullOrEmpty(text) || GameObject.Find("BuildStampOverlay") != null) return;

            GameObject root = new GameObject("BuildStampOverlay", typeof(Canvas), typeof(CanvasScaler));
            Object.DontDestroyOnLoad(root);
            Canvas canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32000;
            CanvasScaler scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = 0.5f;

            GameObject go = new GameObject("Stamp", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(root.transform, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f); rt.pivot = new Vector2(0f, 0f); rt.anchoredPosition = new Vector2(8f, 4f); rt.sizeDelta = new Vector2(520f, 24f);
            Text t = go.GetComponent<Text>();
            t.font = MyriadOfDragons.UI.BodyFont.Regular(); t.fontSize = 16; t.alignment = TextAnchor.LowerLeft;
            t.color = new Color(1f, 1f, 1f, 0.75f); t.text = text + " tier=" + DeviceTiers.Current;      // CR-1605: the tier the device got t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            Shadow shadow = go.AddComponent<Shadow>(); shadow.effectColor = new Color(0f, 0f, 0f, 0.9f); shadow.effectDistance = new Vector2(1f, -1f);
        }
    }
}

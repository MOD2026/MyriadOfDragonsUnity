using System;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    public static class WorldGradeConfig
    {
        [Serializable] private sealed class File
        {
            public bool enabled = true;
            public float saturation = 1.04f;
            public float contrast = 1.03f;
            public Color tint = new Color(0.96f, 0.98f, 0.92f, 1f);
        }

        public static void Apply(Material material, string screen)
        {
            if (material == null) return;
            File f = Load();
            if (!f.enabled) return;
            if (material.HasProperty("_Color")) material.SetColor("_Color", f.tint);
            if (material.HasProperty("_Tint")) material.SetColor("_Tint", f.tint);
            Debug.Log("[GRADE] screen=" + screen + " saturation=" + f.saturation.ToString("0.00")
                + " contrast=" + f.contrast.ToString("0.00") + " tint=" + f.tint);
        }

        private static File Load()
        {
            TextAsset asset = Resources.Load<TextAsset>("Config/world_grade");
            if (asset == null) return new File();
            try { return JsonUtility.FromJson<File>(asset.text) ?? new File(); }
            catch (Exception) { return new File(); }
        }
    }
}

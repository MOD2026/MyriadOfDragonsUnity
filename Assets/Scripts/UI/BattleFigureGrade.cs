using System;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    [Serializable]
    public sealed class BattleFigureGradeData
    {
        public bool enabled = true;
        public float saturation = 1.15f;
        public float contrast = 1.10f;
        public float exposure = 0.92f;
    }

    public static class BattleFigureGrade
    {
        private static BattleFigureGradeData _data;
        private static bool _logged;
        public static BattleFigureGradeData Current
        {
            get
            {
                if (_data != null) return _data;
                TextAsset asset = Resources.Load<TextAsset>("Config/battle_figure_grade");
                try { _data = asset == null ? new BattleFigureGradeData() : JsonUtility.FromJson<BattleFigureGradeData>(asset.text); }
                catch (Exception) { _data = new BattleFigureGradeData(); }
                if (_data == null) _data = new BattleFigureGradeData();
                _data.saturation = Mathf.Clamp(_data.saturation, 0f, 2f);
                _data.contrast = Mathf.Clamp(_data.contrast, 0f, 2f);
                _data.exposure = Mathf.Clamp(_data.exposure, 0.5f, 1.5f);
                return _data;
            }
        }
        public static Material Apply(RawImage view, out bool shaderOk)
        {
            shaderOk = false;
            if (view == null || !Current.enabled) return null;
            Shader shader = Shader.Find("MyriadOfDragons/FigureGrade");
            if (shader != null)
            {
                Material material = new Material(shader) { name = "BattleFigureGradeMaterial" };
                material.SetFloat("_Saturation", Current.saturation); material.SetFloat("_Contrast", Current.contrast); material.SetFloat("_Exposure", Current.exposure);
                view.material = material; shaderOk = true; return material;
            }
            view.color = new Color(Current.exposure, Current.exposure, Current.exposure, 1f);
            return null;
        }
        public static void LogOnce(bool shaderOk)
        {
            if (_logged) return; _logged = true;
            Debug.Log("[GRADE] shader=" + (shaderOk ? "ok" : "fallback") + " sat=" + Current.saturation.ToString("0.00") + " con=" + Current.contrast.ToString("0.00") + " exp=" + Current.exposure.ToString("0.00"));
        }
    }
}

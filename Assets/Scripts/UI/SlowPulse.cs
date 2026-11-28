using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>A slow alpha pulse (period 2.4 s) on a decorative glow; Reduced Motion holds one steady alpha. Never takes input. (Moved here from the deleted ShopSuppliesReviewKit; EmpireBasePlates uses it.)</summary>
    public sealed class SlowPulse : MonoBehaviour
    {
        private Image _img;
        private void OnEnable() { _img = GetComponent<Image>(); if (_img != null) _img.raycastTarget = false; Tick(); }
        private void Update() { Tick(); }
        private void Tick()
        {
            if (_img == null) return;
            float a = MotionPolicy.ReduceMotion ? 0.6f : 0.35f + 0.5f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / 2.4f));
            _img.color = new Color(1f, 0.88f, 0.5f, a);
        }
    }
}

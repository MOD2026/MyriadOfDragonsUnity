using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-110: drag-to-place for the large hand cards. A drag that starts mostly HORIZONTAL (toward the board) carries the card (ghost, lane highlights, drop on a row); a mostly VERTICAL drag scrolls the hand column.
    /// Presentation only: the owner (GameBootstrap) decides what a drop does, through the existing select / OnLanePressed routes, so every rule and the tutorial gate stay where they were.
    /// </summary>
    public sealed class HandCardDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public ScrollRect Scroll;
        public System.Func<bool> CanDrag;
        public System.Action<PointerEventData> OnStart, OnMove, OnEnd;
        private bool _carrying, _scrolling, _decided;
        /// <summary>CR-1988 (P2264b, BS P2257): the PHONE gesture rule (thresholds below, a dead zone between them). Off (Windows, the editor) the card keeps today's rule: <see cref="IsCarryGesture"/> on the first drag delta.</summary>
        public bool PhoneGestures;

        /// <summary>What a drag since the press means on the phone: nothing yet (Wait), a horizontal scroll of the row (Scroll) or an upward lift of the card (Lift).</summary>
        public enum HandGesture { Wait, Scroll, Lift }
        public const float PhoneScrollMinPx = 32f, PhoneLiftMinPx = 48f, PhoneDirectionRatio = 1.25f;

        /// <summary>
        /// Plain rule, canvas pixels since the press with y DOWN (so up is negative): a horizontal scroll starts when |dx| >= 32 and |dx| >= 1.25 x |dy|; an upward lift starts when dy <= -48 and |dy| >= 1.25 x |dx|; anywhere else (a short drag, a diagonal, a drag downward) nothing happens yet.
        /// The two regions cannot both hold: each needs its axis to be 1.25 times the other.
        /// </summary>
        public static HandGesture Decide(float dx, float dy)
        {
            float absX = Mathf.Abs(dx), absY = Mathf.Abs(dy);
            if (absX >= PhoneScrollMinPx && absX >= PhoneDirectionRatio * absY) return HandGesture.Scroll;
            if (dy <= -PhoneLiftMinPx && absY >= PhoneDirectionRatio * absX) return HandGesture.Lift;
            return HandGesture.Wait;
        }

        /// <summary>A pointer delta in SCREEN pixels in canvas pixels: the canvas scale factor (the CanvasScaler's result on the root canvas) is canvas-to-screen, so the canvas distance is the screen distance divided by it. A missing or zero scale counts as 1.</summary>
        public static Vector2 ToCanvasPixels(Vector2 screenDelta, float canvasScaleFactor) => screenDelta / (canvasScaleFactor > 0.0001f ? canvasScaleFactor : 1f);

        private void Evaluate(PointerEventData e)
        {
            Canvas canvas = GetComponentInParent<Canvas>(); Canvas rootCanvas = canvas != null ? canvas.rootCanvas : null;
            Vector2 canvasDelta = ToCanvasPixels(e.position - e.pressPosition, rootCanvas != null ? rootCanvas.scaleFactor : 1f);
            HandGesture gesture = Decide(canvasDelta.x, -canvasDelta.y);      // the screen's y is up: flip it to the canvas rule's y down
            if (gesture == HandGesture.Lift) { _decided = true; if (CanDrag != null && CanDrag()) { _carrying = true; OnStart?.Invoke(e); } }
            else if (gesture == HandGesture.Scroll) { _decided = true; if (Scroll != null) { _scrolling = true; Scroll.OnBeginDrag(e); } }
        }

        /// <summary>Plain rule (CR-522: the reserve is a row at the bottom and the board is above it): a drag carries the card when it is at least as vertical as it is horizontal; a sideways drag scrolls the row.</summary>
        public static bool IsCarryGesture(Vector2 delta) => Mathf.Abs(delta.y) >= Mathf.Abs(delta.x);

        public void OnBeginDrag(PointerEventData e)
        {
            _carrying = _scrolling = _decided = false;
            if (PhoneGestures) { Evaluate(e); return; }
            if (CanDrag != null && CanDrag() && IsCarryGesture(e.delta)) { _carrying = true; OnStart?.Invoke(e); return; }
            if (Scroll != null) { _scrolling = true; Scroll.OnBeginDrag(e); }
        }

        public void OnDrag(PointerEventData e)
        {
            if (PhoneGestures && !_decided) Evaluate(e);
            if (_carrying) OnMove?.Invoke(e);
            else if (_scrolling && Scroll != null) Scroll.OnDrag(e);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (_carrying) OnEnd?.Invoke(e);
            else if (_scrolling && Scroll != null) Scroll.OnEndDrag(e);
            _carrying = _scrolling = _decided = false;
        }
    }
}

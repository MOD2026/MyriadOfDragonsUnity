using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-464: where a floating number lands on the battle presentation root (canvas units, origin at the canvas centre, y up). Plain function so EditMode can test it.
    /// A UNIT number (damage or heal over a unit) stays where the caller put it, only pulled inside the safe area of the 1920x1080 canvas: it used to be lifted to y >= 70 like every other number on the root, which moved the numbers of every unit in the lower half of the board to the middle of the screen.
    /// Every other number on the root (banner, avatar, siege and spell text) keeps today's rule: never lower than 70.
    /// </summary>
    public static class FloatingNumberPlacement
    {
        public const float HudBandMinY = 70f, CanvasHalfWidth = 960f, CanvasHalfHeight = 540f, EdgeMargin = 8f;

        public static Vector2 Place(Vector2 anchored, bool unitNumber, Vector2 boxSize)
        {
            if (!unitNumber) { anchored.y = Mathf.Max(anchored.y, HudBandMinY); return anchored; }
            float maxX = Mathf.Max(0f, CanvasHalfWidth - boxSize.x * 0.5f - EdgeMargin), maxY = Mathf.Max(0f, CanvasHalfHeight - boxSize.y * 0.5f - EdgeMargin);
            return new Vector2(Mathf.Clamp(anchored.x, -maxX, maxX), Mathf.Clamp(anchored.y, -maxY, maxY));
        }
    }
}

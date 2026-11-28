namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-720 (P720): the Home map's zoom and recentre as plain public calls for the Home chrome's three round buttons (a new partial file: the pilot's own files are untouched). Zoom moves the camera distance goal
    /// by one step (the same goal the wheel and pinch move, so the existing smoothing applies); recentre frames every placed building again, as the Home opens.
    /// </summary>
    public sealed partial class EmpireWorldPilot
    {
        public const float HomeZoomStepUnits = 5f;

        /// <summary>+1 zooms in one step, -1 zooms out one step.</summary>
        public void HomeZoomStep(int direction) { ZoomBy(direction >= 0 ? HomeZoomStepUnits : -HomeZoomStepUnits); }

        /// <summary>Back to the opening view: the camera on the middle of all the buildings, at the distance that frames them all.</summary>
        public void HomeRecentre()
        {
            _velocity = UnityEngine.Vector2.zero;
            if (_hasHomeBounds)
            {
                UnityEngine.Bounds all = _homeBounds;
                Target = PilotCameraMath.ClampTarget(new UnityEngine.Vector2(all.center.x, all.center.z));
                _zoomGoal = UnityEngine.Mathf.Clamp(UnityEngine.Mathf.Max(all.size.x, all.size.z) * 0.85f + 8f, ViewMinDistance, ViewMaxDistance);
            }
            else _zoomGoal = UnityEngine.Mathf.Clamp(PilotCameraMath.DefaultDistance, ViewMinDistance, ViewMaxDistance);
            ApplyCamera();
        }
    }
}

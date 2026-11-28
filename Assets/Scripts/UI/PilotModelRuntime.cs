using System;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-3D-HOME-LIVE: where the 3D Home gets its models in a PLAYER. The GLBs are never in the project's Resources (CR-402: they would be in every build, the AAB too). The Windows play build copies them next to the exe
    /// (<c>Pilot3D</c>) and the Windows-only assembly MyriadOfDragons.Showcase loads them at runtime with glTFast, then registers <see cref="Provider"/>. With no provider (Android, the store builds, a Windows build without
    /// the folder) <see cref="Ready"/> is false and the Home stays the sprite Home, exactly as before.
    /// </summary>
    public static class PilotModelRuntime
    {
        /// <summary>Returns the loaded model templates (inactive GameObjects the pilot instantiates); null while nothing is loaded.</summary>
        public static Func<GameObject[]> Provider;

        public static GameObject[] Models() { Func<GameObject[]> p = Provider; return p != null ? p() : null; }

        /// <summary>True when runtime models exist: the 3D Home may start (on top of the EmpireHomeStyle flag).</summary>
        public static bool Ready { get { GameObject[] m = Models(); return m != null && m.Length > 0; } }
    }
}

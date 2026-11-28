using UnityEditor;
using UnityEngine;

namespace MyriadOfDragons.Editor
{
    /// <summary>Starts the beta tour in the graphical Editor Play Mode for harness-only checks.</summary>
    public static class TourDryRun
    {
        public static void Start()
        {
            Debug.Log("[TOUR] editor dry-run entering Play Mode");
            EditorApplication.isPlaying = true;
        }
    }
}

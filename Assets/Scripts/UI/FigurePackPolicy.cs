using UnityEngine;
using MyriadOfDragons.Metagame;

namespace MyriadOfDragons.UI
{
    /// <summary>FR-432: the Android figure-pack switch is deliberately off until a PAD/Addressables
    /// artifact is present. Windows and the editor continue to use the existing Resources prefabs.</summary>
    public static class FigurePackPolicy
    {
        public static bool AndroidPackRequested => Application.platform == RuntimePlatform.Android && ReleaseFlags.FigureAssetPackEnabled;
        public static string PackFileName => "myriad_figures";
    }
}

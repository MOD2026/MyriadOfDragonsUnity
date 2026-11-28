using UnityEditor;
using UnityEngine;

namespace MyriadOfDragons.BattleFigureEditor
{
    public sealed class ClipLibraryImporter : AssetPostprocessor
    {
        private const string Folder = "Assets/Resources/BattleFigureSource/clips2/";

        private void OnPreprocessModel()
        {
            if (!assetPath.Replace('\\', '/').StartsWith(Folder, System.StringComparison.OrdinalIgnoreCase)) return;
            ModelImporter importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.optimizeGameObjects = false;
            importer.importCameras = false;
            importer.importLights = false;
        }

        private void OnPreprocessAnimation()
        {
            if (!assetPath.Replace('\\', '/').StartsWith(Folder, System.StringComparison.OrdinalIgnoreCase)) return;
            ModelImporter importer = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;
            string file = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            bool loop = file.Contains("breathing_idle") || file.Contains("fighting_idle") || file.EndsWith("_idle") || file.Contains("idle_weight_shift") || file.Contains("happy_idle") || file.Contains("bored") || file.Contains("victory_idle") || file == "clip_walk" || file == "clip_run";
            for (int i = 0; i < clips.Length; i++)
            {
                clips[i].name = file;
                clips[i].loopTime = loop;
                clips[i].loopPose = loop;
                clips[i].lockRootRotation = true;
                clips[i].lockRootHeightY = true;
                clips[i].lockRootPositionXZ = true;
                clips[i].keepOriginalOrientation = true;
                clips[i].keepOriginalPositionY = true;
                clips[i].keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
        }
    }
}

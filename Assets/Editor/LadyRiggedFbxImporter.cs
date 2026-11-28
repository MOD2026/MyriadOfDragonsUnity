using UnityEditor;
using UnityEngine;

namespace MyriadOfDragons.BattleFigureEditor
{
    /// <summary>FR-401: keeps the Avatar screen's Resources Lady as the original rigged Mixamo model.</summary>
    public sealed class LadyRiggedFbxImporter : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            if (!assetPath.EndsWith("Assets/Resources/Baked3D/Avatar/Lady_body_rigged.fbx", System.StringComparison.OrdinalIgnoreCase)) return;
            ModelImporter importer = (ModelImporter)assetImporter;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.importAnimation = true;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.optimizeGameObjects = false;
            importer.importCameras = false;
            importer.importLights = false;
            Debug.Log("[AVATAR3D] rigged Lady importer: scale=1 units=on humanoid optimizeGameObjects=off");
        }
    }
}

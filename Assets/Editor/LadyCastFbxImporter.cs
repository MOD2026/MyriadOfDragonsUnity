using UnityEditor;

namespace MyriadOfDragons.Editor
{
    /// <summary>FR-411: import policy for CU's owner-supplied Lady_cast.fbx.</summary>
    public sealed class LadyCastFbxImporter : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            if (!assetPath.EndsWith("/Lady_cast.fbx", System.StringComparison.OrdinalIgnoreCase)) return;
            ModelImporter model = (ModelImporter)assetImporter;
            model.globalScale = 1f;
            model.useFileScale = true;
            model.importAnimation = true;
            model.animationType = ModelImporterAnimationType.Human;
            model.optimizeGameObjects = false;
            model.materialImportMode = ModelImporterMaterialImportMode.None;
        }
    }
}

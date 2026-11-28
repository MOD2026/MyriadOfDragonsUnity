using System.IO;
using UnityEditor;

namespace MyriadOfDragons.BattleFigureEditor
{
    /// <summary>CR-460: any texture dropped into Resources/Baked3D/Textures gets the compressed Android settings of <see cref="Baked3DBuilder"/> on import (so a hand-added or re-extracted PNG can never be stored uncompressed). Only that folder is touched.</summary>
    public sealed class Baked3DTexturePostprocessor : AssetPostprocessor
    {
        /// <summary>CC13 2026-11-06: bumping this makes Unity reimport every Baked3D texture under the current Baked3DBuilder.PlanFor (Buildings now ASTC 8x8).</summary>
        public override uint GetVersion() { return 3; }

        private void OnPreprocessTexture()
        {
            string p = assetPath.Replace('\\', '/');
            if (p.StartsWith(Baked3DBuilder.FigureTextureFolder, System.StringComparison.OrdinalIgnoreCase)) { Baked3DBuilder.ApplyImportSettings((TextureImporter)assetImporter, Baked3DBuilder.Kind.Figure); return; }      // CR-481b
            if (!p.StartsWith(Baked3DBuilder.TextureFolder, System.StringComparison.OrdinalIgnoreCase)) return;
            Baked3DBuilder.ApplyImportSettings((TextureImporter)assetImporter, Baked3DBuilder.KindOf(Path.GetFileName(p)));
        }
    }
}

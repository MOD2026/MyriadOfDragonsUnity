using MyriadOfDragons.UI;
using UnityEditor;
using UnityEngine;

namespace MyriadOfDragons.BattleFigureEditor
{
    /// <summary>
    /// CR-449 (plan section 1): the FBX import settings of the skeletal battle figures, applied ONLY to FBX files under <see cref="BattleFigureAnim.SourceFolder"/> (Assets/BattleFigureSource/). Nothing else in the project is touched.
    /// Humanoid rig with an avatar made from the model; Optimize Game Objects on (strips the bone transforms from the hierarchy); animation compression Optimal; not readable; no root motion (the lunge is moved by code); each clip is named after its role (Idle, Attack, Hit, Death, from the
    /// file name) and only Idle loops. The Attack clip gets the "Contact" event as an importer event (time is normalized), because a clip inside an FBX is read-only.
    /// Mixamo downloads: put "undead_pirate.fbx" (the skinned model, "With Skin") and the four animation FBX files (named like Idle.fbx, Attack.fbx, Hit.fbx, Death.fbx, "Without Skin") in that folder.
    /// </summary>
    public sealed class BattleFigureImportPostprocessor : AssetPostprocessor
    {
        private const float MixamoFps = 30f;

        public static void ReimportClipLibrary()
        {
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Resources/BattleFigureSource/clips2", "Assets/Resources/BattleFigureSource/clips3", "Assets/Resources/BattleFigureSource/clips4", "Assets/Resources/BattleFigureSource/clips5", "Assets/Resources/BattleFigureSource/clips6", "Assets/Resources/BattleFigureSource/clips7", "Assets/Resources/BattleFigureSource/clips8", "Assets/Resources/BattleFigureSource/clips9" });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) continue;
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = true;
                importer.optimizeGameObjects = false;
                importer.SaveAndReimport();
            }
            AssetDatabase.Refresh();
        }

        /// <summary>CR-529: bump when the import settings change (the idle loop point), so Unity reimports the figure FBX files on the next editor start without anyone running a command.</summary>
        public override uint GetVersion() => 12;

        private void OnPreprocessModel()
        {
            string normalized = assetPath.Replace('\\', '/');
            bool clipEight = normalized.StartsWith("Assets/Resources/BattleFigureSource/clips8/", System.StringComparison.OrdinalIgnoreCase);
            bool clipNine = normalized.StartsWith("Assets/Resources/BattleFigureSource/clips9/", System.StringComparison.OrdinalIgnoreCase);
            bool clipLibrary = normalized.StartsWith("Assets/Resources/BattleFigureSource/clips2/", System.StringComparison.OrdinalIgnoreCase) || normalized.StartsWith("Assets/Resources/BattleFigureSource/clips3/", System.StringComparison.OrdinalIgnoreCase) || normalized.StartsWith("Assets/Resources/BattleFigureSource/clips4/", System.StringComparison.OrdinalIgnoreCase) || normalized.StartsWith("Assets/Resources/BattleFigureSource/clips5/", System.StringComparison.OrdinalIgnoreCase) || normalized.StartsWith("Assets/Resources/BattleFigureSource/clips6/", System.StringComparison.OrdinalIgnoreCase) || normalized.StartsWith("Assets/Resources/BattleFigureSource/clips7/", System.StringComparison.OrdinalIgnoreCase) || normalized.StartsWith("Assets/Resources/BattleFigureSource/clips8/", System.StringComparison.OrdinalIgnoreCase) || clipNine;
            if (!BattleFigureAnim.IsFigureSourcePath(assetPath) && !clipLibrary) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.optimizeGameObjects = false;      // CR-453 pilot: keep the hand bones in the hierarchy (the weapon socket needs them); 33 bones is cheap. Re-enable with exposed hand paths once the pilot is judged.
            importer.animationCompression = ModelImporterAnimationCompression.Optimal;
            importer.isReadable = false;
            importer.importAnimation = true;
            importer.importCameras = false; importer.importLights = false;
            importer.meshCompression = ModelImporterMeshCompression.Medium;
            if (clipLibrary)
            {
                ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
                if (clips == null || clips.Length == 0) return;
                string file = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
                bool loop = !clipEight && (file.Contains("idle") || file.Contains("walk") || file.Contains("run") || file.StartsWith("clip_crouch_") || file.StartsWith("clip_standing_") || file.StartsWith("clip_wheelbarrow_"));
                for (int i = 0; i < clips.Length; i++)
                {
                    clips[i].name = file;
                    clips[i].loopTime = loop;
                    clips[i].loopPose = loop;
                    clips[i].lockRootRotation = true; clips[i].lockRootHeightY = true; clips[i].lockRootPositionXZ = true;
                    clips[i].keepOriginalOrientation = true; clips[i].keepOriginalPositionY = true; clips[i].keepOriginalPositionXZ = true;
                }
                importer.clipAnimations = clips;
            }
        }

        private void OnPreprocessAnimation()
        {
            string normalized = assetPath.Replace('\\', '/');
            bool clipEight = normalized.StartsWith("Assets/Resources/BattleFigureSource/clips8/", System.StringComparison.OrdinalIgnoreCase);
            bool clipNine = normalized.StartsWith("Assets/Resources/BattleFigureSource/clips9/", System.StringComparison.OrdinalIgnoreCase);
            bool clipLibrary = normalized.StartsWith("Assets/Resources/BattleFigureSource/clips2/", System.StringComparison.OrdinalIgnoreCase) || normalized.StartsWith("Assets/Resources/BattleFigureSource/clips3/", System.StringComparison.OrdinalIgnoreCase) || normalized.StartsWith("Assets/Resources/BattleFigureSource/clips4/", System.StringComparison.OrdinalIgnoreCase) || normalized.StartsWith("Assets/Resources/BattleFigureSource/clips5/", System.StringComparison.OrdinalIgnoreCase) || normalized.StartsWith("Assets/Resources/BattleFigureSource/clips6/", System.StringComparison.OrdinalIgnoreCase) || normalized.StartsWith("Assets/Resources/BattleFigureSource/clips7/", System.StringComparison.OrdinalIgnoreCase) || normalized.StartsWith("Assets/Resources/BattleFigureSource/clips8/", System.StringComparison.OrdinalIgnoreCase) || clipNine;
            if (!BattleFigureAnim.IsFigureSourcePath(assetPath) && !clipLibrary) return;
            var importer = (ModelImporter)assetImporter;
            if (clipLibrary)
            {
                ModelImporterClipAnimation[] libraryClips = importer.defaultClipAnimations;
                if (libraryClips == null || libraryClips.Length == 0) return;
                string file = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
                bool loop = !clipEight && (file.Contains("idle") || file.Contains("walk") || file.Contains("run") || file.StartsWith("clip_crouch_") || file.StartsWith("clip_standing_") || file.StartsWith("clip_wheelbarrow_"));
                for (int i = 0; i < libraryClips.Length; i++)
                {
                    libraryClips[i].name = file;
                    libraryClips[i].loopTime = loop;
                    libraryClips[i].loopPose = loop;
                    libraryClips[i].lockRootRotation = true; libraryClips[i].lockRootHeightY = true; libraryClips[i].lockRootPositionXZ = true;
                    libraryClips[i].keepOriginalOrientation = true; libraryClips[i].keepOriginalPositionY = true; libraryClips[i].keepOriginalPositionXZ = true;
                }
                importer.clipAnimations = libraryClips;
                return;
            }
            string role = BattleFigureAnim.RoleOf(assetPath);
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;
            for (int i = 0; i < clips.Length; i++)
            {
                if (role != null) clips[i].name = i == 0 ? role : role + "_" + i;      // Mixamo names every clip "mixamo.com": name it after its role
                clips[i].loopTime = BattleFigureAnim.LoopsFor(role);
                clips[i].loopPose = clips[i].loopTime;
                clips[i].lockRootRotation = true; clips[i].lockRootHeightY = true; clips[i].lockRootPositionXZ = true;      // no root motion
                clips[i].keepOriginalOrientation = true; clips[i].keepOriginalPositionY = true; clips[i].keepOriginalPositionXZ = true;
                if (role == BattleFigureAnim.StateIdle && i == 0 && BattleMotion.Data.figure.idleRangeEnd > 0f)
                {
                    // CR-529: Mixamo's Breathing Idle is 9.9 s; the loop point (found by BattleFigureLoopFinder, stored in battle_motion.json) keeps a 3-4 s loop
                    float idleFps = BattleMotion.Data.figure.fps > 0f ? BattleMotion.Data.figure.fps : MixamoFps;
                    clips[i].firstFrame = 0f; clips[i].lastFrame = Mathf.Min(clips[i].lastFrame, BattleFigureAnim.FrameAt(BattleMotion.Data.figure.idleRangeEnd, idleFps));
                }
                if (role == BattleFigureAnim.StateAttack && i == 0)
                {
                    // CR-450 / CR-524: the Mixamo attack is 2.40 s with the contact at 0.93 s: trim it to the measured range (frames 17-47, 0.55-1.55 s) and put the Contact event at the source contact second inside the TRIMMED clip; the controller plays it at 1.5x, so the contact lands (0.93 - 0.55) / 1.5 = 0.25 s after the clip starts
                    BattleMotionData.Figure ft = BattleMotion.Data.figure;
                    float fps = ft.fps > 0f ? ft.fps : MixamoFps;
                    BattleMotionData.FigureClips own = BattleMotion.Data.FigureClipsFor(BattleFigureAnim.CardOfClipFolder(assetPath));      // CR-540: a per-figure clip file uses its own trim; shared files (no sub-folder) are untouched
                    float rStart = own != null && own.attackRangeStart > 0f ? own.attackRangeStart : ft.attackRangeStart, rEnd = own != null && own.attackRangeEnd > 0f ? own.attackRangeEnd : ft.attackRangeEnd;
                    clips[i].firstFrame = BattleFigureAnim.FrameAt(rStart, fps); clips[i].lastFrame = BattleFigureAnim.FrameAt(rEnd, fps);
                    clips[i].events = new[] { new AnimationEvent { functionName = BattleFigureAnim.ContactEventName, time = BattleFigureAnim.TrimmedContactNormalized(own != null && own.attackContactSource > 0f ? own.attackContactSource : ft.attackContactSource, Mathf.RoundToInt(clips[i].firstFrame), Mathf.RoundToInt(clips[i].lastFrame), fps) } };
                }
            }
            importer.clipAnimations = clips;
        }
    }
}

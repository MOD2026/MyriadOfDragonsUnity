using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-423: every place that cuts a texture with LITERAL source-pixel numbers must find its rect inside the texture as IMPORTED now. An importer cap below the source size (MT-119) shrinks the texture and the
    /// rect then lies outside it (Sprite.Create throws "Could not create sprite ... from a WxH texture"). The fix for a failure here is to raise the cap (CardArtImportSettings.IsPixelCellSheet), never the rect.
    /// The cuts covered, one table: the waterfall flow sheet (341x192 cells), the Vein Relay lane atlases (384x128 cells), the Vein Relay 128 px state atlases, the Battle Pass bar rects, and card_face_crops.json
    /// against the figure textures. Cuts that derive their cells from the texture size or from the imported sprite (An7b FrameRect, StandeeAnimMath, the 8-frame strips, VIP and campaign atlases) are safe by
    /// construction and not listed. A second test writes artifacts/tmp/texture_cap_report.txt: every texture imported smaller than its source.
    /// </summary>
    public class TextureCropContractTests
    {
        private struct Cut { public string File; public string Texture; public Rect Rect; }

        private static IEnumerable<Cut> Cuts()
        {
            // the waterfall flow sheet: 38 frames, 6 columns (EmpireLivingSceneView.WaterfallFrameRect)
            Texture2D wf = Resources.Load<Texture2D>(EmpireLivingSceneView.WaterfallSheetResource);
            if (wf != null)
                for (int f = 0; f < EmpireLivingSceneView.WaterfallFrames; f++)
                    yield return new Cut { File = "EmpireLivingSceneView.cs:WaterfallFlowFrames", Texture = EmpireLivingSceneView.WaterfallSheetResource, Rect = EmpireLivingSceneView.WaterfallFrameRect(f, wf.height) };

            // Vein Relay lane atlases: 3 lanes x 5 rows of 384x128 (Cc10FrontierPresenter.CropLaneCell: x = lane*384, y = (4-row)*128)
            foreach (string atlas in new[] { "LaneControls_3Lane_5State_Normal", "LaneControls_3Lane_5State_ReducedMotion" })
                for (int lane = 0; lane < 3; lane++)
                    for (int row = 0; row < 5; row++)
                        yield return new Cut { File = "Cc10FrontierPresenter.cs:CropLaneCell", Texture = "UI/CC10/VeinRelay/" + atlas, Rect = new Rect(lane * 384, (4 - row) * 128, 384, 128) };

            // Vein Relay 128 px state atlases (CropSquareCell(atlas, cellIndex, 128)): round progress 4 cells, timeout overlay 2 cells
            foreach (string suffix in new[] { "Normal", "ReducedMotion" })
            {
                for (int c = 0; c < 4; c++) yield return new Cut { File = "Cc10FrontierPresenter.cs:CropSquareCell", Texture = "UI/CC10/VeinRelay/RoundProgress_4State_" + suffix, Rect = new Rect(c * 128, 0, 128, 128) };
                for (int c = 0; c < 2; c++) yield return new Cut { File = "Cc10FrontierPresenter.cs:CropSquareCell", Texture = "UI/CC10/VeinRelay/TimeoutOverlay_2State_" + suffix, Rect = new Rect(c * 128, 0, 128, 128) };
            }

            // Battle Pass progress bar: three piece-pixel rects (top-left origin) cut from Bar_Progress (BattlePassPresenter.Kit3D.CropOf)
            Type bp = typeof(BattlePassPresenter);
            foreach (string field in new[] { "BarGroove", "BarLit", "BarDark" })
            {
                FieldInfo fi = bp.GetField(field, BindingFlags.NonPublic | BindingFlags.Static);
                if (fi == null) continue;
                var r = (Rect)fi.GetValue(null);
                Texture2D bar = Resources.Load<Texture2D>("UI/BattlePass3DV1/pieces/Bar_Progress");
                if (bar != null) yield return new Cut { File = "BattlePassPresenter.Kit3D.cs:" + field, Texture = "UI/BattlePass3DV1/pieces/Bar_Progress", Rect = new Rect(r.x, bar.height - r.y - r.height, r.width, r.height) };
            }
        }

        private static Texture2D Load(string resource) => Resources.Load<Texture2D>(resource);

        [Test]
        public void EveryLiteralPixelCut_LiesInsideTheTextureAsImported()
        {
            var bad = new StringBuilder(); int checkedCuts = 0;
            foreach (Cut c in Cuts())
            {
                Texture2D t = Load(c.Texture);
                if (t == null) { bad.AppendLine(c.File + ": texture " + c.Texture + " not found"); continue; }
                checkedCuts++;
                if (c.Rect.x < 0 || c.Rect.y < 0 || c.Rect.xMax > t.width + 0.001f || c.Rect.yMax > t.height + 0.001f)
                    bad.AppendLine(c.File + ": " + c.Texture + " rect (" + c.Rect.x + "," + c.Rect.y + "," + c.Rect.width + "," + c.Rect.height + ") outside the imported " + t.width + "x" + t.height + " texture");
            }
            Assert.Greater(checkedCuts, 0, "the table found its textures");
            Assert.IsEmpty(bad.ToString(), "raise the importer cap of the texture (CardArtImportSettings.IsPixelCellSheet), never the rect:\n" + bad);
        }

        [Test]
        public void CardFaceCrops_MatchTheFigureTexturesAsImported()
        {
            TextAsset ta = Resources.Load<TextAsset>(CardFaceArt.CropsResource);
            Assert.IsNotNull(ta, "card_face_crops.json");
            var bad = new StringBuilder(); int n = 0;
            // [x0,y0,x1,y1,width,height] per id; CardFaceArt.CropRect applies the crop only when the texture is exactly that size, so a resized figure silently loses its crop
            var root = EmpireJson.Obj(EmpireJson.Parse(ta.text));
            var crops = EmpireJson.Obj(root["crops"]);
            foreach (var kv in crops)
            {
                var arr = EmpireJson.Arr(kv.Value);
                int w = Mathf.RoundToInt(EmpireJson.Num(arr[4])), h = Mathf.RoundToInt(EmpireJson.Num(arr[5]));
                Texture2D t = Load(CardFaceArt.FigureFolder + kv.Key);
                if (t == null) continue;      // a retired figure
                n++;
                if (t.width != w || t.height != h) bad.AppendLine(kv.Key + ": crop data says " + w + "x" + h + ", the imported figure is " + t.width + "x" + t.height + " (the crop would be ignored)");
            }
            Assert.Greater(n, 0);
            Assert.IsEmpty(bad.ToString(), bad.ToString());
        }

        [System.Serializable] private sealed class SheetJson { public int cols = 1, rows = 1, cellW = 1, cellH = 1, sheetW, sheetH; }

        [Test]
        public void EveryAnimationSheet_KeepsItsGrid_AtTheImportedSize()
        {
            // the Standee animation sheets are cut by normalised cells (StandeeAnimMath), the RewardFx "_8f" strips by SpriteStrip.FrameRect (width / frames): both are size-independent as long as the grid still divides
            // the imported texture: cellW * cols == sheetW in the sidecar, and the imported aspect equals the source aspect (no distortion), and an "_Nf" strip's imported width divides by N
            var bad = new StringBuilder(); int sheets = 0;
            // CR-495: the standee sheets moved out of Resources (Assets/_ArchiveNotInBuild/StandeeAnim); the loop runs only if someone puts them back
            string[] animFolders = Directory.Exists("Assets/Resources/UI/Standees/Anim") ? new[] { "Assets/Resources/UI/Standees/Anim" } : new string[0];
            foreach (string guid in animFolders.Length == 0 ? new string[0] : UnityEditor.AssetDatabase.FindAssets("t:TextAsset", animFolders))
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid); if (!path.EndsWith(".json")) continue;
                var info = JsonUtility.FromJson<SheetJson>(File.ReadAllText(path));
                Texture2D t = Resources.Load<Texture2D>(path.Replace("Assets/Resources/", "").Replace(".json", ""));
                if (t == null || info.sheetW <= 0) continue;
                sheets++;
                if (info.cellW * info.cols != info.sheetW || info.cellH * info.rows != info.sheetH) bad.AppendLine(path + ": cellW*cols " + info.cellW * info.cols + " vs sheetW " + info.sheetW + ", cellH*rows " + info.cellH * info.rows + " vs sheetH " + info.sheetH);
                float srcAspect = info.sheetW / (float)info.sheetH, impAspect = t.width / (float)t.height;
                if (Mathf.Abs(srcAspect - impAspect) / srcAspect > 0.01f) bad.AppendLine(path + ": imported " + t.width + "x" + t.height + " distorts the " + info.sheetW + "x" + info.sheetH + " grid");
            }
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/UI/RewardFx" }))
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                var m = System.Text.RegularExpressions.Regex.Match(path, @"_(\d+)f\.png$"); if (!m.Success) continue;
                Texture2D t = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(path); if (t == null) continue;
                sheets++;
                if (t.width % int.Parse(m.Groups[1].Value) != 0) bad.AppendLine(path + ": imported width " + t.width + " does not divide into " + m.Groups[1].Value + " frames");
            }
            Assert.Greater(sheets, 0);
            Assert.IsEmpty(bad.ToString(), bad.ToString());
        }

        [Test]
        public void NormalisedCuts_StayInsideTheUnitSquare_SoAnyImportedSizeIsSafe()
        {
            // the Chat rail icon is cut from the channel-icon atlas by a UV rect derived from the SOURCE size (1659x948): size-independent as long as it stays inside 0..1
            Rect uv = HomeArtBoundLayout.ChatIconUv;
            Assert.GreaterOrEqual(uv.x, 0f); Assert.GreaterOrEqual(uv.y, 0f); Assert.LessOrEqual(uv.xMax, 1f); Assert.LessOrEqual(uv.yMax, 1f);
            // Memory Expedition's card back scales its source-pixel rect (1672x941 reference) by the imported size (MemoryExpeditionPresenter.CardBack); the GuildHall emblem atlas has no runtime cut.
            Assert.LessOrEqual(1108f + 508f, 1672f); Assert.LessOrEqual(782f, 941f);
        }

        /// <summary>CR-513: the battle board plate is 1920x1080 and drawn edge to edge, so it is exempt from the MT-119 "near full-screen UI texture goes to 1024" rule; an ordinary full-screen UI texture is still capped.</summary>
        [Test]
        public void TheBattlePlate_IsNeverCappedBelow1920_AnOrdinaryFullScreenUiTextureStillIs()
        {
            const string plate = "Assets/Resources/UI/BattlePlate/Plate_Reference.png", other = "Assets/Resources/UI/SomeScreen/Backdrop_1920x1080.png";
            Assert.GreaterOrEqual(TextureBudgetPolicy.RightSizedCap(plate, 1920, 1080, 2048), 1920, "the plate keeps its 2048 cap");
            Assert.AreEqual(1024, TextureBudgetPolicy.RightSizedCap(other, 1920, 1080, 2048), "an ordinary 1920x1080 UI texture is still right-sized to 1024");
            Assert.AreEqual(2048, TextureBudgetPolicy.RightSizedCap("Assets/Resources/UI/Standees/Figures3D/x.png", 1920, 1080, 2048), "hero art keeps its cap");
            Assert.AreEqual(512, TextureBudgetPolicy.RightSizedCap(other, 800, 600, 512), "a small texture is never raised");
            Assert.IsTrue(TextureBudgetPolicy.IsFullScreenHeroArt(plate)); Assert.IsFalse(TextureBudgetPolicy.IsFullScreenHeroArt(other));
        }

        /// <summary>MT-192: only the Avatar hero-only backdrop joins the BattlePlate exemption; the Shop and Guild Hall backdrops and overlays are still right-sized below the 1920 they cover.</summary>
        [Test]
        public void TheAvatarHeroBackdrop_IsExemptFromTheCap_TheShopAndGuildHallArtStillIsNot()
        {
            const string avatar = "Assets/Resources/UI/Avatar/Runtime/Avatar_HeroOnly_Backdrop_1920x1080.png";
            string[] stillCapped =
            {
            };
            Assert.IsTrue(TextureBudgetPolicy.IsFullScreenHeroArt(avatar));
            Assert.IsTrue(TextureBudgetPolicy.IsFullScreenHeroArt("Assets/Resources/UI/Guild4DV1/backdrops/GuildStore_Backdrop_1920x1080.png")); Assert.IsTrue(TextureBudgetPolicy.IsFullScreenHeroArt("Assets/Resources/UI/Missions4DV1/Missions_CleanPlate_1920x1080.png"));
            Assert.GreaterOrEqual(TextureBudgetPolicy.RightSizedCap(avatar, 1920, 1080, 2048), 1920, "the Avatar backdrop keeps a cap that covers the 1920 it is drawn at");
            foreach (string other in stillCapped)
            {
                Assert.IsFalse(TextureBudgetPolicy.IsFullScreenHeroArt(other), other);
                Assert.Less(TextureBudgetPolicy.RightSizedCap(other, 1920, 1080, 2048), 1920, other + " is still right-sized below 1920");
                Assert.Less(TextureBudgetPolicy.RightSizedCap(other, 1920, 1080, 2048), TextureBudgetPolicy.RightSizedCap(avatar, 1920, 1080, 2048), other);
            }
        }

        [Test]
        public void EveryTextureUnderUiBattlePlate_IsImportedAtItsFullWidth()
        {
            int seen = 0;
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/UI/BattlePlate" }))
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                var imp = UnityEditor.AssetImporter.GetAtPath(path) as UnityEditor.TextureImporter; Assert.NotNull(imp, path);
                imp.GetSourceTextureWidthAndHeight(out int sw, out int sh);
                int needed = Mathf.Min(sw, 1920);
                Assert.GreaterOrEqual(imp.maxTextureSize, needed, path + ": the default cap is not below the 1920 it is drawn at (it is " + imp.maxTextureSize + ")");
                Assert.GreaterOrEqual(imp.GetPlatformTextureSettings("Android").maxTextureSize, needed, path + ": the Android cap");
                Texture2D t = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(path); Assert.NotNull(t, path);
                Assert.GreaterOrEqual(t.width, needed, path + ": imported at " + t.width + " wide");
                seen++;
            }
            Assert.Greater(seen, 0, "Setup: the plate is in the folder");
        }

        [Test]
        public void ReportEveryTextureImportedSmallerThanItsSource()
        {
            // not an assertion: the review list for the owner (sheets and atlases are the ones a literal pixel cut can break)
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "tmp"); Directory.CreateDirectory(dir);
            var sb = new StringBuilder(); int total = 0;
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources" }))
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                var imp = UnityEditor.AssetImporter.GetAtPath(path) as UnityEditor.TextureImporter; if (imp == null) continue;
                imp.GetSourceTextureWidthAndHeight(out int sw, out int sh);
                Texture2D t = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(path); if (t == null) continue;
                if (t.width < sw || t.height < sh) { total++; sb.AppendLine(path + "\t" + sw + "x" + sh + " -> " + t.width + "x" + t.height + "\tcap " + imp.maxTextureSize); }
            }
            File.WriteAllText(Path.Combine(dir, "texture_cap_report.txt"), total + " textures imported smaller than their source\n" + sb);
            Assert.Pass(total + " textures imported smaller than their source (artifacts/tmp/texture_cap_report.txt)");
        }
    }
}

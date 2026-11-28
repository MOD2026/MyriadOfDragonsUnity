using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-487: the plain rules that turn the 2D walker simulation into 3D billboards on the Home ground: how many per tier, where a scene px stands in the world, which sprite row and frame, the bob. No scene objects, so EditMode checks them.</summary>
    public static class HomeWalkerRules
    {
        public const float GroundLift = 0.03f;      // the painted ground floats at this height; feet stand on it
        public const float DefaultWorldHeight = 0.5f;      // about 1/80 of the visible screen height at the default camera distance (46 m of ground per screen / 80 = 0.58 m)

        /// <summary>Walkers on the Home: the configured maximum on High, the Mid cap on Mid, none on Low (the 3D Home does not run there); none at all under Reduced Motion is NOT applied: they stand still instead.</summary>
        public static int CountFor(EmpireAmbientData cfg, DeviceTier tier)
        {
            if (tier == DeviceTier.Low || cfg == null) return 0;
            cfg.NpcWindow(tier, out int min, out int max);
            return Mathf.Max(0, max);
        }

        public static Vector3 ToWorld(Vector2 scenePx) => EmpireWorld3DMapping.ScenePxToWorld(scenePx, GroundLift);

        /// <summary>The sprite row of a sheet for a heading: 4-row sheets use the heading row, a 1-row sheet is mirrored for a leftward heading instead (flip = true).</summary>
        public static int RowFor(Vector2 heading, int rows, out bool flip)
        {
            flip = rows < 4 && EmpireWalkerSim.MirrorSingleRow(heading);
            return rows >= 4 ? Mathf.Min(EmpireWalkerSim.DirectionRow(heading), rows - 1) : 0;
        }

        /// <summary>The frame of a looping sheet: the animation clock times the sheet's fps, wrapped; always frame 0 when still.</summary>
        public static int FrameOf(float animTime, float fps, int frames, bool still)
        {
            if (still || frames <= 1) return 0;
            return Mathf.Abs((int)(animTime * fps)) % frames;
        }

        /// <summary>A small hop while walking (two steps per walk cycle); none when working, standing or still.</summary>
        public static float BobMetres(float animTime, float fps, bool walking, bool still, float worldHeight)
            => still || !walking ? 0f : Mathf.Abs(Mathf.Sin(animTime * fps * Mathf.PI / 4f)) * worldHeight * 0.06f;

        /// <summary>The billboard's scale so the figure of a sheet cell reads <paramref name="worldHeight"/> metres tall (the figure fills about 75 percent of the cell height).</summary>
        public static float QuadHeight(float worldHeight) => worldHeight / 0.75f;
    }
}

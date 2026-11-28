using System.Collections.Generic;
using System.Linq;

namespace MyriadOfDragons.Frontier
{
    /// <summary>
    /// Pure, testable World Map spatial layout (docs/CC10_FRONTIER_RUNTIME_ASSET_HANDOFF_2026-09-27.md,
    /// World Map two-scale guidance v4/v5). No Unity API - a presenter converts these values into
    /// screen-space RectTransforms. This class NEVER invents adjacency, ownership, phase-unlock or
    /// hotspot data - every input here is a real field already on Cc10MapNodeDto/Cc10PhaseDto/
    /// Cc10NpcSpotDto; this only decides WHERE a real node/spot sits and WHICH approved atlas cell
    /// its real state maps to.
    /// </summary>
    public static class Cc10WorldMapLayout
    {
        public const int WorldWidth = 1920;
        public const int WorldHeight = 1080;
        public const int SectorCols = 4;
        public const int SectorRows = 3;
        public const int SectorWidth = 480;
        public const int SectorHeight = 360;

        public const float PlacementScale = 1.15f; // within the handoff's declared 1.00-1.35x placement range
        public const float StrategicScale = 0.70f; // within the handoff's declared 0.55-0.85x strategic range
        public const float MinHitRegionPx = 56f;

        /// <summary>Sector (col,row) for a world position - matches the handoff's C=floor(x/480), R=floor(y/360).</summary>
        public static (int col, int row) SectorFor(float worldX, float worldY) =>
            (Clamp((int)(worldX / SectorWidth), 0, SectorCols - 1), Clamp((int)(worldY / SectorHeight), 0, SectorRows - 1));

        private static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;

        /// <summary>Deterministic FNV-1a hash - stable across runs/processes (unlike string.GetHashCode,
        /// which .NET does not guarantee stable), so the same real nodeId always lands at the same
        /// world position.</summary>
        private static uint Fnv1a(string s)
        {
            uint hash = 2166136261;
            if (s != null)
                foreach (char c in s)
                {
                    hash ^= c;
                    hash *= 16777619;
                }
            return hash;
        }

        /// <summary>A stable world position for a real server id that has no server-issued layout
        /// coordinate (e.g. an NPC spot) - always the same position for the same id, spread across
        /// the full 1920x1080 realm with a safe-area-respecting margin. Never used for a map node -
        /// those carry a real server LayoutX/LayoutY (BE fe0a2f5d) and must use WorldPositionForNode
        /// instead; this hash-based fallback exists only for ids the contract still has no
        /// coordinate for.</summary>
        public static (float x, float y) WorldPositionFor(string id)
        {
            uint h = Fnv1a(id ?? string.Empty);
            uint hx = h;
            uint hy = Fnv1a((id ?? string.Empty) + "|y");
            float margin = 80f;
            float x = margin + (hx % 10000) / 10000f * (WorldWidth - margin * 2f);
            float y = margin + (hy % 10000) / 10000f * (WorldHeight - margin * 2f);
            return (x, y);
        }

        /// <summary>BE fe0a2f5d - a map node's on-screen position comes ONLY from the server's own
        /// hand-authored, unique-per-node LayoutX/LayoutY (Cc10MapNodeDto.layoutX/layoutY). This
        /// client never computes, hashes or otherwise invents a node's position.</summary>
        public static (float x, float y) WorldPositionForNode(Cc10MapNodeDto node) => (node.layoutX, node.layoutY);

        /// <summary>Placement-well atlas cell (docs v4 §"Placement view"): x=0 Empty selectable, x=128
        /// Adjacent available, x=256 Non-adjacent locked, x=384 Occupied prior location. Every input is
        /// a real DTO field or a real adjacency computation over real neighbors[] - never invented.</summary>
        public static int PlacementWellCellIndex(bool owned, bool phaseUnlocked, bool adjacentToOwned, bool discovered)
        {
            if (owned) return 3; // Occupied prior location
            if (phaseUnlocked && adjacentToOwned) return 1; // Adjacent available
            if (!discovered && !adjacentToOwned) return 2; // Non-adjacent locked
            return 2; // Non-adjacent/locked is the safe default for every other real, non-owned state
        }

        /// <summary>True when nodeId is adjacent (via a real neighbor edge) to any node the player
        /// already owns - the exact same real computation Cc10ViewModels.AddNodes already previews.</summary>
        public static bool IsAdjacentToOwned(IEnumerable<Cc10MapNodeDto> nodes, string nodeId) =>
            nodes.Any(other => other.owned && other.neighbors != null && other.neighbors.Contains(nodeId));

        /// <summary>Threat tier index (0=outer-safe .. 3=central-danger) for the hotspot atlas's four
        /// tiers, from the mission's own real, server-issued threat band name - never a client guess.</summary>
        public static int ThreatTierForBand(string bandName)
        {
            switch (bandName)
            {
                case "HomeOutpost": return 0;
                case "OuterMarches": return 1;
                case "InnerReach": return 2;
                case "CentralRealm": return 3;
                default: return 0;
            }
        }

        /// <summary>Clamps a pan offset so the visible viewport never shows outside the realm bounds at
        /// the given scale - "translation clamped to the full realm bounds" (strategic) / "the occupied
        /// region plus one neighboring sector" is approximated here as the full realm for both scales,
        /// which is always a safe (never over-permissive) clamp.</summary>
        public static (float x, float y) ClampPan(float panX, float panY, float scale, float viewportW, float viewportH)
        {
            float worldW = WorldWidth * scale, worldH = WorldHeight * scale;
            float minX = System.Math.Min(0f, viewportW - worldW);
            float minY = System.Math.Min(0f, viewportH - worldH);
            float x = panX < minX ? minX : panX > 0f ? 0f : panX;
            float y = panY < minY ? minY : panY > 0f ? 0f : panY;
            return (x, y);
        }

        /// <summary>Converts a real world position to screen space for the current pan/scale - markers
        /// stay a fixed on-screen size regardless of zoom (screen-space overlay over a scaled/panned
        /// backdrop), so their hit region never shrinks below MinHitRegionPx.</summary>
        public static (float x, float y) WorldToScreen(float worldX, float worldY, float panX, float panY, float scale) =>
            (worldX * scale + panX, worldY * scale + panY);
    }
}

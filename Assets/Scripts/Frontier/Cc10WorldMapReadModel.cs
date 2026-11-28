using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MyriadOfDragons.Frontier
{
    public enum Cc10NodeFog { Owned, Discovered, Reachable, Fogged }

    /// <summary>
    /// CR-144 / CR-147 (d): the read-only projections the World Map shows beside the approved map: the fog state of each node, the node list and the minimap. HONEST by construction: every value comes from a server field of
    /// <see cref="Cc10MapNodeDto"/> (owned, discovered, available) or from the node's server layout; nothing is computed, guessed or defaulted, and nothing here can change a node.
    /// </summary>
    public static class Cc10WorldMapReadModel
    {
        /// <summary>Owned, else discovered, else reachable (the server says it is available), else fogged (not seen, not reachable).</summary>
        public static Cc10NodeFog FogOf(Cc10MapNodeDto n) => n == null ? Cc10NodeFog.Fogged : n.owned ? Cc10NodeFog.Owned : n.discovered ? Cc10NodeFog.Discovered : n.available ? Cc10NodeFog.Reachable : Cc10NodeFog.Fogged;

        public static string FogLabel(Cc10NodeFog f)
        {
            switch (f)
            {
                case Cc10NodeFog.Owned: return "Owned";
                case Cc10NodeFog.Discovered: return "Discovered";
                case Cc10NodeFog.Reachable: return "Reachable";
                default: return "Unexplored";
            }
        }

        public static string TitleFor(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId)) return string.Empty;
            string[] parts = nodeId.Replace('-', '_').Split('_');
            for (int i = 0; i < parts.Length; i++) if (parts[i].Length > 0) parts[i] = char.ToUpperInvariant(parts[i][0]) + parts[i].Substring(1);
            return string.Join(" ", parts);
        }

        public readonly struct NodeListEntry
        {
            public readonly string NodeId, Title; public readonly Cc10NodeFog Fog;
            public NodeListEntry(string id, string title, Cc10NodeFog fog) { NodeId = id; Title = title; Fog = fog; }
        }

        /// <summary>Owned first, then discovered, reachable, unexplored; each group by node id (ordinal), so the list is the same for every read.</summary>
        public static List<NodeListEntry> NodeList(IEnumerable<Cc10MapNodeDto> nodes)
        {
            var list = new List<NodeListEntry>();
            if (nodes == null) return list;
            foreach (Cc10MapNodeDto n in nodes) if (n != null && !string.IsNullOrEmpty(n.nodeId)) list.Add(new NodeListEntry(n.nodeId, TitleFor(n.nodeId), FogOf(n)));
            list.Sort((a, b) => { int c = a.Fog.CompareTo(b.Fog); return c != 0 ? c : string.CompareOrdinal(a.NodeId, b.NodeId); });
            return list;
        }

        public readonly struct MinimapDot { public readonly string NodeId; public readonly Vector2 Norm; public readonly Cc10NodeFog Fog; public MinimapDot(string id, Vector2 norm, Cc10NodeFog fog) { NodeId = id; Norm = norm; Fog = fog; } }

        /// <summary>Each node at its server layout position, normalised to 0..1 of the world (top-left origin).</summary>
        public static List<MinimapDot> MinimapDots(IEnumerable<Cc10MapNodeDto> nodes)
        {
            var dots = new List<MinimapDot>();
            if (nodes == null) return dots;
            foreach (Cc10MapNodeDto n in nodes)
            {
                if (n == null) continue;
                dots.Add(new MinimapDot(n.nodeId, new Vector2(Mathf.Clamp01(n.layoutX / (float)Cc10WorldMapLayout.WorldWidth), Mathf.Clamp01(n.layoutY / (float)Cc10WorldMapLayout.WorldHeight)), FogOf(n)));
            }
            return dots;
        }

        /// <summary>The part of the world the viewport shows, normalised 0..1 (top-left origin), for the minimap's frame. Screen = world * scale + pan.</summary>
        public static Rect MinimapViewport(float panX, float panY, float scale, float viewW, float viewH)
        {
            if (scale <= 0f) return new Rect(0f, 0f, 1f, 1f);
            float x0 = Mathf.Clamp01((-panX / scale) / Cc10WorldMapLayout.WorldWidth), y0 = Mathf.Clamp01((-panY / scale) / Cc10WorldMapLayout.WorldHeight);
            float x1 = Mathf.Clamp01(((viewW - panX) / scale) / Cc10WorldMapLayout.WorldWidth), y1 = Mathf.Clamp01(((viewH - panY) / scale) / Cc10WorldMapLayout.WorldHeight);
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        /// <summary>The pan that centres a world point in the viewport (clamped to the realm), for tapping a node in the list.</summary>
        public static (float x, float y) PanToCentre(float worldX, float worldY, float scale, float viewW, float viewH) =>
            Cc10WorldMapLayout.ClampPan(viewW * 0.5f - worldX * scale, viewH * 0.5f - worldY * scale, scale, viewW, viewH);

        /// <summary>The summary line, e.g. "3 owned, 2 discovered, 1 reachable, 4 unexplored".</summary>
        public static string Summary(IEnumerable<Cc10MapNodeDto> nodes)
        {
            var c = new int[4];
            if (nodes != null) foreach (Cc10MapNodeDto n in nodes) if (n != null) c[(int)FogOf(n)]++;
            return c[0] + " owned, " + c[1] + " discovered, " + c[2] + " reachable, " + c[3] + " unexplored";
        }
    }
}

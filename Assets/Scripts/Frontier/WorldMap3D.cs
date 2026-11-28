using MyriadOfDragons.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Frontier
{
    /// <summary>CR-162 / CR-167: the WorldMap3DV1 kit (node markers, detail panel, legend and territory plates, minimap frame, node rows, fog veil) for the read-only World Map (D400).
    /// Pure drawing helpers: nothing here changes what the map does or reads.</summary>
    public static class WorldMap3D
    {
        public const string Root = "UI/WorldMap3DV1/pieces/", Fields = "UI/plate_text_fields_worldmap3dv1";

        public static Sprite Piece(string name) => EmpireSpriteLoader.Load(Root + name);

        public static Sprite GroundTile(string name = "WorldMap_Ground_Tile") => EmpireSpriteLoader.Load("UI/WorldMapGround/" + name);

        /// <summary>Marker piece for a node: selected castle, owned, locked (phase), contest battle, else available.</summary>
        public static Sprite NodePiece(Cc10MapNodeDto node, bool selected)
        {
            string p = selected ? "Node_Selected_Castle"
                : node.owned ? "Node_Owned_Claimed"
                : !node.phaseUnlocked ? "Node_Locked"
                : node.isContestDistrict ? "Node_Battle"
                : "Node_Available";
            return Piece(p);
        }

        /// <summary>Puts a kit piece on a GuildKit panel / row image (drawn simple) and removes the ring child GuildKit just added.</summary>
        public static void Skin(Image fill, string piece, bool raycast = false)
        {
            if (fill == null) return;
            Sprite sp = Piece(piece);
            if (sp == null) return;
            for (int i = fill.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(fill.transform.GetChild(i).gameObject);
            fill.sprite = sp; fill.type = Image.Type.Simple; fill.preserveAspect = false; fill.color = Color.white; fill.raycastTarget = raycast;
        }

        public static void SkinAspect(Image fill, string piece, bool raycast = false)
        {
            if (fill == null) return;
            Sprite sp = Piece(piece);
            if (sp == null) return;
            for (int i = fill.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(fill.transform.GetChild(i).gameObject);
            fill.sprite = sp; fill.type = Image.Type.Simple; fill.preserveAspect = true; fill.color = Color.white; fill.raycastTarget = raycast;
        }

        /// <summary>A measured field of a piece as a rect in the piece's own pixel frame (top-left origin, fractions from the fields file).</summary>
        public static Rect Field(string pieceName, string field, float w, float h)
        {
            PlateField f = PlateTextField.Load(pieceName, field, Fields);
            return new Rect(f.x0 * w, f.y0 * h, (f.x1 - f.x0) * w, (f.y1 - f.y0) * h);
        }
    }
}

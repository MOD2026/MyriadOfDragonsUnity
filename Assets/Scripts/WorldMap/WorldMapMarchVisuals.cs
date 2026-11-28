using UnityEngine;

namespace MyriadOfDragons.WorldMap
{
    /// <summary>
    /// CR-1042 (P1042, BS-21 changes 3 and 4): the plain rules of the march tokens and the map legend. A marching token carries a badge (the avatar portrait for the player's own march, a squad crest for an allied one), travels
    /// on a route line that stays visible from the origin to the destination (never colour alone: own = gold, allied = blue, and the badge differs in shape), and on tap shows its destination and the time left.
    /// </summary>
    public static class WorldMapMarchVisuals
    {
        /// <summary>The existing guild crest pieces (UI/GuildCrests3DV1/pieces) used as allied squad crests.</summary>
        public static readonly string[] CrestPieces = { "Crest_Crimson_Blades", "Crest_Ember_Wardens", "Crest_Golden_Concord", "Crest_Northwatch", "Crest_Seraphic_Dawn", "Crest_Veiled_Accord" };

        /// <summary>The player's own avatar portrait on the map: the same piece the Battle draws for the player.</summary>
        public const string AvatarPortraitPath = "UI/Portraits/Paladin";

        /// <summary>A deterministic crest for an allied token (the same token always gets the same crest).</summary>
        public static string CrestFor(string tokenId)
        {
            if (string.IsNullOrEmpty(tokenId)) return CrestPieces[0];
            int h = 17; foreach (char c in tokenId) h = unchecked(h * 31 + c);
            return CrestPieces[(h & 0x7fffffff) % CrestPieces.Length];
        }

        /// <summary>"avatar" for the player's own march, else the crest piece name (the [MARCHTOKEN] squad= field).</summary>
        public static string SquadLabel(bool mine, string tokenId) => mine ? "avatar" : CrestFor(tokenId);

        /// <summary>Own marches are gold, allied ones blue (the badge shape also differs: portrait vs crest).</summary>
        public static Color RouteColor(bool mine) => mine ? new Color(1f, 0.82f, 0.3f, 1f) : new Color(0.45f, 0.7f, 1f, 1f);

        /// <summary>The route stays visible behind the unit: never fainter than 0.3 (it faded to 0 over 35 percent of the route), so the whole path from origin to destination reads.</summary>
        public static float VisibleRouteAlpha(float baseAlpha) => Mathf.Max(0.3f, baseAlpha);

        /// <summary>The time left as "m:ss" (or "h:mm:ss" from an hour); 0 or less is "0:00".</summary>
        public static string FormatRemaining(long remainingMs)
        {
            long s = remainingMs <= 0 ? 0 : (remainingMs + 999) / 1000;
            long h = s / 3600, m = s % 3600 / 60, sec = s % 60;
            return h > 0 ? h + ":" + m.ToString("00") + ":" + sec.ToString("00") : (s / 60) + ":" + sec.ToString("00");
        }

        /// <summary>The route as the log prints it: "gx,gy>gx,gy".</summary>
        public static string RouteLabel(int fromGx, int fromGy, int toGx, int toGy) => fromGx + "," + fromGy + ">" + toGx + "," + toGy;

        /// <summary>The state of the layer filter bits and the March Path toggle as the [MAPFILTER] line prints it.</summary>
        public static string FilterState(int layers, bool showRoutes)
            => "explore:" + ((layers & WorldMapRealmView.LayerExplore) != 0 ? 1 : 0) + ",missions:" + ((layers & WorldMapRealmView.LayerMissions) != 0 ? 1 : 0)
               + ",cargo:" + ((layers & WorldMapRealmView.LayerCargo) != 0 ? 1 : 0) + ",base:" + ((layers & WorldMapRealmView.LayerBase) != 0 ? 1 : 0) + ",path:" + (showRoutes ? 1 : 0);

        /// <summary>One legend entry: the label key, its English text, the existing piece that is its icon and its colour (the colour is never the only cue: each entry has its own icon).</summary>
        public struct LegendEntry { public string Key, Label, Piece; public Color Colour; }

        public static readonly LegendEntry[] Legend =
        {
            new LegendEntry { Key = "worldmap.legend_base", Label = "BASE", Piece = "Marker_Base_Own", Colour = new Color(0.35f, 0.85f, 0.8f, 1f) },
            new LegendEntry { Key = "worldmap.legend_own_march", Label = "OWN MARCH", Piece = "Token_March_Spear", Colour = new Color(1f, 0.82f, 0.3f, 1f) },
            new LegendEntry { Key = "worldmap.legend_allied_march", Label = "ALLIED MARCH", Piece = "Token_March_Archer", Colour = new Color(0.45f, 0.7f, 1f, 1f) },
            new LegendEntry { Key = "worldmap.legend_hotspot", Label = "HOTSPOT", Piece = "Marker_Hotspot_Relic", Colour = new Color(1f, 0.6f, 0.25f, 1f) },
            new LegendEntry { Key = "worldmap.legend_destination", Label = "DESTINATION", Piece = "Node_Available", Colour = new Color(0.45f, 0.9f, 0.5f, 1f) },
            new LegendEntry { Key = "worldmap.legend_locked", Label = "LOCKED POINT", Piece = "Node_Locked", Colour = new Color(0.62f, 0.62f, 0.66f, 1f) },
        };
    }
}

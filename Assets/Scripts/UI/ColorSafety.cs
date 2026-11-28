using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-509 (P509): a colour-blind check that needs no engine: simulates protanopia, deuteranopia and tritanopia (Machado 2009, severity 1.0, on linear RGB) and reports the closest pair in a set of colours that
    /// carry meaning (the lane boost colours, the rarity colours). A pair closer than <see cref="MinDistance"/> must also differ by a label or a shape. <see cref="AuditLines"/> is logged once by the dev tour.
    /// </summary>
    public static class ColorSafety
    {
        public const float MinDistance = 0.25f;      // on the 0..~1.7 linear-RGB scale: under this two colours read as one for that vision type

        private static readonly float[][] Protan = { new[] { .152f, 1.053f, -.205f }, new[] { .115f, .786f, .099f }, new[] { -.004f, -.048f, 1.052f } };
        private static readonly float[][] Deutan = { new[] { .367f, .861f, -.228f }, new[] { .280f, .673f, .047f }, new[] { -.012f, .043f, .969f } };
        private static readonly float[][] Tritan = { new[] { 1.256f, -.077f, -.179f }, new[] { -.078f, .931f, .148f }, new[] { .005f, .691f, .304f } };
        public static readonly string[] Types = { "protan", "deutan", "tritan" };

        private static float Lin(float c) => c <= 0.04045f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);

        public static Vector3 Simulate(Color c, int type)
        {
            float[][] m = type == 0 ? Protan : type == 1 ? Deutan : Tritan;
            float r = Lin(c.r), g = Lin(c.g), b = Lin(c.b);
            return new Vector3(Mathf.Clamp01(m[0][0] * r + m[0][1] * g + m[0][2] * b), Mathf.Clamp01(m[1][0] * r + m[1][1] * g + m[1][2] * b), Mathf.Clamp01(m[2][0] * r + m[2][1] * g + m[2][2] * b));
        }

        public static float Distance(Color a, Color b, int type) => Vector3.Distance(Simulate(a, type), Simulate(b, type));

        /// <summary>The smallest pairwise simulated distance in the set, over the three vision types; names of the closest pair and the type in the out parameters.</summary>
        public static float MinPairDistance(IList<string> names, IList<Color> colors, out string pair, out string type)
        {
            float best = float.MaxValue; pair = string.Empty; type = string.Empty;
            for (int t = 0; t < 3; t++)
                for (int i = 0; i < colors.Count; i++)
                    for (int j = i + 1; j < colors.Count; j++)
                    {
                        float d = Distance(colors[i], colors[j], t);
                        if (d < best) { best = d; pair = names[i] + " / " + names[j]; type = Types[t]; }
                    }
            return best == float.MaxValue ? 0f : best;
        }

        public static readonly string[] LaneNames = { "Front", "Middle", "Back" };
        public static readonly Color[] LaneColors = { new Color(1f, 0.78f, 0.30f), new Color(0.40f, 0.90f, 0.50f), new Color(0.40f, 0.70f, 1f) };      // the PlayLaneBoostGlow colours
        /// <summary>CR-1427 (P1427): rarity is a COLOUR CODE on the name plate, seven steps named as the game names them ("N star"; Card.cs calls 7 star Godlike): 1 grey, 2 green, 3 blue, 4 violet, 5 gold, 6 orange, 7 pale white-gold. The palette is UX's (P1418);
        /// the audit (closest pair 0.261 under deuteranopia, above <see cref="MinDistance"/>) needed 2 lighter (#87C89E) and 4 darker (#6B4398) than UX's #46AA69 / #915ACD (UX's own pair 3 / 4 was 0.087 under deuteranopia, 2 / 3 0.090 under tritanopia).</summary>
        public static readonly string[] RarityNames = { "1 star", "2 star", "3 star", "4 star", "5 star", "6 star", "7 star" };
        public static readonly Color[] RarityColors =
        {
            new Color32(0x94, 0x99, 0xA2, 255), new Color32(0x87, 0xC8, 0x9E, 255), new Color32(0x4C, 0x8B, 0xD8, 255), new Color32(0x6B, 0x43, 0x98, 255),
            new Color32(0xEB, 0xBF, 0x39, 255), new Color32(0xDF, 0x76, 0x2B, 255), new Color32(0xFF, 0xEB, 0x96, 255),
        };

        /// <summary>The plate colour of a rarity 1-7 (clamped).</summary>
        public static Color RarityColor(int rarity) => RarityColors[Mathf.Clamp(rarity, 1, RarityColors.Length) - 1];

        /// <summary>Readable text on that plate: near-black on a light plate, white on a dark one (by the plate's luminance).</summary>
        public static Color RarityTextColor(int rarity)
        {
            Color c = RarityColor(rarity); float luma = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
            return luma > 0.5f ? new Color(0.08f, 0.06f, 0.04f, 1f) : Color.white;
        }

        public static List<string> AuditLines()
        {
            var lines = new List<string>();
            float lane = MinPairDistance(LaneNames, LaneColors, out string lp, out string lt);
            lines.Add("[COLORBLIND] lane colours closest pair " + lp + " under " + lt + " distance=" + lane.ToString("0.000") + (lane < MinDistance ? " BELOW " + MinDistance + ": needs the +ATK / +HP / +ENERGY tag or the lane name beside it" : " ok"));
            float rar = MinPairDistance(RarityNames, RarityColors, out string rp, out string rt);
            lines.Add("[COLORBLIND] rarity colours closest pair " + rp + " under " + rt + " distance=" + rar.ToString("0.000") + (rar < MinDistance ? " BELOW " + MinDistance + ": needs a word, a number or a shape beside the colour" : " ok"));
            return lines;
        }
    }
}

using System;
using MyriadOfDragons.Battle;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-485: the 3D spell orb's numbers (Resources/Config/spell_orb.json) and the plain rules around them: which category an effect belongs to, the colour of a category and a school, and the particle budget shared by every orb alive at once.</summary>
    [Serializable]
    public sealed class SpellOrbConfig
    {
        [Serializable] public sealed class Category { public string id; public string color = "FFFFFF"; public float emission = 1.5f; public string particle = "sparks"; public int count = 30; public float life = 1f, speed = 1f, size = 0.07f, angle = 30f; }
        [Serializable] public sealed class School { public string id; public string tint = "FFFFFF"; }

        public const string Resource = "Config/spell_orb";
        public float orbTurnSeconds = 10f; public int maxParticlesTotal = 120;
        public Category[] categories = new Category[0]; public School[] schools = new School[0];

        private static SpellOrbConfig _cached;
        public static SpellOrbConfig Current
        {
            get
            {
                if (_cached != null) return _cached;
                TextAsset ta = Resources.Load<TextAsset>(Resource);
                return _cached = Parse(ta != null ? ta.text : null);
            }
        }

        public static SpellOrbConfig Parse(string json)
        {
            SpellOrbConfig c = null;
            if (!string.IsNullOrEmpty(json)) { try { c = JsonUtility.FromJson<SpellOrbConfig>(json); } catch (Exception) { c = null; } }
            if (c == null || c.categories == null || c.categories.Length == 0) c = Defaults();
            c.maxParticlesTotal = Mathf.Clamp(c.maxParticlesTotal, 0, 120);      // the budget never exceeds 120 whatever the file says
            if (c.orbTurnSeconds < 1f) c.orbTurnSeconds = 10f;
            return c;
        }

        public static SpellOrbConfig Defaults()
        {
            return new SpellOrbConfig
            {
                categories = new[]
                {
                    new Category { id = "damage", color = "FF6A2A", emission = 2.2f, particle = "sparks", count = 40, life = 0.9f, speed = 1.6f, size = 0.07f, angle = 28f },
                    new Category { id = "heal", color = "5CE08A", emission = 1.6f, particle = "motes", count = 36, life = 1.8f, speed = 0.5f, size = 0.09f, angle = 70f },
                    new Category { id = "buff", color = "FFD04A", emission = 1.8f, particle = "rings", count = 24, life = 1.4f, speed = 0.6f, size = 0.16f, angle = 4f },
                    new Category { id = "control", color = "4A8CFF", emission = 1.8f, particle = "swirl", count = 36, life = 1.6f, speed = 0.8f, size = 0.08f, angle = 40f },
                    new Category { id = "utility", color = "F2F6FF", emission = 1.4f, particle = "sparkle", count = 30, life = 0.7f, speed = 0.4f, size = 0.05f, angle = 60f },
                },
                schools = new[] { new School { id = "Andras", tint = "FF9A5A" }, new School { id = "Ktini", tint = "A878FF" }, new School { id = "Pnevmas", tint = "6AE0FF" } },
            };
        }

        public static readonly string[] CategoryIds = { "damage", "heal", "buff", "control", "utility" };

        /// <summary>The category of a spell effect: damage, heal, buff, control or utility.</summary>
        public static string CategoryOf(SpellEffect effect)
        {
            switch (effect)
            {
                case SpellEffect.LaneDamage: case SpellEffect.AvatarStrike: case SpellEffect.CrossLaneDamage: case SpellEffect.AllLaneDamage: return "damage";
                case SpellEffect.LaneHeal: case SpellEffect.Cleanse: return "heal";
                case SpellEffect.LaneAttackBuff: case SpellEffect.AllLaneAttackBuff: case SpellEffect.LaneShield: return "buff";
                case SpellEffect.Vulnerability: case SpellEffect.Dispel: case SpellEffect.Silence: case SpellEffect.Reposition: return "control";
                default: return "utility";
            }
        }

        public Category Find(string id)
        {
            foreach (Category c in categories) if (c != null && c.id == id) return c;
            return categories.Length > 0 ? categories[categories.Length - 1] : new Category { id = id };
        }

        /// <summary>A six hex digit colour ("FF6A2A"); white when it cannot be read.</summary>
        public static Color Hex(string hex)
        {
            if (string.IsNullOrEmpty(hex) || hex.Length != 6) return Color.white;
            try { int v = Convert.ToInt32(hex, 16); return new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f, 1f); } catch (Exception) { return Color.white; }
        }

        /// <summary>The orb colour: the category colour pulled a little toward the school tint, so schools read apart inside one category.</summary>
        public Color ColourOf(string categoryId, SpellSchool school)
        {
            Color baseC = Hex(Find(categoryId).color), tint = Color.white;
            foreach (School s in schools) if (s != null && s.id == school.ToString()) { tint = Hex(s.tint); break; }
            return Color.Lerp(baseC, tint, 0.25f);
        }

        /// <summary>The particles one orb may use when <paramref name="activeOrbs"/> are alive: its category count, but never more than an equal share of the total budget.</summary>
        public int ParticlesPerOrb(string categoryId, int activeOrbs)
        {
            int share = maxParticlesTotal / Mathf.Max(1, activeOrbs);
            return Mathf.Max(0, Mathf.Min(Find(categoryId).count, share));
        }
    }

    /// <summary>CR-485: the faceted gem of the orb as plain data: an icosahedron with flat faces (every face has its own three vertices and one normal), so EditMode can check it without a scene.</summary>
    public static class OrbMesh
    {
        public const int Faces = 20, Vertices = 60;

        public static void Icosahedron(float radius, out Vector3[] vertices, out int[] triangles, out Vector3[] normals)
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            Vector3[] p =
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < p.Length; i++) p[i] = p[i].normalized * radius;
            int[] f =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            vertices = new Vector3[Vertices]; triangles = new int[Vertices]; normals = new Vector3[Vertices];
            for (int face = 0; face < Faces; face++)
            {
                Vector3 a = p[f[face * 3]], b = p[f[face * 3 + 1]], c = p[f[face * 3 + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                if (Vector3.Dot(n, (a + b + c)) < 0f) { Vector3 tmp = b; b = c; c = tmp; n = -n; }      // outward-facing
                int o = face * 3;
                vertices[o] = a; vertices[o + 1] = b; vertices[o + 2] = c;
                normals[o] = normals[o + 1] = normals[o + 2] = n;
                triangles[o] = o; triangles[o + 1] = o + 1; triangles[o + 2] = o + 2;
            }
        }
    }
}

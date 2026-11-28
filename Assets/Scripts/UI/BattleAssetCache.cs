using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-1032 (P1032 / P895): the Battle effect sprites (VFX strips, damage plates, slash, blood, explosion) are read from Resources ONCE per session and kept: the per-clash and per-hit paths used to ask Resources.Load for the same
    /// path on every effect. A path that does not exist is remembered too (no repeated probe). Plain dictionary, no engine state beyond the loaded sprites.
    /// </summary>
    public static class BattleAssetCache
    {
        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();

        /// <summary>How many times the loader ran (a test reads it: asking for one path twice loads once).</summary>
        public static int LoadCount { get; private set; }

        public static Sprite Sprite(string path) => Get(path, p => Resources.Load<Sprite>(p));

        /// <summary>Plain: the cache rule with a loader the caller supplies.</summary>
        public static Sprite Get(string path, System.Func<string, Sprite> load)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (Sprites.TryGetValue(path, out Sprite s)) return s;      // a destroyed sprite compares equal to null in Unity: reload it then
            s = load(path); LoadCount++;
            Sprites[path] = s;
            return s;
        }

        public static void ResetForTests() { Sprites.Clear(); LoadCount = 0; }
    }
}

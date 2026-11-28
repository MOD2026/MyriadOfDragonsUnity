using UnityEngine;

namespace MyriadOfDragons.UI
{
    public sealed class SpellCinematicConfig
    {
        public int fullMs = 5000;
        public int shortMs = 1200;
        public int bannerMs = 600;
        public int reducedMs = 400;
        public int skipFlashMs = 500;
        public int maxFullPerBattle = 1;

        public static SpellCinematicConfig Load()
        {
            TextAsset asset = Resources.Load<TextAsset>("Config/spell_cinematic");
            if (asset == null) return new SpellCinematicConfig();
            try { return JsonUtility.FromJson<SpellCinematicConfig>(asset.text) ?? new SpellCinematicConfig(); }
            catch (System.Exception) { return new SpellCinematicConfig(); }
        }

        public float FullSeconds => Mathf.Max(0f, fullMs) / 1000f;
        public float ShortSeconds => Mathf.Max(0f, shortMs) / 1000f;
        public float BannerSeconds => Mathf.Max(0f, bannerMs) / 1000f;
        public float ReducedSeconds => Mathf.Max(0f, reducedMs) / 1000f;
        public float SkipFlashSeconds => Mathf.Max(0f, skipFlashMs) / 1000f;
    }
}

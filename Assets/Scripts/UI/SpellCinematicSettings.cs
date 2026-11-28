using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>FR-437: presentation preference only; deliberately lives in PlayerPrefs, never the save profile.</summary>
    public static class SpellCinematicSettings
    {
        private const string Key = "mod.skipSpellCinematics";
        public static bool SkipSpellCinematics
        {
            get => PlayerPrefs.GetInt(Key, 0) != 0;
            set { PlayerPrefs.SetInt(Key, value ? 1 : 0); PlayerPrefs.Save(); }
        }
    }
}

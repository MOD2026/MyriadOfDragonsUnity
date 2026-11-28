using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>Terms/Privacy consent recorded by the Startup screen. Stored in PlayerPrefs only - never in the save profile - so it is
    /// independent of SaveSystem and survives a save reset. Recorded when the player continues past the Terms/Privacy line; it never gates Continue.</summary>
    public static class StartupConsent
    {
        public const string PrefKey = "mod.startup.termsConsent.v1";

        public static bool Given
        {
            get { try { return PlayerPrefs.GetInt(PrefKey, 0) == 1; } catch { return false; } }
        }

        public static void Set(bool given)
        {
            try { PlayerPrefs.SetInt(PrefKey, given ? 1 : 0); PlayerPrefs.Save(); } catch { /* prefs unavailable: the checkbox still works for this session */ }
        }

        public static void ClearForTests()
        {
            try { PlayerPrefs.DeleteKey(PrefKey); } catch { }
        }
    }
}

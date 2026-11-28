using MyriadOfDragons.Battle;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    public static class SpellLoadoutUiLibrary
    {
        public const string ResourceRoot = "UI/SpellLoadoutV1/";
        public const string ScreenShellName = "spell_loadout_shell_background_v1";
        public const string SchoolAndrasName = "spell_school_andras";
        public const string SchoolKtiniName = "spell_school_ktini";
        public const string SchoolPnevmasName = "spell_school_pnevmas";

        // UI_BETA Avatar_SpellLoadout_Revised_Assets (finished cinematic art; the reduced-motion
        // rasters are byte-identical, and this screen has no motion to strip).
        public const string RevisedResourceRoot = "UI/SpellLoadout/";
        public const string RevisedBackdropName = "SpellLoadout_World_Backdrop_Cinematic_1920x1080";
        public const string RevisedSchoolAndrasName = "SpellLoadout_School_Andras_Cinematic_RGBA_1145x1374";
        public const string RevisedSchoolKtiniName = "SpellLoadout_School_Ktini_Cinematic_RGBA_1145x1374";
        public const string RevisedSchoolPnevmasName = "SpellLoadout_School_Pnevmas_Cinematic_RGBA_1145x1374";

        public static Sprite Load(string fileNameWithoutExtension)
        {
            if (string.IsNullOrEmpty(fileNameWithoutExtension)) return null;
            return Resources.Load<Sprite>(ResourceRoot + fileNameWithoutExtension);
        }

        /// <summary>Revised finished art first; the earlier V1 sprite is the fallback if it is absent.</summary>
        public static Sprite LoadRevisedOrV1(string revisedName, string v1Name)
        {
            Sprite revised = Resources.Load<Sprite>(RevisedResourceRoot + revisedName);
            return revised != null ? revised : Load(v1Name);
        }

        // The one backdrop of the Spell Library: the shared 3D Cards backdrop (the same one the Cards screens use). The older SpellLoadoutKit / SpellLoadout / SpellLoadoutV1 backdrops are no longer bound by any screen.
        public const string BackdropPath = "UI/Cards3DV1/Cards_Backdrop_1920x1080";

        public static Sprite LoadShell() => EmpireSpriteLoader.Load(BackdropPath);

        public static bool HasSpellLoadoutV1Pack =>
            Load(ScreenShellName) != null
            && Load(SchoolAndrasName) != null
            && Load(SchoolKtiniName) != null
            && Load(SchoolPnevmasName) != null;

        public static void ApplyFullscreenShell(Image target, Color fallback)
        {
            if (target == null) return;
            Sprite sprite = LoadShell();
            if (sprite != null)
            {
                target.sprite = sprite;
                target.type = Image.Type.Simple;
                target.preserveAspect = true;
                target.color = Color.white;
            }
            else
            {
                target.sprite = null;
                target.color = fallback;
                Debug.LogWarning($"[SpellLoadout] Failed to load shell sprite '{ScreenShellName}'.");
            }
            target.raycastTarget = false;
        }

        public static Sprite LoadSchool(SpellSchool school) => school switch
        {
            SpellSchool.Ktini => LoadRevisedOrV1(RevisedSchoolKtiniName, SchoolKtiniName),
            SpellSchool.Pnevmas => LoadRevisedOrV1(RevisedSchoolPnevmasName, SchoolPnevmasName),
            _ => LoadRevisedOrV1(RevisedSchoolAndrasName, SchoolAndrasName),
        };

        public static void ApplySchoolIcon(Transform parent, string childName, SpellSchool school,
            float left, float bottom, float right, float top)
        {
            Sprite sprite = LoadSchool(school);
            if (parent == null || sprite == null) return;
            GameObject go = new GameObject(childName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.color = Color.white;
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}

using System;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    [Serializable]
    public sealed class SkillFxConfig
    {
        public bool enabled = true;
        public int hitStopMs = 150;
        public int punchMs = 150;
        public float punchScale = 1.08f;
        public int speedLineMs = 260;
        public int impactFlashMs = 100;
        public static SkillFxConfig Load()
        {
            TextAsset asset = Resources.Load<TextAsset>("Config/skill_fx");
            if (asset == null) return new SkillFxConfig();
            try { return JsonUtility.FromJson<SkillFxConfig>(asset.text) ?? new SkillFxConfig(); }
            catch (Exception) { return new SkillFxConfig(); }
        }
    }
}

using System;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>WH-268 screen-level motion wiring. It composes the existing HomeHudShine,
    /// MotionPress, PopIn and RewardFx plans; it does not introduce new art or timings.</summary>
    public static class UiMotionKit
    {
        public static void AddPress(Transform root)
        {
            if (root != null) MotionKitScene.AddPressToButtons(root);
        }

        public static void AddGlowToButtons(Transform root)
        {
            AddGlowToButtons(root, null);
        }

        public static void AddGlowToButtons(Transform root, params string[] primaryNames)
        {
            if (root == null) return;
            bool filtered = primaryNames != null && primaryNames.Length > 0;
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                if (filtered && (!button.gameObject.activeInHierarchy || !MatchesPrimaryName(button.name, primaryNames))) continue;
                Image image = button.GetComponent<Image>();
                if (image == null || image.GetComponent<GlowPulse>() != null) continue;
                GlowPulse pulse = image.gameObject.AddComponent<GlowPulse>();
                pulse.target = image;
            }
        }

        private static bool MatchesPrimaryName(string buttonName, string[] primaryNames)
        {
            if (string.IsNullOrEmpty(buttonName)) return false;
            for (int i = 0; i < primaryNames.Length; i++)
            {
                string candidate = primaryNames[i];
                if (string.IsNullOrEmpty(candidate)) continue;
                if (candidate.EndsWith("*", StringComparison.Ordinal))
                {
                    string prefix = candidate.Substring(0, candidate.Length - 1);
                    if (buttonName.StartsWith(prefix, StringComparison.Ordinal)) return true;
                }
                else if (string.Equals(buttonName, candidate, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        public static HomeHudShine AddGlare(Transform root, params string[] childPrefixes)
        {
            if (root == null) return null;
            HomeHudShine shine = HomeHudShine.Attach(root);
            Register(root, shine, childPrefixes ?? Array.Empty<string>());
            return shine;
        }

        private static void Register(Transform parent, HomeHudShine shine, string[] prefixes)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                for (int p = 0; p < prefixes.Length; p++)
                    if (!string.IsNullOrEmpty(prefixes[p]) && child.name.StartsWith(prefixes[p], StringComparison.Ordinal))
                    {
                        shine.Register(child as RectTransform);
                        break;
                    }
                Register(child, shine, prefixes);
            }
        }

        public static void AddPopIn(GameObject panel)
        {
            if (panel != null && panel.GetComponent<PopIn>() == null && Application.isPlaying) panel.AddComponent<PopIn>();
        }

        public static void CountUp(Text value)
        {
            if (value != null) CountUpText.Begin(value);
        }

        public static RewardFxPlayer FlyToWallet(Transform parent, Vector2 start, RewardFxMoment moment, int rarity = 1)
        {
            if (MotionPolicy.ReduceMotion) return null;
            return RewardFxPlayer.Play(parent, start, RewardFxPlan.For(moment, rarity));
        }

        public static float GlarePeriodForTests(float screenOffset) => HomeHudShine.PeriodSeconds + Mathf.Repeat(screenOffset, 1f);
        public static bool IsReducedMotionStatic => MotionPolicy.ReduceMotion;
    }
}

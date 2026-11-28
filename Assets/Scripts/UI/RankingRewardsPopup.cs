using System;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>MT-83: what VIEW REWARDS on the Frontier Rankings board opens. The reward rules come from Guild_Competition_Rewards_v1 (section 3 for the lit board, section 4 for the rank bands); no amount appears because the spec sets none and the ranking data carries none. A tap on the dimmed area or CLOSE dismisses it.</summary>
    public static class RankingRewardsPopup
    {
        public const string Name = "RankingRewardsPopup";
        private static readonly Color Gold = new Color(1f, 0.88f, 0.55f), Ivory = new Color(0.96f, 0.92f, 0.80f), Dim = new Color(0.80f, 0.78f, 0.70f);

        /// <summary>The reward rule of a board tab (EVENT, CONTRIBUTION, COMBAT, BUILDER, SCHOLAR), from section 3 of the spec.</summary>
        public static string BoardRule(int tab)
        {
            switch (tab)
            {
                case 0: return StringTable.T("rankrewards.rule_event", "Reward bands plus cosmetics.");
                case 1: return StringTable.T("rankrewards.rule_contribution", "Milestones and guild recognition.");
                case 2: return StringTable.T("rankrewards.rule_combat", "Recognition only: no farming of weak targets.");
                case 3: return StringTable.T("rankrewards.rule_builder", "Convenience rewards only.");
                case 4: return StringTable.T("rankrewards.rule_scholar", "Convenience rewards only.");
                default: return string.Empty;
            }
        }

        /// <summary>The rank-band lines of section 4, in the order shown.</summary>
        public static string[] BandLines() => new[]
        {
            StringTable.T("rankrewards.band_top10", "Ranks 1-10 receive the same reward package."),
            StringTable.T("rankrewards.band_titles", "Rank 1, the top 3 and the top 10 each get different temporary frames, emblems and titles."),
            StringTable.T("rankrewards.band_11_25", "Ranks 11-25 and the percentile bands receive smaller packages."),
            StringTable.T("rankrewards.threshold", "A minimum personal contribution is needed to collect a rank reward."),
        };

        public static GameObject Build(Transform parent, int tab, string boardName, Action onClose)
        {
            var root = new GameObject(Name, typeof(RectTransform));
            root.transform.SetParent(parent, false);
            UISharedFoundation.StretchFull((RectTransform)root.transform);
            Action close = () => { if (root != null) { if (Application.isPlaying) { root.SetActive(false); UnityEngine.Object.Destroy(root); } else UnityEngine.Object.DestroyImmediate(root); } onClose?.Invoke(); };
            var dimGo = new GameObject("Dim", typeof(RectTransform), typeof(Image));
            dimGo.transform.SetParent(root.transform, false);
            UISharedFoundation.StretchFull((RectTransform)dimGo.transform);
            Image dim = dimGo.GetComponent<Image>(); dim.color = new Color(0f, 0f, 0f, 0.7f); dim.raycastTarget = true;
            Button db = dimGo.AddComponent<Button>(); db.targetGraphic = dim; db.transition = Selectable.Transition.None; db.onClick.AddListener(() => close());

            Transform r = root.transform;
            const float X = 460f, Y = 160f, W = 1000f, H = 760f;
            Image plate = Guild3D.Piece(r, "Plate", Guild3D.Rankings, "Panel_Frame", X, Y, W, H, true);
            Guild3D.Label(r, "Title", StringTable.T("rankrewards.title", "RANKING REWARDS"), X + 40f, Y + 24f, W - 80f, 60f, 38, Gold, true, TextAnchor.MiddleLeft);
            Image rule = Guild3D.Piece(r, "Rule", Guild3D.Rankings, "Bar_Progress_Red", X + 40f, Y + 92f, W - 80f, 3f);

            Guild3D.Label(r, "BoardName", boardName, X + 40f, Y + 112f, W - 80f, 44f, 28, Gold, true, TextAnchor.MiddleLeft);
            Text br = Guild3D.Label(r, "BoardRule", BoardRule(tab), X + 40f, Y + 156f, W - 80f, 80f, 24, Ivory, false, TextAnchor.UpperLeft);
            br.horizontalOverflow = HorizontalWrapMode.Wrap; br.verticalOverflow = VerticalWrapMode.Truncate;

            string[] bands = BandLines();
            for (int i = 0; i < bands.Length; i++)
            {
                Text t = Guild3D.Label(r, "Band_" + i, bands[i], X + 40f, Y + 256f + i * 100f, W - 80f, 92f, 24, i == bands.Length - 1 ? Dim : Ivory, false, TextAnchor.UpperLeft);
                t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            }

            Button closeBtn = Guild3D.PieceButton(r, "Btn_Close", Guild3D.Rankings, "Button_Red_Normal", X + (W - 240f) * 0.5f, Y + H - 96f, 240f, 64f, () => close());
            Guild3D.Field(closeBtn.GetComponent<Image>(), Guild3D.Rankings, "Button_Red_Normal", "label", StringTable.T("shopoddsoverlay.close", "CLOSE"), 24, Gold, true, TextAnchor.MiddleCenter, "Text");
            return root;
        }
    }
}

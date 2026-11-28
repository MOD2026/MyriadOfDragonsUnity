using System;
using MyriadOfDragons.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-211 (8): the "evolved" moment of the Collection on the Cards3DV1 kit: Plate_Evolution_Swap with the card before (left well) and after (right well), the step reached,
    /// the real ATK / HP change (the same <see cref="EvolutionStatBonus"/> the preview rows use) and a CONTINUE button. The evolution itself has already been committed when this is shown;
    /// the popup only reports it.</summary>
    public static class EvolutionSuccessPopup
    {
        public const string RootName = "EvolutionSuccessPopup", ContinueName = "Btn_EvolutionContinue";
        private const string Pieces = "UI/Cards3DV1/pieces/", Fields = "UI/plate_text_fields_cards3dv1";
        private static readonly Color Gold = new Color(0.96f, 0.80f, 0.42f), Ivory = new Color(0.96f, 0.92f, 0.82f);

        private static Sprite P(string n) => Resources.Load<Sprite>(Pieces + n);

        private static string FramePiece(int rarity) => rarity >= 7 ? "Frame_Rarity7_Radiant" : rarity == 6 ? "Frame_Rarity6_Crimson" : rarity == 5 ? "Frame_Rarity5_Amethyst" : rarity == 4 ? "Frame_Rarity4_Sapphire" : rarity == 3 ? "Frame_Rarity3_Emerald" : rarity == 2 ? "Frame_Rarity2_Copper" : "Frame_Rarity1_Iron";

        public static (int atk, int hp) StatsAt(Card card, int step)
        {
            if (card == null) return (0, 0);
            var bonus = EvolutionStatBonus.BonusFor(card.Attack, card.BaseHealth, step);      // CR-1988
            return (card.Attack + bonus.Item1, HealthMultiplier.Apply(card.BaseHealth + bonus.Item2));
        }

        private static Image Img(Transform parent, string name, Sprite sp, float x, float y, float w, float h)
        {
            Image im = Guild3D.Piece(parent, name, "Cards3DV1", "Header_Title", x, y, w, h);
            im.sprite = sp; im.color = sp != null ? Color.white : Color.clear; im.preserveAspect = false;
            return im;
        }

        public static GameObject Show(Transform parent, Card card, Sprite art, int stepBefore, int stepAfter, Action onContinue)
        {
            if (parent == null || card == null) return null;
            Transform old = parent.Find(RootName);
            if (old != null) { if (Application.isPlaying) UnityEngine.Object.Destroy(old.gameObject); else UnityEngine.Object.DestroyImmediate(old.gameObject); }
            var root = new GameObject(RootName, typeof(RectTransform), typeof(Image));
            root.transform.SetParent(parent, false);
            UISharedFoundation.StretchFull((RectTransform)root.transform);
            Image dim = root.GetComponent<Image>(); dim.color = new Color(0f, 0f, 0f, 0.8f); dim.raycastTarget = true;      // modal: nothing underneath takes a tap
            Transform r = root.transform;
            UiAudio.PlaySting();

            // title on the kit title plate
            Image titleBar = Img(r, "TitleBar", P("Header_Title_Evolution"), 560f, 150f, 800f, 170f);
            Text title = Guild3D.Label(r, "Title", StringTable.T("evolutionsuccesspopup.evolution_complete", "EVOLUTION COMPLETE"), 600f, 188f, 720f, 70f, 44, Gold, true);

            // the swap plate: before | icon | after
            Rect plate = new Rect(405f, 340f, 1110f, 1110f * 287f / 854f);
            Img(r, "SwapPlate", P("Plate_Evolution_Swap"), plate.x, plate.y, plate.width, plate.height);
            PlateField wl = PlateTextField.Load("Plate_Evolution_Swap", "card_well_left", Fields), wr = PlateTextField.Load("Plate_Evolution_Swap", "card_well_right", Fields);
            Rect L = new Rect(plate.x + wl.x0 * plate.width, plate.y + wl.y0 * plate.height, (wl.x1 - wl.x0) * plate.width, (wl.y1 - wl.y0) * plate.height);
            Rect R = new Rect(plate.x + wr.x0 * plate.width, plate.y + wr.y0 * plate.height, (wr.x1 - wr.x0) * plate.width, (wr.y1 - wr.y0) * plate.height);
            foreach (Rect well in new[] { L, R })
            {
                Image a = Img(r, well.x == L.x ? "ArtBefore" : "ArtAfter", art, well.x, well.y, well.width, well.height);
                a.preserveAspect = true; a.color = art != null ? Color.white : Color.clear;
                Img(r, well.x == L.x ? "FrameBefore" : "FrameAfter", P(FramePiece(card.Rarity)), well.x - 6f, well.y - 6f, well.width + 12f, well.height + 12f).preserveAspect = true;
            }
            Guild3D.Label(r, "StepBefore", StringTable.F("evolutionsuccesspopup.step", "STEP {0}", stepBefore), L.x, plate.yMax + 2f, L.width, 34f, 24, Ivory, true);
            Guild3D.Label(r, "StepAfter", StringTable.F("evolutionsuccesspopup.step", "STEP {0}", stepAfter), R.x, plate.yMax + 2f, R.width, 34f, 24, Gold, true);

            // name and the real stat change
            (int a0, int h0) = StatsAt(card, stepBefore);
            (int a1, int h1) = StatsAt(card, stepAfter);
            Guild3D.Label(r, "CardName", card.DisplayName, 560f, plate.yMax + 40f, 800f, 46f, 34, Ivory, true);
            if (a0 == a1 && h0 == h1)
                Guild3D.Label(r, "NoStatChange", StringTable.T("evolutionsuccesspopup.no_stat_change", "No stat change"), 560f, plate.yMax + 100f, 800f, 56f, 32, Gold, true);
            else
            {
                Image dc = Img(r, "DeltaBefore", P("Row_Delta_Current"), 540f, plate.yMax + 94f, 400f, 74f);
                Guild3D.Field(dc, "Cards3DV1", "Row_Delta_Current", "label", StringTable.F("evolutionsuccesspopup.atk", "ATK {0}  HP {1}", a0, h0), 26, Ivory, true, TextAnchor.MiddleCenter, "Text");
                Image dn = Img(r, "DeltaAfter", P("Row_Delta_Next"), 980f, plate.yMax + 94f, 400f, 74f);
                Guild3D.Field(dn, "Cards3DV1", "Row_Delta_Next", "label", StringTable.F("evolutionsuccesspopup.atk", "ATK {0}  HP {1}", a1, h1), 26, Gold, true, TextAnchor.MiddleCenter, "Text");
            }

            // CONTINUE
            Button cont = Guild3D.PieceButton(r, ContinueName, "Cards3DV1", "Evolution_Button_Gold", 740f, 920f, 440f, 100f, () =>
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(root); else UnityEngine.Object.DestroyImmediate(root);
                onContinue?.Invoke();
            });
            Guild3D.Field(cont.GetComponent<Image>(), "Cards3DV1", "Evolution_Button_Gold", "label", StringTable.T("evolutionsuccesspopup.continue", "CONTINUE"), 30, new Color(0.12f, 0.08f, 0.02f), true, TextAnchor.MiddleCenter, "Text");
            return root;
        }
    }
}

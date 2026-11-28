using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-518 (QA row: stamina pill wrapped as "100/1 00"): the stamina value box of the wallet strip is wide enough for a three-digit current / max on ONE line at the 18 px floor, in both variants, and the strip still fits the safe width. Glyph width is estimated (0.6 em per character, bold): EditMode has no loaded font to measure. Written, NOT run.</summary>
    public class WalletStaminaPillFitTests
    {
        private GameObject _root;

        [TearDown] public void TearDown() { if (_root != null) Object.DestroyImmediate(_root); }

        private MetagameWalletStrip Mount(WalletStripVariant variant)
        {
            _root = new GameObject("WalletFitCanvas", typeof(RectTransform));
            ((RectTransform)_root.transform).sizeDelta = new Vector2(1920f, 1080f);
            var profile = new PlayerProfile { stamina = 100, maxStamina = 100, gold = 1234, gems = 56 };
            return MetagameWalletStrip.Mount(_root.transform, variant, () => profile);
        }

        [TestCase(WalletStripVariant.Full)]
        [TestCase(WalletStripVariant.Compact)]
        public void TheStaminaValueBox_HoldsOneHundredOverOneHundred_OnOneLine(WalletStripVariant variant)
        {
            MetagameWalletStrip strip = Mount(variant);
            Assert.AreEqual("100/100", strip.StaminaText.text);
            float needed = strip.StaminaText.text.Length * 0.6f * 18f;
            Assert.GreaterOrEqual(strip.StaminaText.rectTransform.rect.width, needed, variant + ": the value box (" + strip.StaminaText.rectTransform.rect.width + " px) fits \"100/100\" (about " + needed + " px at 18 px) without wrapping");
            Assert.AreEqual(WalletFormat.Stamina(100, 100).Length, strip.StaminaText.text.Length);
        }

        [TestCase(WalletStripVariant.Full)]
        [TestCase(WalletStripVariant.Compact)]
        public void TheWholeStrip_StillFitsTheSafeWidth(WalletStripVariant variant)
        {
            MetagameWalletStrip strip = Mount(variant);
            LayoutRebuilder.ForceRebuildLayoutImmediate(strip.Root);
            Assert.LessOrEqual(strip.Root.rect.width, MetagameWalletStrip.SafeWidth + 0.5f, variant + " strip width " + strip.Root.rect.width);
        }
    }
}

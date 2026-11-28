using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public class CardsEvolutionArtBindingTests
    {
        [Test]
        public void CardsEvolution_UsesKitFallbackArtAndNamedTabPieces()
        {
            Assert.IsNotNull(Resources.Load<Sprite>("UI/Cards3DV1/pieces/Icon_Help"));
            Assert.IsNotNull(Resources.Load<Sprite>("UI/Cards3DV1/pieces/Evolution_Button_Gold"));
            Assert.IsNotNull(Resources.Load<Sprite>("UI/Cards3DV1/pieces/Tab_Cards"));
        }

        [Test]
        public void EvolutionRows_UseDedicatedPermitAndCreditSprites()
        {
            Assert.IsNotNull(Resources.Load<Sprite>(CollectionPresenter.EvolutionPermitSpritePath));
            Assert.IsNotNull(Resources.Load<Sprite>(CollectionPresenter.DuplicateCreditSpritePath));
            Assert.AreNotEqual("UI/Currency/Gems", CollectionPresenter.EvolutionPermitSpritePath);
            Assert.AreNotEqual("UI/Currency/Materials", CollectionPresenter.DuplicateCreditSpritePath);
        }
    }
}

using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    public sealed class WhBatch18HardcodedStringsTests
    {
        [Test]
        public void RoutedPlayerFacingLiteralsUseStringTable()
        {
            string root = Directory.GetParent(Application.dataPath).FullName;
            string battle = File.ReadAllText(Path.Combine(root, "Assets/Scripts/UI/BattleArenaV3View.cs"));
            string deck = File.ReadAllText(Path.Combine(root, "Assets/Scripts/UI/DeckBuilderPresenter.cs"));
            string settings = File.ReadAllText(Path.Combine(root, "Assets/Scripts/UI/SettingsPresenter.cs"));
            Assert.That(battle, Does.Not.Contain("v.PlayerName.text = \"You\""));
            Assert.That(battle, Does.Not.Contain("v.EnemyName.text = \"Enemy\""));
            Assert.That(deck, Does.Not.Contain("_costCurveCaption.text = $\"Average cost"));
            Assert.That(deck, Does.Not.Contain("deckCounterText.text = $\"Deck:"));
            Assert.That(settings, Does.Not.Contain("v.Label.text = on ? \"ON\" : \"OFF\""));
            Assert.That(settings, Does.Not.Contain("_languageValueText.text = $\"Selected:"));
        }
    }
}

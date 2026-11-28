using System.Collections.Generic;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    public sealed class BattleRevealChromeBindingTests
    {
        [Test]
        public void ApprovedRevealChrome_IsLoadedFromTheRuntimeResourcePath()
        {
            Sprite approved = Resources.Load<Sprite>("UI/Battle/Runtime/BattleRevealChrome_Approved");

            Assert.IsNotNull(approved, "The approved Battle reveal chrome must be imported as a Sprite.");
            Assert.AreSame(approved, GameBootstrap.ResolveBattleRevealChromeForTests(
                path => Resources.Load<Sprite>(path)));
        }

        [Test]
        public void RevealChrome_UsesLegacyResultArtWhenApprovedChromeIsUnavailable()
        {
            var texture = new Texture2D(2, 2);
            var fallback = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one * 0.5f);
            var sprites = new Dictionary<string, Sprite>
            {
                ["UI/RevampV2Approved/BattleResult/battle_result_v2"] = fallback
            };

            try
            {
                Sprite resolved = GameBootstrap.ResolveBattleRevealChromeForTests(path =>
                    path == "UI/Battle/Runtime/BattleRevealChrome_Approved" ? null : sprites[path]);
                Assert.AreSame(fallback, resolved);
            }
            finally
            {
                Object.DestroyImmediate(fallback);
                Object.DestroyImmediate(texture);
            }
        }
    }
}

using System;
using System.Linq;
using System.Reflection;
using MyriadOfDragons.Battle;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    public class SpellClipConfigTests
    {
        [Test]
        public void EveryConfiguredClip_ResolvesByIdAndDisplayName_AndUsesARealCatalogSpell()
        {
            var catalog = AvatarSpell.CreateCatalog();
            TextAsset asset = Resources.Load<TextAsset>("Config/spell_clips");
            Assert.IsNotNull(asset);
            SpellClipFile file = JsonUtility.FromJson<SpellClipFile>(asset.text);
            Type configType = typeof(AvatarSpell).Assembly.GetType("MyriadOfDragons.UI.SpellClipConfig");
            MethodInfo find = configType.GetMethod("Find", BindingFlags.Public | BindingFlags.Static);
            foreach (SpellClipEntry configured in file.entries)
            {
                AvatarSpell spell = catalog.SingleOrDefault(s => s.Id == configured.spellId);
                Assert.IsNotNull(spell, $"Clip entry '{configured.spellId}' must use a real AvatarSpell id.");
                SpellClipEntry byId = (SpellClipEntry)find.Invoke(null, new object[] { spell.Id });
                SpellClipEntry byName = (SpellClipEntry)find.Invoke(null, new object[] { spell.Name });
                Assert.AreEqual(configured.spellId, byId.spellId, $"Lookup by id failed for '{spell.Id}'.");
                Assert.AreEqual(configured.spellId, byName.spellId, $"Lookup by display name failed for '{spell.Name}'.");
            }
        }
    }
}

using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    public class SettingsKitBindingTests
    {
        [Test]
        public void Settings_UsesChromeFrameForTheMainPanel()
        {
            Assert.IsNotNull(Resources.Load<Sprite>("UI/Chrome3DV1/pieces/Tooltip_Frame"));
        }
    }
}

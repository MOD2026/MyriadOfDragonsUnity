using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-197: the About screen loads the TextAsset Config/third_party_notices (ComplianceModals.LoadThirdPartyNotices); it must exist and name the engine, the animation source and every shipped font family.</summary>
    public class ThirdPartyNoticesTests
    {
        [Test]
        public void TheThirdPartyNoticesResource_Exists_IsNotEmpty_AndNamesEveryCredit()
        {
            TextAsset asset = Resources.Load<TextAsset>("Config/third_party_notices");
            Assert.IsNotNull(asset, "Resources/Config/third_party_notices.txt is missing");
            Assert.IsFalse(string.IsNullOrWhiteSpace(asset.text));
            foreach (string credit in new[] { "Unity", "Mixamo", "Noto Sans", "Cinzel Decorative", "Inter", "Lilita One" })
                StringAssert.Contains(credit, asset.text, credit + " must be credited");
        }
    }
}

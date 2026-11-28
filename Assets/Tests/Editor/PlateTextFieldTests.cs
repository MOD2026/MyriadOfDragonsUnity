using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests.Editor
{
    public sealed class PlateTextFieldTests
    {
        [Test]
        public void FractionsToRect_ClampsAndMapsInsidePlate()
        {
            Rect result = PlateTextField.FractionsToRect(new PlateField(-0.2f, 0.25f, 1.2f, 0.75f), new Rect(10f, 20f, 200f, 100f));
            Assert.That(result, Is.EqualTo(new Rect(10f, 45f, 200f, 50f)));
        }

        [Test]
        public void TruncateWithEllipsis_UsesMeasuredCapacity()
        {
            Assert.That(PlateTextField.TruncateWithEllipsis("ABCDEFGHIJ", 50f, 10f), Is.EqualTo("AB..."));
            Assert.That(PlateTextField.TruncateWithEllipsis("ABC", 50f, 10f), Is.EqualTo("ABC"));
        }

        [Test]
        public void MissingManifestField_ReturnsSafeCentreField()
        {
            Assert.That(PlateTextField.Load("missing", "missing"), Is.EqualTo(PlateField.Centre));
        }
    }
}

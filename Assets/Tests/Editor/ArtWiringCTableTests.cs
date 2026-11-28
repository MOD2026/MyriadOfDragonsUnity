using System;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-469 guards for the one C-table row that was bound (the Home reset-view button plate): the piece is used when present, the flat disc stays when it is missing. Written without a Unity run: NOT compiled or run here.</summary>
    public class ArtWiringCTableTests
    {
        [Test]
        public void TheResetButtonPlate_IsThePieceWhenPresent_AndNullWhenMissingOrTheLoaderThrows()
        {
            var tex = new Texture2D(4, 4); Sprite piece = Sprite.Create(tex, new Rect(0, 0, 4, 4), Vector2.one * 0.5f); string asked = null;
            try
            {
                Assert.AreSame(piece, EmpireLivingSceneView.ResetButtonPlate(p => { asked = p; return piece; }));
                Assert.AreEqual(EmpireLivingSceneView.ResetButtonPlatePiece, asked);
                Assert.IsNull(EmpireLivingSceneView.ResetButtonPlate(p => null));
                Assert.IsNull(EmpireLivingSceneView.ResetButtonPlate(null));
                Assert.IsNull(EmpireLivingSceneView.ResetButtonPlate(p => throw new InvalidOperationException("x")));
            }
            finally { UnityEngine.Object.DestroyImmediate(piece); UnityEngine.Object.DestroyImmediate(tex); }
        }

        [Test]
        public void TheShippedMedallionPiece_Exists_AndIsRoughlySquareLikeTheButton()
        {
            Sprite s = Resources.Load<Sprite>(EmpireLivingSceneView.ResetButtonPlatePiece);
            Assert.IsNotNull(s, "UI/Empire3DV1/pieces/Medallion_Empty");
            Assert.AreEqual(1f, s.rect.width / s.rect.height, 0.1f, "the button is 64x64: a round medallion of about square proportions");
        }
    }
}

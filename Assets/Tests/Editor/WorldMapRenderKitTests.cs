using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.WorldMap;

public class WorldMapRenderKitTests
{
    [Test] public void BlockTone_IsSmoothAndSmall()
    {
        for (int g = 0; g < 100; g++)
        {
            Assert.LessOrEqual(Mathf.Abs(WorldMapRealmView.BlockTone(g, 17)), 0.031f);
            Assert.LessOrEqual(Mathf.Abs(WorldMapRealmView.BlockTone(g, 17) - WorldMapRealmView.BlockTone(g + 1, 17)), 0.02f);
        }
    }

    [Test] public void Banner_BlueForFriendsRedForOthers()
    {
        Assert.Greater(WorldMapRealmView.BannerColour(MarkerKind.BaseOwn).b, WorldMapRealmView.BannerColour(MarkerKind.BaseOwn).r);
        Assert.Greater(WorldMapRealmView.BannerColour(MarkerKind.BaseGuild).b, 0.5f);
        Assert.Greater(WorldMapRealmView.BannerColour(MarkerKind.ScoutCamp).r, WorldMapRealmView.BannerColour(MarkerKind.ScoutCamp).b);
    }

    [Test] public void BaseLevel_IsDeterministicAndOwnIsTwelve()
    {
        var m = new WorldMapMarker { kind = MarkerKind.BaseAlly, gx = 7, gy = 9 };
        Assert.AreEqual(WorldMapRealmView.BaseLevel(m), WorldMapRealmView.BaseLevel(m));
        Assert.AreEqual(12, WorldMapRealmView.BaseLevel(new WorldMapMarker { kind = MarkerKind.BaseOwn }));
    }
}

public class WorldMapGroundPropsTests
{
    [Test] public void Bands_FollowCC13()
    {
        Assert.AreEqual(1, WorldMapRealmView.BandOf(1)); Assert.AreEqual(1, WorldMapRealmView.BandOf(5)); Assert.AreEqual(2, WorldMapRealmView.BandOf(6));
        Assert.AreEqual(5, WorldMapRealmView.BandOf(25)); Assert.AreEqual(6, WorldMapRealmView.BandOf(26)); Assert.AreEqual(6, WorldMapRealmView.BandOf(30));
        // CR-407: once the castle impostors are rendered the map draws them (Castle3D_S<stage>); until then the CC13 band sprites stand
        string own28 = WorldMapRealmView.CastlePiece(MarkerKind.BaseOwn, 28), ally12 = WorldMapRealmView.CastlePiece(MarkerKind.BaseAlly, 12);
        Assert.IsTrue(own28 == "Citadel_Blue_B6" || own28.StartsWith(MyriadOfDragons.Empire.CastleStages.ImpostorPrefix), own28);
        Assert.IsTrue(ally12 == "Castle_Blue_B3" || ally12.StartsWith(MyriadOfDragons.Empire.CastleStages.ImpostorPrefix), ally12);
    }

    [Test] public void Props_DeterministicAndAboutOneInTen()
    {
        int n = 0, total = 100 * 100;
        for (int x = 0; x < 100; x++) for (int y = 0; y < 100; y++)
        {
            Assert.AreEqual(WorldMapRealmView.PropFor(x, y), WorldMapRealmView.PropFor(x, y));
            if (WorldMapRealmView.PropFor(x, y) != null) n++;
        }
        Assert.That(n / (float)total, Is.InRange(0.07f, 0.13f));
    }

    [Test] public void Contact_FallsBackWhenUnknown() { Assert.AreEqual(0.5f, WorldMapRealmView.ContactOf("NoSuchPiece").x); }
}

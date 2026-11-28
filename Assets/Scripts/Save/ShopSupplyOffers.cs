using System;
using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.Empire;
using UnityEngine;

namespace MyriadOfDragons.Save
{
    public enum SupplyOfferKind { Materials, ConstructionSpeedUp }
    public enum SupplyWindow { UtcDay, UtcWeek }
    public enum SupplyBuyStatus { Bought, CapReached, NotEnoughGems, NoConstruction, UnknownOffer }

    public sealed class SupplyOffer
    {
        public string Id, Key, Title, DefaultLine; public SupplyOfferKind Kind; public int GemCost, Materials, HoursRemoved, Cap; public SupplyWindow Window;
    }

    /// <summary>P2601 (owner order: nothing is out of beta; this overrides the earlier deferral and the 2026-08-22 ban on Gem speed-ups for the closed test). Three Gem-priced Supplies rows.
    /// Their per-window purchase counters live in their OWN file (shop_caps.json, via ActiveSlotPaths, like StageStarsStore): PlayerProfile / SaveSystem / SaveMigration are frozen and untouched.
    /// Materials are the existing <c>constructionMaterials</c> balance. Client clock, closed test only.</summary>
    public static class ShopSupplyOffers
    {
        public static readonly SupplyOffer[] All =
        {
            new SupplyOffer { Id = "materials_pouch", Key = "pouch", Title = "Materials Pouch", Kind = SupplyOfferKind.Materials, GemCost = 25, Materials = 250, Cap = 1, Window = SupplyWindow.UtcDay },
            new SupplyOffer { Id = "materials_crate", Key = "crate", Title = "Materials Crate", Kind = SupplyOfferKind.Materials, GemCost = 75, Materials = 1000, Cap = 2, Window = SupplyWindow.UtcWeek },
            new SupplyOffer { Id = "builder_speedup", Key = "speedup", Title = "Builder Speed-up", Kind = SupplyOfferKind.ConstructionSpeedUp, GemCost = 50, HoursRemoved = 6, Cap = 1, Window = SupplyWindow.UtcDay },
        };

        public static SupplyOffer Find(string id) { foreach (SupplyOffer o in All) if (o.Id == id) return o; return null; }

        /// <summary>Start of the UTC day / UTC week (Monday 00:00) that contains <paramref name="nowTicks"/>.</summary>
        public static long WindowStartTicks(SupplyWindow window, long nowTicks)
        {
            DateTime now = new DateTime(nowTicks, DateTimeKind.Utc); DateTime day = now.Date;
            if (window == SupplyWindow.UtcDay) return day.Ticks;
            int back = ((int)day.DayOfWeek + 6) % 7; return day.AddDays(-back).Ticks;
        }

        // ---- the counter file
        [Serializable] private class Row { public string id; public int count; public long windowStartTicks; }
        [Serializable] private class FileData { public List<Row> rows = new List<Row>(); }

        /// <summary>Test seam: a file path to use instead of the active slot's shop_caps.json.</summary>
        public static string PathOverrideForTests;
        private static string PathFile => PathOverrideForTests ?? ActiveSlotPaths.FileIn("shop_caps.json");

        private static FileData Load()
        {
            try { if (File.Exists(PathFile)) { var d = JsonUtility.FromJson<FileData>(File.ReadAllText(PathFile)); if (d != null && d.rows != null) return d; } }
            catch (Exception) { }
            return new FileData();
        }

        /// <summary>Purchases made in the window that contains <paramref name="nowTicks"/> (a stored count from an earlier window reads as 0: the window has reset).</summary>
        public static int UsedInWindow(SupplyOffer offer, long nowTicks)
        {
            if (offer == null) return 0;
            long start = WindowStartTicks(offer.Window, nowTicks);
            foreach (Row r in Load().rows) if (r.id == offer.Id) return r.windowStartTicks == start ? r.count : 0;
            return 0;
        }

        public static int Remaining(SupplyOffer offer, long nowTicks) => offer == null ? 0 : Math.Max(0, offer.Cap - UsedInWindow(offer, nowTicks));

        private static void Record(SupplyOffer offer, long nowTicks)
        {
            FileData d = Load(); long start = WindowStartTicks(offer.Window, nowTicks);
            Row hit = d.rows.Find(x => x.id == offer.Id);
            if (hit == null) d.rows.Add(new Row { id = offer.Id, count = 1, windowStartTicks = start });
            else if (hit.windowStartTicks == start) hit.count++;
            else { hit.windowStartTicks = start; hit.count = 1; }
            try { string dir = Path.GetDirectoryName(PathFile); if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir); File.WriteAllText(PathFile, JsonUtility.ToJson(d)); } catch (Exception) { }
        }

        // ---- construction timer
        /// <summary>The Building slot with the most time left (the one a speed-up helps most), or null when nothing is under construction.</summary>
        public static EmpireConstructionState SlotToSpeedUp(PlayerProfile profile)
        {
            EmpireConstructionState best = null;
            foreach (EmpireConstructionState s in EmpireConstructionSlots.OfProfile(profile))
                if (s != null && s.status == EmpireConstructionStatus.Building && s.endsAtUtcMs > 0 && (best == null || s.endsAtUtcMs > best.endsAtUtcMs)) best = s;
            return best;
        }

        public static bool ConstructionRunning(PlayerProfile profile) => SlotToSpeedUp(profile) != null;

        /// <summary>Why an offer cannot be bought right now, or Bought when it can.</summary>
        public static SupplyBuyStatus Check(PlayerProfile profile, SupplyOffer offer, long nowTicks)
        {
            if (profile == null || offer == null) return SupplyBuyStatus.UnknownOffer;
            if (Remaining(offer, nowTicks) <= 0) return SupplyBuyStatus.CapReached;
            if (offer.Kind == SupplyOfferKind.ConstructionSpeedUp && !ConstructionRunning(profile)) return SupplyBuyStatus.NoConstruction;
            return profile.gems >= offer.GemCost ? SupplyBuyStatus.Bought : SupplyBuyStatus.NotEnoughGems;
        }

        /// <summary>Buys one offer: checks, then spends Gems, grants Materials or shortens the construction timer, and counts the purchase. Changes nothing when the check fails.
        /// Does not save the profile: the caller does (the counters are saved here, in their own file).</summary>
        public static SupplyBuyStatus TryBuy(PlayerProfile profile, SupplyOffer offer, long nowTicks)
        {
            SupplyBuyStatus status = Check(profile, offer, nowTicks);
            if (status != SupplyBuyStatus.Bought) return status;
            if (offer.Kind == SupplyOfferKind.Materials) profile.constructionMaterials += offer.Materials;
            else
            {
                EmpireConstructionState s = SlotToSpeedUp(profile);
                long nowMs = new DateTime(nowTicks, DateTimeKind.Utc).Subtract(new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).Ticks / TimeSpan.TicksPerMillisecond;
                s.endsAtUtcMs = Math.Max(nowMs, s.endsAtUtcMs - offer.HoursRemoved * 3600L * 1000L);
            }
            profile.gems -= offer.GemCost;
            Record(offer, nowTicks);
            return SupplyBuyStatus.Bought;
        }
    }
}

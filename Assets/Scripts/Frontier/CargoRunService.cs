using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MyriadOfDragons.Frontier
{
    public enum CargoState { Offered = 0, Scouted = 1, EnRoute = 2, Delivered = 3, Claimed = 4 }

    [Serializable]
    public sealed class CargoConvoy
    {
        public string id, name, route;
        public int crates, durationMinutes, risk, rewardGold, rewardMaterials, state;
        public long startUtcMs;
    }

    [Serializable]
    public sealed class CargoRunData
    {
        public List<CargoConvoy> convoys = new List<CargoConvoy>();
        public long lastNewRunUtcMs;
        public bool seeded;
        public int offeredCount;
    }

    public enum CargoNewRunResult { Added, AtCap, TooSoon }

    /// <summary>P2612: the local Cargo run rules (plain C#, no Unity objects but JsonUtility): up to three active convoys, SCOUT once, DISPATCH starts a timer on the
    /// device clock, a delivered convoy is claimed exactly once, and a new run is offered only under the cap and six hours after the previous one. The beta has no
    /// failure: a higher risk only means a longer trip. The clock, the payout and the persistence are injected so the rules are testable.</summary>
    public sealed class CargoRunService
    {
        public const int MaxActive = 3;
        public const long NewRunGateMs = 6L * 60L * 60L * 1000L;
        public static readonly string[] RouteNames = { "Stormwatch Pass", "Harbour Road", "Vein Highway" };
        public static readonly string[] RiskNames = { "Low", "Medium", "High" };

        private readonly Func<long> _nowMs;
        private readonly Action<CargoRunData> _persist;
        public CargoRunData Data { get; }

        public CargoRunService(CargoRunData data, Func<long> nowMs, Action<CargoRunData> persist)
        {
            Data = data ?? new CargoRunData();
            _nowMs = nowMs ?? (() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            _persist = persist;
            if (!Data.seeded) Seed();
        }

        public long NowMs => _nowMs();

        /// <summary>The three starter convoys (ASSUMED values, the economy is simulated later): Alpha 150 Gold 12 crates 2h30 (Medium, Stormwatch Pass), Beta 200 Gold + 25 Materials 8 crates 1h (Low, Harbour Road), Gamma 600 Gold + 100 Materials 20 crates 4h (High, Vein Highway).</summary>
        private void Seed()
        {
            Data.convoys.Clear();
            Data.convoys.Add(new CargoConvoy { id = "cargo_alpha", name = "Convoy Alpha", route = RouteNames[0], risk = 1, crates = 12, durationMinutes = 150, rewardGold = 150, rewardMaterials = 0 });
            Data.convoys.Add(new CargoConvoy { id = "cargo_beta", name = "Convoy Beta", route = RouteNames[1], risk = 0, crates = 8, durationMinutes = 60, rewardGold = 200, rewardMaterials = 25 });
            Data.convoys.Add(new CargoConvoy { id = "cargo_gamma", name = "Convoy Gamma", route = RouteNames[2], risk = 2, crates = 20, durationMinutes = 240, rewardGold = 600, rewardMaterials = 100 });
            Data.offeredCount = 3; Data.seeded = true; Data.lastNewRunUtcMs = 0;
            Save();
        }

        private void Save() => _persist?.Invoke(Data);

        public IReadOnlyList<CargoConvoy> Active => Data.convoys;

        public CargoConvoy Find(string id) => Data.convoys.Find(c => c != null && c.id == id);

        /// <summary>The state with the clock applied: an EnRoute convoy whose time is up is Delivered.</summary>
        public CargoState StateOf(CargoConvoy c)
        {
            if (c == null) return CargoState.Claimed;
            CargoState s = (CargoState)c.state;
            if (s == CargoState.EnRoute && _nowMs() >= c.startUtcMs + (long)c.durationMinutes * 60000L) return CargoState.Delivered;
            return s;
        }

        public long RemainingMs(CargoConvoy c)
        {
            if (c == null || (CargoState)c.state != CargoState.EnRoute) return 0L;
            return Math.Max(0L, c.startUtcMs + (long)c.durationMinutes * 60000L - _nowMs());
        }

        public float Progress(CargoConvoy c)
        {
            CargoState s = StateOf(c);
            if (s == CargoState.Delivered || s == CargoState.Claimed) return 1f;
            if (s != CargoState.EnRoute) return 0f;
            long total = (long)c.durationMinutes * 60000L;
            return total <= 0 ? 1f : Mathf.Clamp01(1f - RemainingMs(c) / (float)total);
        }

        /// <summary>SCOUT: free, once per convoy; reveals the route and the risk.</summary>
        public bool Scout(string id)
        {
            CargoConvoy c = Find(id);
            if (c == null || (CargoState)c.state != CargoState.Offered) return false;
            c.state = (int)CargoState.Scouted; Save(); return true;
        }

        /// <summary>ASSIGN AND DISPATCH: a scouted convoy starts its timer now.</summary>
        public bool Dispatch(string id)
        {
            CargoConvoy c = Find(id);
            if (c == null || (CargoState)c.state != CargoState.Scouted) return false;
            c.state = (int)CargoState.EnRoute; c.startUtcMs = _nowMs(); Save(); return true;
        }

        /// <summary>CLAIM: only a delivered convoy pays, once; it is then removed.</summary>
        public bool Claim(string id, Action<int, int> pay)
        {
            CargoConvoy c = Find(id);
            if (c == null || StateOf(c) != CargoState.Delivered) return false;
            Data.convoys.Remove(c);
            pay?.Invoke(c.rewardGold, c.rewardMaterials);
            Save(); return true;
        }

        public long NewRunRemainingMs()
        {
            if (Data.lastNewRunUtcMs <= 0L) return 0L;
            return Math.Max(0L, Data.lastNewRunUtcMs + NewRunGateMs - _nowMs());
        }

        /// <summary>NEW CARGO RUN: offers a fresh convoy when fewer than three are active and six hours have passed since the last new run.</summary>
        public CargoNewRunResult NewRun(out CargoConvoy added)
        {
            added = null;
            if (Data.convoys.Count >= MaxActive) return CargoNewRunResult.AtCap;
            if (NewRunRemainingMs() > 0L) return CargoNewRunResult.TooSoon;
            int n = Data.offeredCount++;
            int risk = n % 3;
            int baseMinutes = 60 + 30 * (n % 4);
            added = new CargoConvoy
            {
                id = "cargo_" + (n + 1), name = "Convoy " + (n + 1), route = RouteNames[(n + 1) % 3], risk = risk,
                crates = 8 + 4 * (n % 4), durationMinutes = baseMinutes + risk * 60,      // higher risk = a longer trip, never a failure
                rewardGold = 150 + 150 * risk + 50 * (n % 4), rewardMaterials = 25 * risk,
            };
            Data.convoys.Add(added);
            Data.lastNewRunUtcMs = _nowMs();
            Save(); return CargoNewRunResult.Added;
        }

        public static string FormatRemaining(long ms)
        {
            TimeSpan t = TimeSpan.FromMilliseconds(Math.Max(0L, ms));
            return t.TotalHours >= 1d ? (int)t.TotalHours + "h " + t.Minutes.ToString("00") + "m" : t.Minutes + "m " + t.Seconds.ToString("00") + "s";
        }
    }

    /// <summary>The device-wide instance: its data lives in cargo_runs.json next to the active slot's other side files (the frozen profile is never touched);
    /// rewards go through the currency manager (Gold) and the Storage-capped Materials grant.</summary>
    public static class CargoRuns
    {
        private static CargoRunService _instance;
        public const string FileName = "cargo_runs.json";

        public static CargoRunService Instance => _instance ?? (_instance = Load());

        public static void SetForTests(CargoRunService service) { _instance = service; }

        public static void ResetForTests() { _instance = null; }

        private static CargoRunService Load()
        {
            CargoRunData data = null;
            try
            {
                string path = MyriadOfDragons.Save.ActiveSlotPaths.FileIn(FileName);
                if (File.Exists(path)) data = JsonUtility.FromJson<CargoRunData>(File.ReadAllText(path));
            }
            catch (Exception) { data = null; }
            return new CargoRunService(data, null, Persist);
        }

        private static void Persist(CargoRunData data)
        {
            try
            {
                string path = MyriadOfDragons.Save.ActiveSlotPaths.FileIn(FileName);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, JsonUtility.ToJson(data));
            }
            catch (Exception e) { Debug.LogWarning("[Cargo] could not save cargo_runs.json: " + e.Message); }
        }

        /// <summary>Pays a claimed convoy into the current profile: Gold through CurrencyManager, Materials into constructionMaterials (Storage cap applied), one save.</summary>
        public static void PayToProfile(int gold, int materials)
        {
            MyriadOfDragons.Save.PlayerProfile profile = MyriadOfDragons.Save.SaveSystem.Profile;
            if (profile == null) return;
            if (gold > 0) MyriadOfDragons.Economy.CurrencyManager.AddCurrency(profile, MyriadOfDragons.Economy.CurrencyType.Gold, gold, false);
            if (materials > 0) profile.constructionMaterials = MyriadOfDragons.Empire.BuildingEffects.Granted(profile, materials);
            MyriadOfDragons.Save.SaveSystem.Save(profile);
        }
    }
}

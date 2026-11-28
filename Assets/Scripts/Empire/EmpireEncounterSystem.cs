using System;
using System.IO;
using UnityEngine;

namespace MyriadOfDragons.Empire
{
    public enum EmpireEncounterNpc { None, Wayfarer, Quartermaster, Scout }
    public enum EmpireEncounterTier { Small, Medium }
    public enum EmpireEncounterDecision { NoChange, Spawn, Expire, Recover }

    [Serializable] public sealed class EmpireEncounterConfig
    {
        public int maxClaimsPerUtcDay = 2, cooldownHoursAfterClaim = 4, dwellMinutes = 60;
        public int wayfarerSmallGold = 100, wayfarerMediumGold = 200, quartermasterSmallMaterials = 50, quartermasterMediumMaterials = 100, scoutSmallStamina = 1, scoutMediumStamina = 2;
        public int wayfarerWeight = 50, quartermasterWeight = 35, scoutWeight = 15, dailyGoldCap = 300;
        public static EmpireEncounterConfig Load() { TextAsset a = Resources.Load<TextAsset>("Config/empire_encounters"); if (a == null) return null; try { return JsonUtility.FromJson<EmpireEncounterConfig>(a.text); } catch (Exception) { return null; } }
    }

    [Serializable] public sealed class EmpireEncounterRecord
    {
        public string encounterId, npcType = "None", tier = "Small", claimState = "Available", claimReceiptId;
        public long spawnedUtcTicks, expiresUtcTicks, claimReceiptUtcTicks;
    }
    [Serializable] public sealed class EmpireEncounterState
    {
        public int schemaVersion = 1, claimsToday, nextSequence;
        public string utcDayKey, lastObservedUtcTicks = "0", nextEligibleUtcMs = "0";
        public int goldGrantedToday;
        public EmpireEncounterRecord active;
    }
    public readonly struct EmpireEncounterResult
    {
        public readonly EmpireEncounterDecision Decision; public readonly EmpireEncounterNpc Npc; public readonly EmpireEncounterTier Tier; public readonly EmpireEncounterState State;
        public EmpireEncounterResult(EmpireEncounterDecision d, EmpireEncounterNpc n, EmpireEncounterTier t, EmpireEncounterState s) { Decision = d; Npc = n; Tier = t; State = s; }
    }
    public static class EmpireEncounterRules
    {
        public static bool IsExpired(DateTime now, EmpireEncounterRecord r) => r != null && now.Ticks >= r.expiresUtcTicks;
        public static bool IsClockRollback(DateTime now, EmpireEncounterState s) => s != null && long.TryParse(s.lastObservedUtcTicks, out long last) && now.Ticks < last;
        public static EmpireEncounterTier SelectTier(int claimsToday, int seed) { if (claimsToday <= 0) return EmpireEncounterTier.Small; return Mathf.Abs(seed) % 4 == 0 ? EmpireEncounterTier.Medium : EmpireEncounterTier.Small; }
        public static EmpireEncounterNpc SelectNpcType(int seed, EmpireEncounterConfig c) { int total = Mathf.Max(1, c.wayfarerWeight + c.quartermasterWeight + c.scoutWeight), roll = Mathf.Abs(seed) % total; if (roll < c.wayfarerWeight) return EmpireEncounterNpc.Wayfarer; if (roll < c.wayfarerWeight + c.quartermasterWeight) return EmpireEncounterNpc.Quartermaster; return EmpireEncounterNpc.Scout; }
        public static int Reward(EmpireEncounterNpc npc, EmpireEncounterTier tier, EmpireEncounterConfig c) => npc == EmpireEncounterNpc.Wayfarer ? (tier == EmpireEncounterTier.Small ? c.wayfarerSmallGold : c.wayfarerMediumGold) : npc == EmpireEncounterNpc.Quartermaster ? (tier == EmpireEncounterTier.Small ? c.quartermasterSmallMaterials : c.quartermasterMediumMaterials) : npc == EmpireEncounterNpc.Scout ? (tier == EmpireEncounterTier.Small ? c.scoutSmallStamina : c.scoutMediumStamina) : 0;
        public static EmpireEncounterResult Evaluate(DateTime nowUtc, EmpireEncounterState input, EmpireEncounterConfig c)
        {
            if (input == null || c == null || IsClockRollback(nowUtc, input)) return new EmpireEncounterResult(EmpireEncounterDecision.Recover, EmpireEncounterNpc.None, EmpireEncounterTier.Small, input);
            EmpireEncounterState s = JsonUtility.FromJson<EmpireEncounterState>(JsonUtility.ToJson(input)); string day = nowUtc.ToString("yyyy-MM-dd"); if (s.utcDayKey != day) { s.utcDayKey = day; s.claimsToday = 0; s.goldGrantedToday = 0; s.active = null; } s.lastObservedUtcTicks = nowUtc.Ticks.ToString();
            if (s.active != null && IsExpired(nowUtc, s.active) && s.active.claimState == "Available") { s.active.claimState = "Expired"; return new EmpireEncounterResult(EmpireEncounterDecision.Expire, EmpireEncounterNpc.None, EmpireEncounterTier.Small, s); }
            if (s.active != null || s.claimsToday >= c.maxClaimsPerUtcDay) return new EmpireEncounterResult(EmpireEncounterDecision.NoChange, EmpireEncounterNpc.None, EmpireEncounterTier.Small, s);
            long next = long.TryParse(s.nextEligibleUtcMs, out long n) ? n : 0; if (nowUtc.Ticks / TimeSpan.TicksPerMillisecond < next) return new EmpireEncounterResult(EmpireEncounterDecision.NoChange, EmpireEncounterNpc.None, EmpireEncounterTier.Small, s);
            int seed = unchecked((int)(nowUtc.Ticks ^ s.nextSequence * 397)); EmpireEncounterTier tier = SelectTier(s.claimsToday, seed); EmpireEncounterNpc npc = SelectNpcType(seed, c); long expires = nowUtc.AddMinutes(c.dwellMinutes).Ticks;
            s.nextSequence++; s.nextEligibleUtcMs = "0";
            s.active = new EmpireEncounterRecord { encounterId = s.utcDayKey + "-" + s.nextSequence, npcType = npc.ToString(), tier = tier.ToString(), spawnedUtcTicks = nowUtc.Ticks, expiresUtcTicks = expires, claimState = "Available" };
            return new EmpireEncounterResult(EmpireEncounterDecision.Spawn, npc, tier, s);
        }
        public static int GoldWithinCap(int requested, int settledToday, EmpireEncounterConfig c) => Mathf.Clamp(Mathf.Min(requested, Mathf.Max(0, c.dailyGoldCap - settledToday)), 0, requested);
        public static bool Claim(EmpireEncounterState state, DateTime nowUtc, int settledGoldToday, EmpireEncounterConfig c, out int gold, out int reward)
        {
            gold = reward = 0; if (state == null || state.active == null || state.active.claimState != "Available" || IsExpired(nowUtc, state.active)) return false;
            EmpireEncounterNpc npc = (EmpireEncounterNpc)Enum.Parse(typeof(EmpireEncounterNpc), state.active.npcType); EmpireEncounterTier tier = (EmpireEncounterTier)Enum.Parse(typeof(EmpireEncounterTier), state.active.tier); reward = Reward(npc, tier, c); gold = npc == EmpireEncounterNpc.Wayfarer ? GoldWithinCap(reward, settledGoldToday, c) : 0; state.claimsToday++; state.active.claimState = "Claimed"; state.active.claimReceiptId = state.active.encounterId + "-claim"; state.nextEligibleUtcMs = (nowUtc.AddHours(c.cooldownHoursAfterClaim).Ticks / TimeSpan.TicksPerMillisecond).ToString(); return true;
        }
    }

    public readonly struct EmpireEncounterRewardResult
    {
        public readonly bool Applied; public readonly EmpireEncounterNpc Npc; public readonly int Gold; public readonly int Materials; public readonly int Stamina;
        public EmpireEncounterRewardResult(bool applied, EmpireEncounterNpc npc, int gold, int materials, int stamina) { Applied = applied; Npc = npc; Gold = gold; Materials = materials; Stamina = stamina; }
    }

    /// <summary>Pure encounter grant calculation/mutation seam. Persistence belongs to the caller.</summary>
    public static class EmpireEncounterReward
    {
        public static EmpireEncounterRewardResult Grant(MyriadOfDragons.Save.PlayerProfile profile, EmpireEncounterState state, DateTime nowUtc, EmpireEncounterConfig config)
        {
            if (profile == null || state == null || state.active == null || state.active.claimState != "Available" || EmpireEncounterRules.IsExpired(nowUtc, state.active)) return new EmpireEncounterRewardResult(false, EmpireEncounterNpc.None, 0, 0, 0);
            EmpireEncounterNpc npc = (EmpireEncounterNpc)Enum.Parse(typeof(EmpireEncounterNpc), state.active.npcType); EmpireEncounterTier tier = (EmpireEncounterTier)Enum.Parse(typeof(EmpireEncounterTier), state.active.tier); int reward = EmpireEncounterRules.Reward(npc, tier, config);
            int gold = npc == EmpireEncounterNpc.Wayfarer ? EmpireEncounterRules.GoldWithinCap(reward, state.goldGrantedToday, config) : 0;
            if (npc == EmpireEncounterNpc.Wayfarer) { MyriadOfDragons.Economy.CurrencyManager.AddCurrency(profile, MyriadOfDragons.Economy.CurrencyType.Gold, gold, false); state.goldGrantedToday += gold; }
            else if (npc == EmpireEncounterNpc.Quartermaster) profile.constructionMaterials = BuildingEffects.Granted(profile, reward);      // CR-1772
            else if (npc == EmpireEncounterNpc.Scout) MyriadOfDragons.Economy.CurrencyManager.RestoreStamina(profile, reward, false);
            state.claimsToday++; state.active.claimState = "Claimed"; state.active.claimReceiptId = state.active.encounterId + "-claim"; state.active.claimReceiptUtcTicks = nowUtc.Ticks; state.nextEligibleUtcMs = (nowUtc.AddHours(config.cooldownHoursAfterClaim).Ticks / TimeSpan.TicksPerMillisecond).ToString();
            return new EmpireEncounterRewardResult(true, npc, gold, npc == EmpireEncounterNpc.Quartermaster ? reward : 0, npc == EmpireEncounterNpc.Scout ? reward : 0);
        }
    }
    public static class EmpireEncounterStore
    {
        public static string Path => System.IO.Path.Combine(Application.persistentDataPath, "EmpireEncounterState.json");
        public static EmpireEncounterState Load() { if (!File.Exists(Path)) return null; try { return JsonUtility.FromJson<EmpireEncounterState>(File.ReadAllText(Path)); } catch { return null; } }
        public static bool Save(EmpireEncounterState state) { if (state == null) return false; string tmp = Path + ".tmp"; try { File.WriteAllText(tmp, JsonUtility.ToJson(state)); if (File.Exists(Path)) File.Replace(tmp, Path, null); else File.Move(tmp, Path); return true; } catch { return false; } }
    }
}

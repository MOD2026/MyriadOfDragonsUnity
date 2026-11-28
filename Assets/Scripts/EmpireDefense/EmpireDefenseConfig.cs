using System;
using System.Collections.Generic;

namespace MyriadOfDragons.EmpireDefense
{
    /// <summary>The kinds of enemy a wave row can name; the type decides the Castle damage when it leaks (docs/P2603_EMPIRE_DEFENSE_SPEC_2026-11-26.md section 1: normal 1, heavy 2, boss 4).</summary>
    public enum EnemyKind { Normal = 0, Heavy = 1, Boss = 2 }

    /// <summary>The plain stats of a card the core needs (Attack per attack, Health, Resource cost). Built from a Card by the caller; the core never touches the card database.</summary>
    public readonly struct EmpireCardStat
    {
        public readonly string Id; public readonly int Attack, Health, Cost;
        public EmpireCardStat(string id, int attack, int health, int cost) { Id = id; Attack = attack; Health = health; Cost = cost; }
    }

    /// <summary>One enemy of a wave: when it appears (seconds from the start of the run, before the 0.8 s lane spacing), which card it is, the lane (0 Front, 1 Middle, 2 Back), how fast it walks (lane units per second) and what it costs the Castle if it leaks.</summary>
    [Serializable]
    public sealed class EmpireDefenseWaveEnemy
    {
        public int Wave; public float SpawnTimeSeconds; public string CardId; public int Lane; public float Speed; public EnemyKind Kind; public int LeakDamage;
        public EmpireDefenseWaveEnemy() { }
        public EmpireDefenseWaveEnemy(int wave, float spawn, string cardId, int lane, float speed, EnemyKind kind, int leak) { Wave = wave; SpawnTimeSeconds = spawn; CardId = cardId; Lane = lane; Speed = speed; Kind = kind; LeakDamage = leak; }
    }

    /// <summary>The first-clear reward of a difficulty (DATA ONLY: the core never applies it). Gems are 0 by decision.</summary>
    [Serializable]
    public readonly struct EmpireDefenseReward
    {
        public readonly int Gold, Materials, Gems;
        public EmpireDefenseReward(int gold, int materials, int gems) { Gold = gold; Materials = materials; Gems = gems; }
        public bool IsEmpty => Gold == 0 && Materials == 0 && Gems == 0;
    }

    /// <summary>One difficulty: the wave HP multipliers (W1..W5), the enemies added on top of the base wave table, the Integrity the design aims to leave, and the first-clear reward.</summary>
    [Serializable]
    public sealed class EmpireDefenseDifficulty
    {
        public string Id; public float[] WaveHpMultipliers; public int[] EnemyCounts; public int IntegrityTarget; public EmpireDefenseReward FirstClearReward;
        public List<EmpireDefenseWaveEnemy> ExtraEnemies = new List<EmpireDefenseWaveEnemy>();
    }

    /// <summary>
    /// The data of Empire Defense (BS P2603 vetted by CC14; docs/P2603_EMPIRE_DEFENSE_SPEC_2026-11-26.md). Every number is data here; values the spec marks ASSUMED are marked below. Geometry: a lane is <see cref="LaneLength"/> units long, the Castle is at 0 (left), enemies spawn at
    /// <see cref="LaneLength"/> (right); a segment is <see cref="SegmentLength"/> units (six segments per lane); the two pads of a lane sit at <see cref="PadPositions"/>.
    /// </summary>
    public sealed class EmpireDefenseConfig
    {
        public string ModeId = "empire_defense";
        /* P2610: the spec clock of 90 s never let an enemy leak; waves still start at 0/18/36/54/72 s and the last has until 120 s */ public float DurationSeconds = 120f; public int WaveCount = 5; public float WaveDurationSeconds = 18f;
        public int LaneCount = 3, PadsPerLane = 2;
        public int StartingResource = 12, ResourceCap = 20; public float ResourceRegenSeconds = 3f;      // ASSUMED (spec section 1)
        public int StartingIntegrity = 20;                                                                // ASSUMED
        public bool RewardsFirstClearOnly = true;
        /// <summary>false (spec section 1): the run is WON only when every enemy of the five waves is dead or has leaked and Integrity > 0; the 90 s timer ending first is a loss. true: reaching the 90 s timer with Integrity > 0 also wins ("survive five waves"). Data, so CC14 can pick the reading.</summary>
        public bool TimeoutWinsIfIntegrityRemains = false;
        public int HandSize = 4;                                                                          // the hand strip of the layout holds four cards
        public float EnemyAttackMultiplier = 1f;                                                          // tuning knob (P2610): enemy card ATK x this when an enemy attacks a tower
        public float TowerHealthMultiplier = 2f;                                                          // ASSUMED: tower HP = card HP x 2
        public float TowerAttackIntervalSeconds = 2.0f, EnemyAttackIntervalSeconds = 2.0f;                // ASSUMED / CC14 decision
        public int[] RangeSegmentsByLane = { 1, 2, 3 };                                                   // Front / Middle / Back, ASSUMED
        public float LaneLength = 1560f, SegmentLength = 260f;                                            // layout: lane width 1560 px at 1920x1080; ASSUMED six segments
        public float[] PadPositions = { 440f, 860f };                                                     // layout: pad centres at x 620 and 1040 on a lane that starts at x 180
        public float ContactDistance = 60f;                                                               // ASSUMED: an enemy stops this far to the right of a tower it attacks
        public float SpawnSpacingSeconds = 0.8f;                                                          // spacing of enemies inside one lane (spec section 4)
        public float FixedStepSeconds = 0.05f;                                                            // the core integrates in fixed steps so a Step of any size gives the same run
        public List<EmpireDefenseWaveEnemy> Waves = new List<EmpireDefenseWaveEnemy>();                   // the base table = the D1 enemies
        public List<EmpireDefenseDifficulty> Difficulties = new List<EmpireDefenseDifficulty>();

        public int PadCount => LaneCount * PadsPerLane;
        public float WaveStart(int wave) => wave * WaveDurationSeconds;

        // ASSUMED speeds (units per second): fast = Castle in 9 s, normal 12 s, heavy 15 s, boss 17 s (so the slowest enemy of wave 5, spawned at 72 s, still reaches the Castle before the 90 s timer)
        public static float SpeedFor(EnemyKind kind, bool fast, float laneLength) => laneLength / (fast ? 9f : kind == EnemyKind.Normal ? 12f : kind == EnemyKind.Heavy ? 15f : 17f);

        public static int LeakFor(EnemyKind kind) => kind == EnemyKind.Boss ? 4 : kind == EnemyKind.Heavy ? 2 : 1;

        /// <summary>The spec as data (sections 4 and 5) with the P2610 tuning: the spec HP multipliers (D1 1.0/1.0/1.25/1.5/1.75, D2 1.1/1.2/1.4/1.7/2.0, D3 1.2/1.4/1.6/1.9/2.2) are scaled x2.0 (D1), x3.36 (D2) and x3.5 (D3), and the clock is 120 s. Extra enemies of D2 / D3 are ASSUMED (the spec gives only their counts); everything else is the spec table.</summary>
        public static EmpireDefenseConfig Default()
        {
            var c = new EmpireDefenseConfig();
            const int F = 0, M = 1, B = 2; float L = c.LaneLength;
            EmpireDefenseWaveEnemy E(int wave, string id, int lane)
            {
                bool harpy = id == "mountain_harpy";
                EnemyKind kind = id == "cyclops" ? EnemyKind.Boss : (id == "ogre" || id == "minotaur") ? EnemyKind.Heavy : EnemyKind.Normal;      // ASSUMED mapping of the spec's three leak classes onto the card ids
                return new EmpireDefenseWaveEnemy(wave, wave * c.WaveDurationSeconds, id, lane, SpeedFor(kind, harpy, L), kind, LeakFor(kind));
            }
            c.Waves.AddRange(new[]
            {
                E(0, "mountain_harpy", F), E(0, "mountain_harpy", M), E(0, "mountain_harpy", B),
                E(1, "butcher", F), E(1, "butcher", M), E(1, "cursed_soldier", B),
                E(2, "ogre", F), E(2, "butcher", M), E(2, "cursed_soldier", B), E(2, "mountain_harpy", M),
                E(3, "ogre", F), E(3, "ogre", B), E(3, "cursed_soldier", M), E(3, "butcher", M), E(3, "mountain_harpy", B),
                E(4, "cyclops", F), E(4, "minotaur", F), E(4, "ogre", M), E(4, "butcher", M), E(4, "butcher", B), E(4, "cursed_soldier", B),
            });
            c.Difficulties.Add(new EmpireDefenseDifficulty { Id = "D1", WaveHpMultipliers = new[] { 2.0f, 2.0f, 2.5f, 3.0f, 3.5f }, EnemyCounts = new[] { 3, 3, 4, 5, 6 }, IntegrityTarget = 14, FirstClearReward = new EmpireDefenseReward(100, 50, 0) });
            var d2 = new EmpireDefenseDifficulty { Id = "D2", WaveHpMultipliers = new[] { 3.70f, 4.03f, 4.70f, 5.71f, 6.72f }, EnemyCounts = new[] { 3, 4, 5, 6, 6 }, IntegrityTarget = 10, FirstClearReward = new EmpireDefenseReward(150, 75, 0) };
            d2.ExtraEnemies.AddRange(new[] { E(1, "cursed_soldier", F), E(2, "cursed_soldier", F), E(3, "butcher", F) });
            var d3 = new EmpireDefenseDifficulty { Id = "D3", WaveHpMultipliers = new[] { 4.20f, 4.90f, 5.60f, 6.65f, 7.70f }, EnemyCounts = new[] { 4, 4, 6, 6, 7 }, IntegrityTarget = 6, FirstClearReward = new EmpireDefenseReward(200, 100, 0) };
            d3.ExtraEnemies.AddRange(new[] { E(0, "mountain_harpy", M), E(1, "cursed_soldier", F), E(2, "cursed_soldier", F), E(2, "butcher", B), E(3, "butcher", F), E(4, "ogre", F) });
            c.Difficulties.Add(d2); c.Difficulties.Add(d3);
            return c;
        }

        /// <summary>Everything wrong with the data (empty = valid): five waves with enemies, six pads, three lanes, known difficulty counts matching their enemy lists, positive numbers.</summary>
        public IReadOnlyList<string> Validate(Func<string, bool> cardExists)
        {
            var p = new List<string>();
            if (WaveCount != 5) p.Add("WaveCount must be 5"); if (LaneCount != 3) p.Add("LaneCount must be 3"); if (PadsPerLane != 2 || PadCount != 6) p.Add("six pads (3 lanes x 2) required");
            if (PadPositions == null || PadPositions.Length != PadsPerLane) p.Add("PadPositions must have one entry per pad of a lane");
            if (RangeSegmentsByLane == null || RangeSegmentsByLane.Length != LaneCount) p.Add("RangeSegmentsByLane must have one entry per lane");
            if (DurationSeconds < WaveCount * WaveDurationSeconds - 0.001f) p.Add("DurationSeconds must be at least WaveCount x WaveDurationSeconds (the last wave must have time to arrive)");
            if (Difficulties.Count < 3) p.Add("three difficulties (D1-D3) required");
            for (int w = 0; w < WaveCount; w++) if (!Waves.Exists(e => e.Wave == w)) p.Add("wave " + w + " has no enemy");
            foreach (EmpireDefenseWaveEnemy e in AllEnemies())
            {
                if (e.Lane < 0 || e.Lane >= LaneCount) p.Add("enemy " + e.CardId + " lane " + e.Lane + " out of range");
                if (Math.Abs(e.SpawnTimeSeconds - e.Wave * WaveDurationSeconds) > 0.001f) p.Add("enemy " + e.CardId + " spawn time does not match its wave");
                if (e.Speed <= 0f) p.Add("enemy " + e.CardId + " has no speed");
                if (e.LeakDamage != LeakFor(e.Kind)) p.Add("enemy " + e.CardId + " leak damage " + e.LeakDamage + " does not match its kind");
                if (cardExists != null && !cardExists(e.CardId)) p.Add("enemy card id " + e.CardId + " is missing from the card data");
            }
            foreach (EmpireDefenseDifficulty d in Difficulties)
            {
                if (d.WaveHpMultipliers == null || d.WaveHpMultipliers.Length != WaveCount) p.Add(d.Id + ": five HP multipliers required");
                else for (int w = 0; w < WaveCount; w++) { int n = EnemiesOf(Difficulties.IndexOf(d)).FindAll(e => e.Wave == w).Count; if (d.EnemyCounts == null || d.EnemyCounts[w] != n) p.Add(d.Id + " wave " + w + ": declared " + (d.EnemyCounts == null ? -1 : d.EnemyCounts[w]) + " enemies but the data has " + n); }
            }
            return p;
        }

        public IEnumerable<EmpireDefenseWaveEnemy> AllEnemies() { foreach (var e in Waves) yield return e; foreach (var d in Difficulties) foreach (var e in d.ExtraEnemies) yield return e; }

        /// <summary>The enemies of a difficulty in spawn order: the base table plus that difficulty's extras (a stable order: wave, then table order).</summary>
        public List<EmpireDefenseWaveEnemy> EnemiesOf(int difficulty)
        {
            var list = new List<EmpireDefenseWaveEnemy>(Waves);
            if (difficulty >= 0 && difficulty < Difficulties.Count) list.AddRange(Difficulties[difficulty].ExtraEnemies);
            var ordered = new List<EmpireDefenseWaveEnemy>(); for (int w = 0; w < WaveCount; w++) ordered.AddRange(list.FindAll(e => e.Wave == w));
            return ordered;
        }
    }
}

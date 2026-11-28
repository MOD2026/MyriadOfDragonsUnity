using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MyriadOfDragons.EmpireDefense
{
    public enum EmpireDefenseOutcome { Running = 0, Won = 1, Lost = 2 }

    /// <summary>"Place the card at this hand index on this pad": lane 0 Front / 1 Middle / 2 Back, pad 0 (left, near the Castle) or 1.</summary>
    public readonly struct EmpireDefensePlace
    {
        public readonly int HandIndex, Lane, Pad;
        public EmpireDefensePlace(int handIndex, int lane, int pad) { HandIndex = handIndex; Lane = lane; Pad = pad; }
    }

    public sealed class EmpireDefenseTower
    {
        public int Lane, Pad, Hp, Attack; public double X, Cooldown, Range; public EmpireCardStat Card;
    }

    public sealed class EmpireDefenseEnemy
    {
        public int Index, Wave, Lane, Hp, MaxHp, Attack, LeakDamage; public double X, Speed, SpawnTime, Cooldown; public string CardId; public EnemyKind Kind; public EmpireDefenseTower Engaged; public bool Spawned, Leaked;
    }

    public readonly struct EmpireDefenseStep
    {
        public readonly int Rejected; public readonly EmpireDefenseOutcome Outcome;
        public EmpireDefenseStep(int rejected, EmpireDefenseOutcome outcome) { Rejected = rejected; Outcome = outcome; }
    }

    /// <summary>
    /// The deterministic core of Empire Defense (BS P2603 + CC14 amendments): plain C#, no MonoBehaviour, no clock, no UnityEngine. State plus <see cref="Step"/> (fixed internal steps of <see cref="EmpireDefenseConfig.FixedStepSeconds"/>, so the same seed and the same actions at the
    /// same times give the identical <see cref="Transcript"/>). Rewards are DATA (<see cref="RewardFor"/>); nothing is applied here.
    /// Order inside one fixed step: spawns, Resource regeneration, towers fire (lane, pad order), enemies walk / attack (spawn order), then dead towers and enemies are removed, leaks are counted and the outcome is checked.
    /// </summary>
    public sealed class EmpireDefenseCore
    {
        private readonly EmpireDefenseConfig _cfg; private readonly int _difficulty; private readonly double _dt;
        private readonly EmpireDefenseTower[,] _pads; private readonly List<EmpireDefenseEnemy> _enemies = new List<EmpireDefenseEnemy>();
        private readonly List<EmpireCardStat> _hand = new List<EmpireCardStat>(), _draw = new List<EmpireCardStat>(), _discard = new List<EmpireCardStat>();
        private readonly List<string> _transcript = new List<string>(); private ulong _rng; private long _tick; private double _carry, _regen; private int _spawnCursor;
        private readonly List<EmpireDefenseEnemy> _spawnOrder = new List<EmpireDefenseEnemy>();

        public double Time => _tick * _dt;
        public int Resource { get; private set; }
        public int Integrity { get; private set; }
        public EmpireDefenseOutcome Outcome { get; private set; }
        public int RejectedActions { get; private set; }
        public int LeaksNormal { get; private set; }
        public int LeaksHeavy { get; private set; }
        public int LeaksBoss { get; private set; }
        public int EnemiesKilled { get; private set; }
        public int TowersLost { get; private set; }
        public IReadOnlyList<EmpireCardStat> Hand => _hand;
        public IReadOnlyList<string> Transcript => _transcript;
        public IReadOnlyList<EmpireDefenseEnemy> Enemies => _enemies;
        public int EnemiesAliveAtEnd { get; private set; }
        public EmpireDefenseTower TowerAt(int lane, int pad) => _pads[lane, pad];
        public int Wave => Math.Min(_cfg.WaveCount - 1, (int)(Time / _cfg.WaveDurationSeconds));
        public int TowerCount { get { int n = 0; foreach (var t in _pads) if (t != null) n++; return n; } }
        public EmpireDefenseConfig Config => _cfg;

        public EmpireDefenseCore(EmpireDefenseConfig cfg, int difficulty, IReadOnlyList<EmpireCardStat> deck, Func<string, EmpireCardStat> enemyCards, int seed)
        {
            _cfg = cfg ?? throw new ArgumentNullException(nameof(cfg)); _difficulty = Math.Max(0, Math.Min(cfg.Difficulties.Count - 1, difficulty)); _dt = Math.Round((double)cfg.FixedStepSeconds, 6);
            _pads = new EmpireDefenseTower[cfg.LaneCount, cfg.PadsPerLane];
            Resource = cfg.StartingResource; Integrity = cfg.StartingIntegrity; Outcome = EmpireDefenseOutcome.Running;
            _rng = (ulong)(uint)seed * 6364136223846793005UL + 1442695040888963407UL; if (_rng == 0) _rng = 88172645463325252UL;
            // the enemies: the base table plus the difficulty's extras; spawn time = wave start + 0.8 s per earlier enemy of the same wave and lane
            EmpireDefenseDifficulty diff = cfg.Difficulties[_difficulty]; var laneCount = new Dictionary<long, int>(); int idx = 0;
            foreach (EmpireDefenseWaveEnemy w in cfg.EnemiesOf(_difficulty))
            {
                long key = (long)w.Wave * 16 + w.Lane; laneCount.TryGetValue(key, out int before); laneCount[key] = before + 1;
                EmpireCardStat c = enemyCards(w.CardId); float mult = diff.WaveHpMultipliers[w.Wave];
                var e = new EmpireDefenseEnemy
                {
                    Index = idx++, Wave = w.Wave, Lane = w.Lane, CardId = w.CardId, Kind = w.Kind, LeakDamage = w.LeakDamage, Speed = w.Speed, Attack = Math.Max(1, (int)Math.Round(c.Attack * cfg.EnemyAttackMultiplier, MidpointRounding.AwayFromZero)), X = cfg.LaneLength,
                    SpawnTime = Math.Round((double)w.SpawnTimeSeconds + before * (double)cfg.SpawnSpacingSeconds, 6), MaxHp = Math.Max(1, (int)Math.Round(c.Health * mult, MidpointRounding.AwayFromZero)),
                };
                e.Hp = e.MaxHp; _spawnOrder.Add(e);
            }
            _spawnOrder.Sort((a, b) => { int t = a.SpawnTime.CompareTo(b.SpawnTime); return t != 0 ? t : a.Index.CompareTo(b.Index); });
            // the deck: shuffled with the seed; the first cards form the hand
            foreach (EmpireCardStat c in deck) _draw.Add(c);
            Shuffle(_draw);
            for (int i = 0; i < cfg.HandSize; i++) DrawOne();
            Log("start seed=" + seed + " difficulty=" + diff.Id + " deck=" + deck.Count);
        }

        // ---------------- public API ----------------

        /// <summary>Applies the actions (at the current time, in order), then advances the run by <paramref name="deltaSeconds"/> in fixed steps. Illegal actions change nothing and are counted in <see cref="RejectedActions"/>.</summary>
        public EmpireDefenseStep Step(float deltaSeconds, IReadOnlyList<EmpireDefensePlace> actions = null)
        {
            int rejected = 0;
            if (Outcome == EmpireDefenseOutcome.Running && actions != null) foreach (EmpireDefensePlace a in actions) if (!TryPlace(a)) rejected++;
            RejectedActions += rejected;
            if (Outcome != EmpireDefenseOutcome.Running || deltaSeconds <= 0f) return new EmpireDefenseStep(rejected, Outcome);
            _carry += deltaSeconds; int n = (int)Math.Floor(_carry / _dt + 1e-6); _carry -= n * _dt;
            for (int i = 0; i < n && Outcome == EmpireDefenseOutcome.Running; i++) Tick();
            return new EmpireDefenseStep(rejected, Outcome);
        }

        /// <summary>True when the pad exists and holds no tower.</summary>
        public bool PadEmpty(int lane, int pad) => lane >= 0 && lane < _cfg.LaneCount && pad >= 0 && pad < _cfg.PadsPerLane && _pads[lane, pad] == null;

        /// <summary>The first-clear reward of a finished run (DATA only, never applied here): the difficulty's reward when the run was WON and the difficulty was never cleared before; zero for a repeat clear, a loss or a run still going.</summary>
        public static EmpireDefenseReward RewardFor(EmpireDefenseConfig cfg, int difficulty, EmpireDefenseOutcome outcome, bool alreadyCleared)
        {
            if (outcome != EmpireDefenseOutcome.Won || difficulty < 0 || difficulty >= cfg.Difficulties.Count) return default;
            if (cfg.RewardsFirstClearOnly && alreadyCleared) return default;
            return cfg.Difficulties[difficulty].FirstClearReward;
        }

        public string Digest()
        {
            var sb = new StringBuilder();
            sb.Append(Time.ToString("0.000", CultureInfo.InvariantCulture)).Append("|r").Append(Resource).Append("|i").Append(Integrity).Append("|").Append(Outcome);
            foreach (var t in _pads) if (t != null) sb.Append("|T").Append(t.Lane).Append(t.Pad).Append(':').Append(t.Card.Id).Append(':').Append(t.Hp);
            foreach (var e in _enemies) if (e.Spawned && e.Hp > 0) sb.Append("|E").Append(e.Index).Append(':').Append(e.Hp).Append(':').Append(e.X.ToString("0.00", CultureInfo.InvariantCulture));
            foreach (var h in _hand) sb.Append("|H").Append(h.Id);
            return sb.ToString();
        }

        // ---------------- internals ----------------

        private void Log(string text) => _transcript.Add(Time.ToString("0.00", CultureInfo.InvariantCulture) + " " + text);

        private ulong Next() { _rng ^= _rng << 13; _rng ^= _rng >> 7; _rng ^= _rng << 17; return _rng; }

        private void Shuffle(List<EmpireCardStat> list)
        {
            for (int i = list.Count - 1; i > 0; i--) { int j = (int)(Next() % (ulong)(i + 1)); EmpireCardStat tmp = list[i]; list[i] = list[j]; list[j] = tmp; }
        }

        private void DrawOne()
        {
            if (_draw.Count == 0 && _discard.Count > 0) { _draw.AddRange(_discard); _discard.Clear(); Shuffle(_draw); }
            if (_draw.Count == 0) return;
            _hand.Add(_draw[0]); _draw.RemoveAt(0);
        }

        private bool TryPlace(EmpireDefensePlace a)
        {
            if (a.HandIndex < 0 || a.HandIndex >= _hand.Count || !PadEmpty(a.Lane, a.Pad)) return false;
            EmpireCardStat c = _hand[a.HandIndex]; if (c.Cost > Resource) return false;
            Resource -= c.Cost; _hand.RemoveAt(a.HandIndex);
            var t = new EmpireDefenseTower
            {
                Lane = a.Lane, Pad = a.Pad, Card = c, Attack = c.Attack, Hp = Math.Max(1, (int)Math.Round(c.Health * _cfg.TowerHealthMultiplier, MidpointRounding.AwayFromZero)), X = _cfg.PadPositions[a.Pad], Cooldown = 0,
                Range = _cfg.RangeSegmentsByLane[a.Lane] * _cfg.SegmentLength,
            };
            _pads[a.Lane, a.Pad] = t; DrawOne();
            Log("place " + c.Id + " lane" + a.Lane + " pad" + a.Pad + " cost" + c.Cost + " res" + Resource);
            return true;
        }

        private void Tick()
        {
            double t = _tick * _dt;
            // 1 spawns
            while (_spawnCursor < _spawnOrder.Count && _spawnOrder[_spawnCursor].SpawnTime <= t + 1e-9)
            {
                EmpireDefenseEnemy e = _spawnOrder[_spawnCursor++]; e.Spawned = true; _enemies.Add(e);
                Log("spawn #" + e.Index + " " + e.CardId + " lane" + e.Lane + " hp" + e.Hp + " wave" + e.Wave);
            }
            // 2 Resource
            _regen += _dt; while (_regen >= _cfg.ResourceRegenSeconds - 1e-9) { _regen -= _cfg.ResourceRegenSeconds; Resource = Math.Min(_cfg.ResourceCap, Resource + 1); }
            // 3 towers fire
            for (int lane = 0; lane < _cfg.LaneCount; lane++)
                for (int pad = 0; pad < _cfg.PadsPerLane; pad++)
                {
                    EmpireDefenseTower tw = _pads[lane, pad]; if (tw == null) continue;
                    tw.Cooldown = Math.Max(0, tw.Cooldown - _dt); if (tw.Cooldown > 1e-9) continue;
                    EmpireDefenseEnemy best = null; double bestD = 0;
                    foreach (EmpireDefenseEnemy e in _enemies)
                    {
                        if (e.Lane != lane || e.Hp <= 0 || e.Leaked) continue;
                        double d = Math.Abs(e.X - tw.X); if (d > tw.Range + 1e-9) continue;
                        if (best == null || d < bestD - 1e-9 || (Math.Abs(d - bestD) <= 1e-9 && e.Index < best.Index)) { best = e; bestD = d; }
                    }
                    if (best == null) continue;
                    best.Hp -= tw.Attack; tw.Cooldown = _cfg.TowerAttackIntervalSeconds;
                }
            // 4 enemies walk / attack
            foreach (EmpireDefenseEnemy e in _enemies)
            {
                if (e.Hp <= 0 || e.Leaked) continue;
                if (e.Engaged != null && e.Engaged.Hp <= 0) e.Engaged = null;
                e.Cooldown = Math.Max(0, e.Cooldown - _dt);
                if (e.Engaged != null)
                {
                    if (e.Cooldown <= 1e-9) { e.Engaged.Hp -= e.Attack; e.Cooldown = _cfg.EnemyAttackIntervalSeconds; }
                    continue;
                }
                double oldX = e.X, newX = oldX - e.Speed * _dt; EmpireDefenseTower block = null;
                for (int pad = 0; pad < _cfg.PadsPerLane; pad++)
                {
                    EmpireDefenseTower tw = _pads[e.Lane, pad]; if (tw == null || tw.Hp <= 0 || tw.X > oldX + 1e-9) continue;
                    if (newX <= tw.X + _cfg.ContactDistance + 1e-9 && (block == null || tw.X > block.X)) block = tw;
                }
                if (block != null)
                {
                    e.X = Math.Min(oldX, block.X + _cfg.ContactDistance); e.Engaged = block;
                    if (e.Cooldown <= 1e-9) { block.Hp -= e.Attack; e.Cooldown = _cfg.EnemyAttackIntervalSeconds; }
                    continue;
                }
                e.X = newX;
                if (e.X <= 0)
                {
                    e.Leaked = true; Integrity -= e.LeakDamage;
                    if (e.Kind == EnemyKind.Boss) LeaksBoss++; else if (e.Kind == EnemyKind.Heavy) LeaksHeavy++; else LeaksNormal++;
                    Log("leak #" + e.Index + " " + e.CardId + " -" + e.LeakDamage + " integrity" + Integrity);
                }
            }
            // 5 removals
            for (int lane = 0; lane < _cfg.LaneCount; lane++)
                for (int pad = 0; pad < _cfg.PadsPerLane; pad++)
                {
                    EmpireDefenseTower tw = _pads[lane, pad];
                    if (tw != null && tw.Hp <= 0) { _pads[lane, pad] = null; _discard.Add(tw.Card); TowersLost++; Log("tower down " + tw.Card.Id + " lane" + lane + " pad" + pad); }
                }
            foreach (EmpireDefenseEnemy e in _enemies) if (e.Hp <= 0 && !e.Leaked && e.Spawned) { EnemiesKilled++; Log("kill #" + e.Index + " " + e.CardId); }
            _enemies.RemoveAll(e => e.Hp <= 0 || e.Leaked);
            _tick++;
            // 6 outcome
            double now = _tick * _dt;
            if (Integrity <= 0) { Integrity = Math.Max(0, Integrity); Finish(EmpireDefenseOutcome.Lost, "integrity 0"); return; }
            bool allSpawned = _spawnCursor >= _spawnOrder.Count;
            if (allSpawned && _enemies.Count == 0) { Finish(EmpireDefenseOutcome.Won, "all five waves cleared"); return; }
            if (now >= _cfg.DurationSeconds - 1e-9) { if (_cfg.TimeoutWinsIfIntegrityRemains) Finish(EmpireDefenseOutcome.Won, "survived to the timer with Integrity left"); else Finish(EmpireDefenseOutcome.Lost, "timer ended before wave 5 was cleared"); }
        }

        private void Finish(EmpireDefenseOutcome outcome, string why) { Outcome = outcome; EnemiesAliveAtEnd = _enemies.Count + (_spawnOrder.Count - _spawnCursor); Log("end " + outcome + " (" + why + ") integrity" + Integrity); _transcript.Add("digest " + Digest()); }
    }
}

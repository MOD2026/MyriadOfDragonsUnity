using System;
using System.Collections.Generic;
using MyriadOfDragons.Cards;
using UnityEngine;

namespace MyriadOfDragons.Battle
{
    /// <summary>One authored arrival: a card id and the lanes it prefers, in order (empty = Front, Middle, Back).</summary>
    public sealed class TrickleArrivalDef { public string CardId; public Lane[] LanePreference = Array.Empty<Lane>(); }

    /// <summary>The cards that arrive at one clash boundary (authored order is the arrival order).</summary>
    public sealed class TrickleWaveDef { public int Clash; public TrickleArrivalDef[] Arrivals = Array.Empty<TrickleArrivalDef>(); }

    /// <summary>
    /// CR-1988 (P2031): a boss's SECOND WAVE: a second board (the 5 start units, then +2 and +2 on its own clash count) that begins only after the first wave is cleared. Its clashes count from the clash it starts at (1 = the clash after the start).
    /// </summary>
    public sealed class TrickleSecondWave { public TrickleArrivalDef[] Start = Array.Empty<TrickleArrivalDef>(); public TrickleWaveDef[] Waves = Array.Empty<TrickleWaveDef>(); }

    /// <summary>The enemy reinforcement schedule of one stage. Empty (no waves) = today's behaviour.</summary>
    public sealed class TrickleSchedule
    {
        public string StageId = string.Empty; public TrickleWaveDef[] Waves = Array.Empty<TrickleWaveDef>();
        /// <summary>The boss second wave (null = none).</summary>
        public TrickleSecondWave Second;
        public bool IsEmpty => Waves == null || Waves.Length == 0;
    }

    public sealed class PendingArrival { public Card Card; public Lane[] Preference; public int DueClash; }

    /// <summary>Mutable progress of one match through its schedule (reset in StartMatch).</summary>
    public sealed class TrickleState { public int NextWave; public List<PendingArrival> Deferred = new List<PendingArrival>(); public int Applied, Dropped; /** CR-1988 (P2031): the clash the second wave started at (0 = not started), and its next wave. */ public int SecondStart, NextSecondWave; }

    public readonly struct TrickleArrival { public readonly Card Card; public readonly Lane Lane; public TrickleArrival(Card card, Lane lane) { Card = card; Lane = lane; } }

    /// <summary>
    /// CR-1988 (ruleset r6): the enemy trickle. Pure and deterministic (no random, no clock): given the schedule, the state, the clash and the room on the board, which cards arrive in which lane. The controller applies the result (BattleController.ArriveEnemyUnit); nothing here touches a board.
    /// Locked rule (CC14): start 5 cards, +2 at clash 4, +2 at clash 8; a boss has a second wave; at most 3 arrivals per wave.
    /// </summary>
    public static class EnemyTrickle
    {
        public const int MaxArrivalsPerWave = 3, DefaultMaxDeferClashes = 3, MaxWavesNonBoss = 2, MaxWavesBoss = 2, MaxSecondStart = 5;      // locked: +2 before clash 4 and +2 before clash 8 on every stage; a boss adds a SECOND WAVE (its own 5 start units and its own +2 and +2) in its own block
        private static readonly Lane[] DefaultOrder = { Lane.Front, Lane.Middle, Lane.Back };

        [Serializable] private class ArrivalJson { public string cardId; public string[] lanes; }
        [Serializable] private class WaveJson { public int clash; public ArrivalJson[] arrivals; }
        [Serializable] private class SecondJson { public ArrivalJson[] start; public WaveJson[] waves; }
        [Serializable] private class StageJson { public string stageId; public WaveJson[] waves; public SecondJson second; }
        [Serializable] private class FileJson { public StageJson[] stages; }

        private static FileJson _file; private static bool _fileLoaded;

        /// <summary>Parses one stage entry's JSON; null, empty or malformed text gives an empty schedule, never throws.</summary>
        public static TrickleSchedule Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new TrickleSchedule();
            try { return FromJson(JsonUtility.FromJson<StageJson>(json)); } catch (Exception) { return new TrickleSchedule(); }
        }

        /// <summary>The schedule of a stage from Config/enemy_trickle.json (loaded once); a missing file or an unlisted stage gives an empty schedule.</summary>
        public static TrickleSchedule ForStage(string stageId) => BattleV2Config.TransformSchedule(stageId, ForStageShipped(stageId));      // P2496: under the V2 geometry the frozen band replaces the waves (null-safe: the shipped schedule otherwise)
        private static TrickleSchedule ForStageShipped(string stageId)
        {
            if (string.IsNullOrEmpty(stageId)) return new TrickleSchedule();
            FileJson f = LoadFile();
            if (f == null || f.stages == null) return new TrickleSchedule();
            foreach (StageJson s in f.stages) if (s != null && string.Equals(s.stageId, stageId, StringComparison.Ordinal)) return FromJson(s);
            return new TrickleSchedule();
        }

        /// <summary>Every stage id listed in the config (for the data test).</summary>
        public static IReadOnlyList<string> ListedStages()
        {
            var l = new List<string>(); FileJson f = LoadFile();
            if (f != null && f.stages != null) foreach (StageJson s in f.stages) if (s != null) l.Add(s.stageId);
            return l;
        }

        public static void ResetCacheForTests() { _file = null; _fileLoaded = false; }
        public static void SetFileTextForTests(string json)
        {
            _fileLoaded = true;
            try { _file = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<FileJson>(json); } catch (Exception) { _file = null; }
        }

        private static FileJson LoadFile()
        {
            if (_fileLoaded) return _file;
            _fileLoaded = true;
            try { TextAsset t = Resources.Load<TextAsset>("Config/enemy_trickle"); _file = t == null ? null : JsonUtility.FromJson<FileJson>(t.text); } catch (Exception) { _file = null; }
            return _file;
        }

        private static TrickleSchedule FromJson(StageJson s)
        {
            var r = new TrickleSchedule();
            if (s == null) return r;
            r.StageId = s.stageId ?? string.Empty;
            r.Waves = WavesFrom(s.waves);
            if (s.second != null && (s.second.start != null || s.second.waves != null)) r.Second = new TrickleSecondWave { Start = ArrivalsFrom(s.second.start), Waves = WavesFrom(s.second.waves) };
            return r;
        }

        private static TrickleArrivalDef[] ArrivalsFrom(ArrivalJson[] src)
        {
            var arrivals = new List<TrickleArrivalDef>();
            if (src != null)
                foreach (ArrivalJson a in src)
                {
                    if (a == null) continue;
                    var lanes = new List<Lane>();
                    if (a.lanes != null) foreach (string ln in a.lanes) if (Enum.TryParse(ln, true, out Lane lane) && !lanes.Contains(lane)) lanes.Add(lane);
                    arrivals.Add(new TrickleArrivalDef { CardId = a.cardId, LanePreference = lanes.ToArray() });
                }
            return arrivals.ToArray();
        }

        private static TrickleWaveDef[] WavesFrom(WaveJson[] src)
        {
            var waves = new List<TrickleWaveDef>();
            if (src != null) foreach (WaveJson w in src) if (w != null) waves.Add(new TrickleWaveDef { Clash = w.clash, Arrivals = ArrivalsFrom(w.arrivals) });
            return waves.ToArray();
        }

        public static int TotalArrivals(TrickleSchedule s)
        {
            int n = 0;
            if (s != null && s.Waves != null) foreach (TrickleWaveDef w in s.Waves) n += w != null && w.Arrivals != null ? w.Arrivals.Length : 0;
            if (s != null && s.Second != null) { n += s.Second.Start != null ? s.Second.Start.Length : 0; if (s.Second.Waves != null) foreach (TrickleWaveDef w in s.Second.Waves) n += w != null && w.Arrivals != null ? w.Arrivals.Length : 0; }
            return n;
        }

        public static TrickleState NewState() => new TrickleState();

        /// <summary>The problems of a schedule (empty = valid): wave count per stage kind, clashes strictly increasing and inside the cap, at most 3 arrivals per wave, known card ids.</summary>
        public static IReadOnlyList<string> Validate(TrickleSchedule s, bool isBoss, int hardCap, Func<string, bool> cardExists) => Validate(s, isBoss, hardCap, cardExists, -1);

        /// <summary>P2496: the same checks with an explicit wave limit (the frozen Battle V2 schedules have 4 to 8 waves: <paramref name="maxWavesOverride"/> of the band); -1 keeps the locked rule (2 waves, boss 2).</summary>
        public static IReadOnlyList<string> Validate(TrickleSchedule s, bool isBoss, int hardCap, Func<string, bool> cardExists, int maxWavesOverride)
        {
            var p = new List<string>();
            if (s == null || s.IsEmpty) return p;
            if (s.Second != null)
            {
                if (!isBoss) p.Add(s.StageId + ": a second wave on a non-boss stage");
                int ns = s.Second.Start == null ? 0 : s.Second.Start.Length;
                if (ns < 1 || ns > MaxSecondStart) p.Add(s.StageId + ": the second wave starts with " + ns + " units, 1 to " + MaxSecondStart);
                if (s.Second.Start != null) foreach (TrickleArrivalDef a in s.Second.Start) if (a == null || string.IsNullOrEmpty(a.CardId) || (cardExists != null && !cardExists(a.CardId))) p.Add(s.StageId + ": unknown second-wave start card " + (a == null ? "null" : a.CardId));
                p.AddRange(ValidateWaves(s.StageId + " (second wave)", s.Second.Waves, MaxWavesBoss, hardCap, cardExists));
            }
            int maxWaves = maxWavesOverride >= 0 ? maxWavesOverride : isBoss ? MaxWavesBoss : MaxWavesNonBoss;
            if (s.Waves.Length > maxWaves) p.Add(s.StageId + ": " + s.Waves.Length + " waves, at most " + maxWaves + (isBoss ? " for a boss" : " for a non-boss stage"));
            int last = 0;
            foreach (TrickleWaveDef w in s.Waves)
            {
                if (w == null) { p.Add(s.StageId + ": a wave is missing"); continue; }
                if (w.Clash <= last) p.Add(s.StageId + ": wave clash " + w.Clash + " is not after " + last);
                if (w.Clash < 1 || w.Clash > hardCap) p.Add(s.StageId + ": wave clash " + w.Clash + " is outside 1.." + hardCap);
                last = Math.Max(last, w.Clash);
                int n = w.Arrivals == null ? 0 : w.Arrivals.Length;
                if (n == 0) p.Add(s.StageId + ": the wave at clash " + w.Clash + " has no arrival");
                if (n > MaxArrivalsPerWave) p.Add(s.StageId + ": the wave at clash " + w.Clash + " has " + n + " arrivals, at most " + MaxArrivalsPerWave);
                if (w.Arrivals != null)
                    foreach (TrickleArrivalDef a in w.Arrivals)
                        if (a == null || string.IsNullOrEmpty(a.CardId) || (cardExists != null && !cardExists(a.CardId))) p.Add(s.StageId + ": unknown card id " + (a == null ? "null" : a.CardId));
            }
            return p;
        }


        private static List<string> ValidateWaves(string label, TrickleWaveDef[] waves, int maxWaves, int hardCap, Func<string, bool> cardExists)
        {
            var p = new List<string>();
            if (waves == null) return p;
            if (waves.Length > maxWaves) p.Add(label + ": " + waves.Length + " waves, at most " + maxWaves);
            int last = 0;
            foreach (TrickleWaveDef w in waves)
            {
                if (w == null) { p.Add(label + ": a wave is missing"); continue; }
                if (w.Clash <= last) p.Add(label + ": wave clash " + w.Clash + " is not after " + last);
                if (w.Clash < 1 || w.Clash > hardCap) p.Add(label + ": wave clash " + w.Clash + " is outside 1.." + hardCap);
                last = Math.Max(last, w.Clash);
                int n = w.Arrivals == null ? 0 : w.Arrivals.Length;
                if (n == 0) p.Add(label + ": the wave at clash " + w.Clash + " has no arrival");
                if (n > MaxArrivalsPerWave) p.Add(label + ": the wave at clash " + w.Clash + " has " + n + " arrivals, at most " + MaxArrivalsPerWave);
                if (w.Arrivals != null) foreach (TrickleArrivalDef a in w.Arrivals) if (a == null || string.IsNullOrEmpty(a.CardId) || (cardExists != null && !cardExists(a.CardId))) p.Add(label + ": unknown card id " + (a == null ? "null" : a.CardId));
            }
            return p;
        }

        /// <summary>
        /// One clash boundary (<paramref name="tick"/> = the clash number about to resolve). Deferred arrivals (no room earlier) are tried first, in order; then the wave authored for exactly this clash. A card takes the first preferred lane with room
        /// (default order Front, Middle, Back); if none has room it is deferred to the next clash and dropped (counted) after <paramref name="maxDeferClashes"/> clashes. <paramref name="hasRoom"/>(lane, slots) says whether the lane can take that many
        /// slots; Step adds the slots it already placed in the same call, so the caller needs no board change between results. Mutates only <paramref name="st"/>.
        /// </summary>
        public static IReadOnlyList<TrickleArrival> Step(TrickleSchedule s, TrickleState st, int tick, Func<string, Card> resolveCard, Func<Lane, int, bool> hasRoom, int maxDeferClashes, bool enemyBoardCleared = false)
        {
            var result = new List<TrickleArrival>();
            if (st == null) return result;
            var extra = new Dictionary<Lane, int>();
            bool TryPlace(Card card, Lane[] pref)
            {
                foreach (Lane lane in (pref != null && pref.Length > 0 ? pref : DefaultOrder))
                {
                    extra.TryGetValue(lane, out int used);
                    if (!hasRoom(lane, card.SlotWeight + used)) continue;
                    extra[lane] = used + card.SlotWeight; result.Add(new TrickleArrival(card, lane)); st.Applied++; return true;
                }
                return false;
            }

            if (st.Deferred.Count > 0)
            {
                var keep = new List<PendingArrival>();
                foreach (PendingArrival d in st.Deferred)
                {
                    if (TryPlace(d.Card, d.Preference)) continue;
                    if (tick - d.DueClash >= maxDeferClashes) st.Dropped++; else keep.Add(d);
                }
                st.Deferred = keep;
            }

            if (s == null || s.IsEmpty) return result;
            void Arrive(TrickleArrivalDef a)
            {
                Card card = a == null ? null : resolveCard(a.CardId);
                if (card == null) { st.Dropped++; return; }
                if (!TryPlace(card, a.LanePreference)) st.Deferred.Add(new PendingArrival { Card = card, Preference = a.LanePreference, DueClash = tick });
            }
            while (st.NextWave < s.Waves.Length && s.Waves[st.NextWave] != null && s.Waves[st.NextWave].Clash < tick) st.NextWave++;      // a wave whose clash has passed is skipped, never replayed late
            if (st.NextWave < s.Waves.Length && s.Waves[st.NextWave] != null && s.Waves[st.NextWave].Clash == tick)
            {
                TrickleWaveDef w = s.Waves[st.NextWave++];
                if (w.Arrivals != null) foreach (TrickleArrivalDef a in w.Arrivals) Arrive(a);
            }

            // CR-1988 (P2031): the boss second wave. It starts at the first clash boundary where the first wave is DONE (every wave fired, nothing deferred, nothing placed in this call) and the enemy board is cleared;
            // its start units arrive then, and its own waves count from that clash.
            if (s.Second != null)
            {
                if (st.SecondStart == 0)
                {
                    bool firstWaveDone = st.NextWave >= s.Waves.Length && st.Deferred.Count == 0 && result.Count == 0;
                    if (firstWaveDone && enemyBoardCleared)
                    {
                        st.SecondStart = tick;
                        if (s.Second.Start != null) foreach (TrickleArrivalDef a in s.Second.Start) Arrive(a);
                    }
                }
                else if (s.Second.Waves != null)
                {
                    int rel = tick - st.SecondStart;
                    while (st.NextSecondWave < s.Second.Waves.Length && s.Second.Waves[st.NextSecondWave] != null && s.Second.Waves[st.NextSecondWave].Clash < rel) st.NextSecondWave++;
                    if (st.NextSecondWave < s.Second.Waves.Length && s.Second.Waves[st.NextSecondWave] != null && s.Second.Waves[st.NextSecondWave].Clash == rel)
                    {
                        TrickleWaveDef w2 = s.Second.Waves[st.NextSecondWave++];
                        if (w2.Arrivals != null) foreach (TrickleArrivalDef a in w2.Arrivals) Arrive(a);
                    }
                }
            }
            return result;
        }
    }
}

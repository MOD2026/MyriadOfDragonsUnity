using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using MyriadOfDragons.AI;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-76 / CR-80: ANALYSIS-ONLY fixture for the starter evolution candidates. It drives the REAL combat code (BattleController, LaneBattleResolver, SimpleAIOpponent) like
    /// <see cref="BalanceSimulationTests"/>; no external model. Every test is [Explicit]: running needs the owner's explicit permission (the owner authorised exactly two runs in CR-80:
    /// table B, then table A).
    ///
    /// CANDIDATE TABLES (data for the 13 starter cards; selected by <see cref="DefaultTable"/> or by choosing the table-specific test):
    ///   Doc = the 39 rows of docs/EVOLUTION_CANDIDATES_2026-10-13.md (the original BS-21 proposal).
    ///   B   = no change at steps 1-2; step 3 = +1 to the weaker BASE axis (ATK if base ATK &lt; base HP, otherwise HP: ties go to HP).
    ///   A   = step 1 +1 HP, step 2 none, step 3 +1 ATK.
    /// An evolved card is a CLONE of the production definition; the catalogue is never modified; cost, slot weight, rarity, class and element are asserted unchanged.
    ///
    /// DETERMINISM: matches use fixed seeds. The sources of nondeterminism found in the game code were (1) PlayerBattleState.Shuffle (an unseeded System.Random) - pinned per match with
    /// SetShuffleSeedForTests; (2) BattleController.StartMatch's rngSeed (a fresh Guid unless passed) - passed explicitly. SimpleAIOpponent and the lane resolver use no randomness.
    /// UnityEngine.Random is also re-seeded per match as a precaution. Results are checked for it: the same seed twice must give the same outcome (reported as contamination otherwise).
    ///
    /// Output: handover/EVOLUTION_ANALYSIS_&lt;table&gt;_&lt;date&gt;.md and .csv.
    /// </summary>
    [Explicit("CR-80 analysis fixture - needs the owner's explicit permission to run")]
    [Category("EvolutionAnalysis")]
    public class EvolutionAnalysisSimulationTests
    {
        public const string DefaultTable = "B";
        private const int MatchesPerCell = 300;
        private const int Seed = 7621;
        private const string CandidateDoc = "docs/EVOLUTION_CANDIDATES_2026-10-13.md";
        private const int BackMinSampleState0 = 30;       // minimum (state-0) Back-slot-ticks before the Back-Energy relationship is asserted
        private const double BackEnergyTolerance = 0.25;  // 25% tolerance when it is asserted

        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            LaneBattleResolver.ResetRulesToDefault();
            PlayerBattleState.ClearShuffleSeedForTests();
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        // ---------------------------------------------------------------- candidate tables

        public struct Delta { public string CardId; public int Step; public bool IsAttack; public int Value; }

        /// <summary>The 39 rows of the original candidate doc.</summary>
        public static List<Delta> ReadDocCandidates()
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", CandidateDoc));
            Assert.IsTrue(File.Exists(path), "candidate doc missing: " + path);
            var rows = new List<Delta>();
            var rx = new Regex(@"^\|\s*(\w+)\s*\|\s*([123])\s*\|\s*(ATK_DELTA|HP_DELTA)\s*\|\s*(-?\d+)\s*\|", RegexOptions.Compiled);
            foreach (string line in File.ReadAllLines(path))
            {
                Match m = rx.Match(line);
                if (!m.Success) continue;
                rows.Add(new Delta { CardId = m.Groups[1].Value, Step = int.Parse(m.Groups[2].Value), IsAttack = m.Groups[3].Value == "ATK_DELTA", Value = int.Parse(m.Groups[4].Value) });
            }
            return rows;
        }

        /// <summary>Table A / B / Doc as rows for the given cards (the 13 starter ids).</summary>
        public static List<Delta> BuildTable(string table, IEnumerable<Card> starters)
        {
            if (table == "Doc") return ReadDocCandidates();
            var rows = new List<Delta>();
            foreach (Card c in starters)
            {
                if (table == "A")
                {
                    rows.Add(new Delta { CardId = c.Id, Step = 1, IsAttack = false, Value = 1 });
                    rows.Add(new Delta { CardId = c.Id, Step = 3, IsAttack = true, Value = 1 });
                }
                else if (table == "B")
                {
                    bool atk = c.Attack < c.Health; // the weaker base axis; ties go to HP
                    rows.Add(new Delta { CardId = c.Id, Step = 3, IsAttack = atk, Value = 1 });
                }
                else Assert.Fail("unknown table " + table);
            }
            return rows;
        }

        /// <summary>Cumulative (ATK, HP) added to a card at evolution state <paramref name="state"/>: every row with step &lt;= state, once.</summary>
        public static (int atk, int hp) Cumulative(List<Delta> rows, string cardId, int state)
        {
            int atk = 0, hp = 0;
            foreach (Delta d in rows)
            {
                if (d.CardId != cardId || d.Step > state) continue;
                if (d.IsAttack) atk += d.Value; else hp += d.Value;
            }
            return (atk, hp);
        }

        private static readonly MethodInfo CloneMethod = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly PropertyInfo AttackProp = typeof(Card).GetProperty("Attack");
        private static readonly PropertyInfo HealthProp = typeof(Card).GetProperty("BaseHealth");      // CR-1988: the authored base; Health is derived (HealthMultiplier)

        /// <summary>An evolved CLONE of a production definition (the original is never modified).</summary>
        public static Card Evolve(Card original, int atkDelta, int hpDelta)
        {
            var clone = (Card)CloneMethod.Invoke(original, null);
            AttackProp.SetValue(clone, original.Attack + atkDelta);
            HealthProp.SetValue(clone, original.BaseHealth + hpDelta);
            return clone;
        }

        // ---------------------------------------------------------------- one match

        public struct MatchRecord
        {
            public int Index, Archetype;
            public bool PlayerWon, Draw;
            public int Ticks;
            public int FirstEnemyUnitLossTick, FirstPlayerUnitLossTick;   // 0 = never (the real first-loss tick)
            public int LanesWipedEnemy, LanesWipedPlayer;
            public int OverflowToEnemy, OverflowToPlayer;                  // raw lane overflow, BEFORE the x4/x6/x8 multiplier
            public int AvatarDamageToEnemy, AvatarDamageToPlayer;          // after the multiplier, plus siege (the real Avatar HP lost)
            public int SiegeToEnemy, SiegeToPlayer;
            public int PlayerBodiesAliveEnd, EnemyBodiesAliveEnd;
            public int BackAliveTickSum, BackSlotTickSum, BackEnergy;
            public int Signature;                                          // hash of the whole outcome, for the same-seed determinism check
        }

        private MatchRecord PlayMatch(int index, List<Card> playerDeck, List<Card> enemyDeck, BattleController.MatchEconomy economy, AIArchetype enemyArchetype)
        {
            int seed = Seed + index;
            PlayerBattleState.SetShuffleSeedForTests(seed);
            UnityEngine.Random.InitState(seed);
            var go = new GameObject("EvoSimBattleController");
            _spawned.Add(go);
            BattleController controller = go.AddComponent<BattleController>();
            var rec = new MatchRecord { Index = index, Archetype = (int)enemyArchetype };

            controller.StartMatch(playerDeck, enemyDeck, economy, economy, rngSeed: seed);
            controller.DealFormationHand(controller.PlayerState);
            controller.DealFormationHand(controller.EnemyState);
            Deploy(controller, controller.PlayerState);
            SimpleAIOpponent.TakeTurn(controller, enemyArchetype);
            if (!controller.ConfirmFormation()) { Object.DestroyImmediate(go); rec.Draw = true; return rec; }

            while (controller.Phase == BattlePhase.Combat)
            {
                int enemyAliveBefore = AliveCount(controller.EnemyState), playerAliveBefore = AliveCount(controller.PlayerState);
                int pHp = controller.PlayerState.AvatarHealth, eHp = controller.EnemyState.AvatarHealth;
                TurnResolutionResult r = controller.AdvanceCombatTick();
                int tick = controller.TickCount;
                if (rec.FirstEnemyUnitLossTick == 0 && AliveCount(controller.EnemyState) < enemyAliveBefore) rec.FirstEnemyUnitLossTick = tick;
                if (rec.FirstPlayerUnitLossTick == 0 && AliveCount(controller.PlayerState) < playerAliveBefore) rec.FirstPlayerUnitLossTick = tick;
                if (r.LaneResults != null)
                    foreach (LaneClashResult lr in r.LaneResults)
                    {
                        if (lr.SideBCleared) rec.LanesWipedEnemy++;
                        if (lr.SideACleared) rec.LanesWipedPlayer++;
                        rec.OverflowToEnemy += lr.OverflowToB; rec.OverflowToPlayer += lr.OverflowToA;
                    }
                rec.SiegeToEnemy += r.SiegeDamageToSideB; rec.SiegeToPlayer += r.SiegeDamageToSideA;
                rec.AvatarDamageToEnemy += Mathf.Max(0, eHp - Mathf.Max(0, controller.EnemyState.AvatarHealth));
                rec.AvatarDamageToPlayer += Mathf.Max(0, pHp - Mathf.Max(0, controller.PlayerState.AvatarHealth));
                var back = controller.PlayerState.Lanes[Lane.Back].Cards;
                rec.BackAliveTickSum += back.Count(c => c.IsAlive);
                rec.BackSlotTickSum += Mathf.Max(1, back.Count);
                rec.BackEnergy += BattleController.BackLaneEnergy(controller.PlayerState);
            }

            rec.Ticks = controller.TickCount;
            rec.PlayerBodiesAliveEnd = AliveCount(controller.PlayerState); rec.EnemyBodiesAliveEnd = AliveCount(controller.EnemyState);
            PlayerBattleState p = controller.PlayerState, e = controller.EnemyState;
            if (e.IsDefeated && !p.IsDefeated) rec.PlayerWon = true;
            else if (p.IsDefeated && !e.IsDefeated) rec.PlayerWon = false;
            else if (p.IsDefeated && e.IsDefeated) rec.Draw = true;
            else
            {
                float pf = p.AvatarHealth / (float)Mathf.Max(1, p.MaxAvatarHealth), ef = e.AvatarHealth / (float)Mathf.Max(1, e.MaxAvatarHealth);
                if (pf > ef) rec.PlayerWon = true; else if (Mathf.Approximately(pf, ef)) rec.Draw = true;
            }
            rec.Signature = (rec.PlayerWon ? 1 : 0) * 1000003 ^ rec.Ticks * 7919 ^ rec.AvatarDamageToEnemy * 104729 ^ rec.AvatarDamageToPlayer * 15485863 ^ rec.PlayerBodiesAliveEnd * 31 ^ rec.EnemyBodiesAliveEnd * 131 ^ rec.OverflowToEnemy * 17 ^ rec.OverflowToPlayer * 19;
            Object.DestroyImmediate(go);
            return rec;
        }

        private static int AliveCount(PlayerBattleState s) => s.Lanes.Values.Sum(l => l.Cards.Count(c => c.IsAlive));

        private static void Deploy(BattleController controller, PlayerBattleState side)
        {
            bool placed = true;
            while (placed)
            {
                placed = false;
                foreach (Card card in side.Hand.OrderByDescending(c => c.Attack + c.Health).ToList())
                {
                    if (card.ResourceCost > side.Resource) continue;
                    foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                    {
                        if (!side.Lanes[lane].HasRoomFor(card)) continue;
                        if (controller.TryPlayCard(side, card, lane)) { placed = true; break; }
                    }
                    if (placed) break;
                }
            }
        }

        // ---------------------------------------------------------------- collections and cells

        public sealed class Collection
        {
            public string Name; public List<Card> Pool; public int DeckSize; public BattleController.MatchEconomy Economy;
        }

        private CardDatabase LoadDatabase()
        {
            var go = new GameObject("EvoSimCardDatabase");
            _spawned.Add(go);
            go.AddComponent<CardDatabase>().Initialize();
            return CardDatabase.Instance;
        }

        private static readonly string[] StarterIds = { "warrior", "novice_knight", "goblin_caster", "cleric", "archer_elf", "fox", "bunny", "forest", "tribal_warrior", "undead_soldier", "zombified_captain", "cursed_soldier", "corrupted_warrior" };

        private List<Collection> BuildCollections(CardDatabase db, List<Card> starter)
        {
            var lvl1 = new PlayerEmpireData(); lvl1.SetLevelsForTesting(avatarLevel: 1, castleLevel: 1, barracksLevel: 1); lvl1.InitializeTCGModifiers();
            var dev = new PlayerEmpireData(); dev.SetLevelsForTesting(avatarLevel: 10, castleLevel: 10, barracksLevel: 10); dev.InitializeTCGModifiers();
            var developed = starter.Concat(db.AllCards.Where(c => c.Rarity >= 3 && c.Rarity <= 4 && !StarterIds.Contains(c.Id))).ToList();
            return new List<Collection>
            {
                new Collection { Name = "Starter", Pool = starter, DeckSize = Mathf.Min(lvl1.DeckSlotCount, starter.Count),
                    Economy = new BattleController.MatchEconomy(lvl1.ResourceCap, lvl1.Turn1Resource, lvl1.StartingAvatarHealth) },
                new Collection { Name = "Developed", Pool = developed, DeckSize = Mathf.Min(dev.DeckSlotCount, developed.Count),
                    Economy = new BattleController.MatchEconomy(dev.ResourceCap, dev.Turn1Resource, dev.StartingAvatarHealth) },
            };
        }

        public delegate int StateOf(string cardId);
        private static readonly AIArchetype[] Archetypes = { AIArchetype.Balanced, AIArchetype.Aggressive, AIArchetype.Defensive, AIArchetype.Tactical };

        public sealed class Cell
        {
            public string Collection, Label; public int State;
            public List<MatchRecord> Matches = new List<MatchRecord>();
            public int N => Matches.Count;
            public double WinRate => N == 0 ? 0 : Matches.Count(m => m.PlayerWon) / (double)N;
            public double Avg(Func<MatchRecord, double> f) => N == 0 ? 0 : Matches.Average(f);
            public double HalfWidth95 => N == 0 ? 1 : 1.96 * Math.Sqrt(Math.Max(1e-9, WinRate * (1 - WinRate)) / N);
            public double WinRateFor(int archetype) { var s = Matches.Where(m => m.Archetype == archetype).ToList(); return s.Count == 0 ? 0 : s.Count(m => m.PlayerWon) / (double)s.Count; }
        }

        /// <summary>Matched decks: deck i is the same seeded sample for every state; the enemy deck is the same seeded sample of UNEVOLVED cards.</summary>
        private Cell RunCell(Collection col, List<Delta> rows, string label, int stateForReport, StateOf stateOf)
        {
            var cell = new Cell { Collection = col.Name, Label = label, State = stateForReport };
            for (int i = 0; i < MatchesPerCell; i++)
            {
                var rng = new System.Random(Seed + i);
                List<Card> picked = col.Pool.OrderBy(_ => rng.Next()).Take(col.DeckSize).ToList();
                var rng2 = new System.Random(Seed * 3 + i);
                List<Card> enemy = col.Pool.OrderBy(_ => rng2.Next()).Take(col.DeckSize).ToList();
                List<Card> deck = picked.Select(c =>
                {
                    int s = stateOf(c.Id);
                    if (s <= 0) return c;
                    (int atk, int hp) = Cumulative(rows, c.Id, s);
                    return atk == 0 && hp == 0 ? c : Evolve(c, atk, hp);
                }).ToList();
                cell.Matches.Add(PlayMatch(i, deck, enemy, col.Economy, Archetypes[i % Archetypes.Length]));
            }
            return cell;
        }

        // ---------------------------------------------------------------- analysis

        public sealed class Analysis
        {
            public string Table; public List<Delta> Rows; public List<Card> Starters;
            public List<Cell> ByState = new List<Cell>();
            public List<Cell> Singles = new List<Cell>();
            public List<Cell> DeterminismRepeat = new List<Cell>();   // state 0 re-run with the same seeds, per collection
        }

        private Analysis RunAnalysis(string table)
        {
            CardDatabase db = LoadDatabase();
            List<Card> starter = StarterIds.Select(db.GetCard).ToList();
            Assert.IsFalse(starter.Any(c => c == null), "every starter id must exist in the production catalogue");
            List<Delta> rows = BuildTable(table, starter);
            var a = new Analysis { Table = table, Rows = rows, Starters = starter };
            foreach (Collection col in BuildCollections(db, starter))
            {
                for (int state = 0; state <= 3; state++) { int s = state; a.ByState.Add(RunCell(col, rows, "all candidates", s, id => s)); }
                a.DeterminismRepeat.Add(RunCell(col, rows, "state 0 repeat", 0, id => 0));
                foreach (string id in StarterIds) { string only = id; a.Singles.Add(RunCell(col, rows, only, 3, cid => cid == only ? 3 : 0)); }
            }
            return a;
        }

        // ---------------------------------------------------------------- paired statistics

        public struct Paired { public double Mean, HalfWidth95; public int Flips; }

        /// <summary>Paired win-rate change (b minus a) over the SAME seeded matches; uncertainty from the per-pair differences. Optionally limited to one stage (AI archetype).</summary>
        public static Paired PairedWinChange(Cell a, Cell b, int archetype = -1)
        {
            var d = new List<double>(); int flips = 0;
            for (int i = 0; i < a.N && i < b.N; i++)
            {
                if (archetype >= 0 && a.Matches[i].Archetype != archetype) continue;
                double x = (b.Matches[i].PlayerWon ? 1 : 0) - (a.Matches[i].PlayerWon ? 1 : 0);
                if (x != 0) flips++;
                d.Add(x);
            }
            if (d.Count == 0) return default;
            double mean = d.Average(), var = d.Sum(x => (x - mean) * (x - mean)) / Math.Max(1, d.Count - 1);
            return new Paired { Mean = mean, HalfWidth95 = 1.96 * Math.Sqrt(var / d.Count), Flips = flips };
        }

        /// <summary>Number of matches whose full outcome signature differs between two cells run on the same seeds (0 = identical).</summary>
        public static int SignatureMismatches(Cell a, Cell b)
        {
            int n = 0;
            for (int i = 0; i < a.N && i < b.N; i++) if (a.Matches[i].Signature != b.Matches[i].Signature) n++;
            return n;
        }

        // ---------------------------------------------------------------- tests

        [Test]
        public void Evolution_ChangesOnlyAttackAndHealth_AndNeverTheCatalogue()
        {
            CardDatabase db = LoadDatabase();
            List<Card> starter = StarterIds.Select(db.GetCard).ToList();
            Assert.IsFalse(starter.Any(c => c == null));
            foreach (string table in new[] { "A", "B", "Doc" })
            {
                List<Delta> rows = BuildTable(table, starter);
                if (table == "Doc") Assert.AreEqual(39, rows.Count, "the original doc carries 39 rows");
                foreach (Card baseCard in starter)
                {
                    int a0 = baseCard.Attack, h0 = baseCard.BaseHealth;
                    for (int s = 0; s <= 3; s++)
                    {
                        (int atk, int hp) = Cumulative(rows, baseCard.Id, s);
                        Card e = Evolve(baseCard, atk, hp);
                        Assert.AreEqual(baseCard.ResourceCost, e.ResourceCost); Assert.AreEqual(baseCard.SlotWeight, e.SlotWeight);
                        Assert.AreEqual(baseCard.Rarity, e.Rarity); Assert.AreEqual(baseCard.Class, e.Class); Assert.AreEqual(baseCard.Element, e.Element);
                        Assert.AreEqual(a0 + atk, e.Attack); Assert.AreEqual(MyriadOfDragons.Cards.HealthMultiplier.Apply(h0 + hp), e.Health);
                    }
                    Assert.AreEqual(a0, baseCard.Attack, baseCard.Id + " catalogue definition must not be modified"); Assert.AreEqual(h0, baseCard.BaseHealth);
                }
            }
        }

        [Test] public void Evolution_Analysis_TableB() => RunReportAndAssert("B");
        [Test] public void Evolution_Analysis_TableA() => RunReportAndAssert("A");
        [Test] public void Evolution_Analysis_DefaultTable() => RunReportAndAssert(DefaultTable);

        private void RunReportAndAssert(string table)
        {
            Analysis a = RunAnalysis(table);
            WriteReport(a);

            // determinism: the same seeds run twice must give identical outcomes
            for (int c = 0; c < a.DeterminismRepeat.Count; c++)
            {
                Cell first = a.ByState.Where(x => x.Collection == a.DeterminismRepeat[c].Collection && x.State == 0).First();
                Assert.AreEqual(0, SignatureMismatches(first, a.DeterminismRepeat[c]), $"{first.Collection}: same seeds gave different outcomes (nondeterminism / contamination)");
            }

            foreach (string col in a.ByState.Select(c => c.Collection).Distinct())
            {
                List<Cell> s = a.ByState.Where(c => c.Collection == col).OrderBy(c => c.State).ToList();
                // empty steps (no change at that state) must be identical to the previous state under identical seeds
                for (int i = 1; i < s.Count; i++)
                    if (!a.Rows.Any(r => r.Step == i))
                        Assert.AreEqual(0, SignatureMismatches(s[i - 1], s[i]), $"{col}: state {i} has no change but differs from state {i - 1} (contamination)");
                // strength does not fall with the state, within paired sampling error
                for (int i = 1; i < s.Count; i++)
                {
                    Paired p = PairedWinChange(s[i - 1], s[i]);
                    Assert.GreaterOrEqual(p.Mean + p.HalfWidth95, 0.0, $"{col}: win rate fell from state {i - 1} to {i} beyond paired sampling error");
                }
                for (int i = 1; i < s.Count; i++)
                    if (s[0].WinRate < 0.95) Assert.Less(s[i].WinRate, 0.98, $"{col}: state {i} wins nearly always");
                // Back energy: asserted only with a real Back sample at state 0
                if (s[0].Matches.Sum(m => m.BackSlotTickSum) >= BackMinSampleState0 && s[0].Avg(m => m.BackAliveTickSum) > 0)
                    Assert.GreaterOrEqual(s[3].Avg(m => m.BackEnergy) + 1e-6, s[0].Avg(m => m.BackEnergy) * (1 - BackEnergyTolerance), $"{col}: Back-lane Energy must not collapse with evolution");
            }

            foreach (string col in a.Singles.Select(c => c.Collection).Distinct())
            {
                Cell all = a.ByState.Single(c => c.Collection == col && c.State == 3);
                foreach (Cell single in a.Singles.Where(c => c.Collection == col))
                {
                    Paired p = PairedWinChange(single, all);
                    Assert.GreaterOrEqual(p.Mean + p.HalfWidth95, 0.0, $"{col}: {single.Label} alone beats the all-evolved deck beyond paired error");
                }
            }
        }

        // ---------------------------------------------------------------- report

        private static string F(double d) => d.ToString("0.00", CultureInfo.InvariantCulture);
        private static string Pct(double d) => (d * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";
        private static string Pt(Paired p) => $"{(p.Mean * 100).ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture)} ± {(p.HalfWidth95 * 100).ToString("0.0", CultureInfo.InvariantCulture)} pts";
        private static string Percentile(List<int> v, double q)
        {
            if (v.Count == 0) return "-";
            var s = v.OrderBy(x => x).ToList();
            return s[Mathf.Clamp((int)Math.Ceiling(q * s.Count) - 1, 0, s.Count - 1)].ToString(CultureInfo.InvariantCulture);
        }

        private void WriteReport(Analysis a)
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "handover"));
            Directory.CreateDirectory(dir);
            string stamp = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string stem = $"EVOLUTION_ANALYSIS_{a.Table}_{stamp}";

            var csv = new StringBuilder("table,collection,scope,state,n,win_rate,ci95,victory_p50,victory_p90,defeat_p50,first_enemy_loss,first_player_loss,lanes_wiped_enemy,lanes_wiped_player,overflow_per_match,overflow_per_clash,avatar_dmg_enemy,avatar_dmg_player,bodies_alive_end,back_survival,back_energy\n");
            foreach (Cell c in a.ByState.Concat(a.Singles))
                csv.AppendLine(string.Join(",", a.Table, c.Collection, c.Label.Replace(',', ';'), c.State, c.N, F(c.WinRate), F(c.HalfWidth95),
                    Percentile(c.Matches.Where(m => m.PlayerWon).Select(m => m.Ticks).ToList(), 0.5), Percentile(c.Matches.Where(m => m.PlayerWon).Select(m => m.Ticks).ToList(), 0.9),
                    Percentile(c.Matches.Where(m => !m.PlayerWon && !m.Draw).Select(m => m.Ticks).ToList(), 0.5),
                    F(c.Avg(m => m.FirstEnemyUnitLossTick)), F(c.Avg(m => m.FirstPlayerUnitLossTick)), F(c.Avg(m => m.LanesWipedEnemy)), F(c.Avg(m => m.LanesWipedPlayer)),
                    F(c.Avg(m => m.OverflowToEnemy)), F(c.Avg(m => m.OverflowToEnemy / (double)Math.Max(1, m.Ticks))), F(c.Avg(m => m.AvatarDamageToEnemy)), F(c.Avg(m => m.AvatarDamageToPlayer)),
                    F(c.Avg(m => m.PlayerBodiesAliveEnd)), F(c.Avg(m => m.BackSlotTickSum > 0 ? m.BackAliveTickSum / (double)m.BackSlotTickSum : 0)), F(c.Avg(m => m.BackEnergy))));
            File.WriteAllText(Path.Combine(dir, stem + ".csv"), csv.ToString());

            var md = new StringBuilder();
            md.AppendLine($"# Evolution candidate analysis - table {a.Table} ({stamp})");
            md.AppendLine();
            md.AppendLine($"Generated by `EvolutionAnalysisSimulationTests` (CR-80), in-engine, real combat code. {MatchesPerCell} matched matches per cell; seed base {Seed}; the enemy deck is the same seeded sample of UNEVOLVED cards; 4 AI archetypes rotate (the \"stage\" axis). Candidates are PROPOSED; this report approves nothing.");
            md.AppendLine();
            md.AppendLine("Table rows (card, step, change):");
            md.AppendLine(string.Join("; ", a.Rows.Select(r => $"{r.CardId} s{r.Step} {(r.IsAttack ? "+ATK" : "+HP")}{r.Value}")));
            md.AppendLine();
            md.AppendLine("Units: **overflow** = raw lane overflow points reaching the opposing Avatar BEFORE the x4/x6/x8 multiplier, summed over a match (per clash = per match / clashes played). **Avatar damage** = real Avatar HP lost (after the multiplier, plus siege). **hits-to-kill** = the real first-loss tick (the first clash on which a side loses a unit). **bodies** = our living units at the end.");
            md.AppendLine();
            md.AppendLine($"Not measurable here: spell casts and card draws (the fixture plays no spell policy and mirrored AI spells are off). Nondeterminism sources found in game code: the unseeded deck shuffle (PlayerBattleState.Shuffle) and the match rng seed (a Guid by default) - both pinned per match.");
            md.AppendLine();
            foreach (string col in a.ByState.Select(c => c.Collection).Distinct())
            {
                List<Cell> s = a.ByState.Where(x => x.Collection == col).OrderBy(x => x.State).ToList();
                md.AppendLine($"## {col}");
                md.AppendLine("| state | win rate (±95%) | paired change vs state 0 | step value (vs previous state, paired) | victory clash p50/p90 | defeat clash p50 | first enemy loss / ours | lanes wiped (us/them) | overflow per match (clash) | Avatar dmg (to enemy/to us) | bodies alive end | Back survival | Back Energy |");
                md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
                foreach (Cell c in s)
                {
                    Paired vs0 = c.State == 0 ? default : PairedWinChange(s[0], c), step = c.State == 0 ? default : PairedWinChange(s[c.State - 1], c);
                    var wins = c.Matches.Where(m => m.PlayerWon).Select(m => m.Ticks).ToList(); var losses = c.Matches.Where(m => !m.PlayerWon && !m.Draw).Select(m => m.Ticks).ToList();
                    md.AppendLine($"| {c.State} | {Pct(c.WinRate)} ±{F(c.HalfWidth95 * 100)} | {(c.State == 0 ? "-" : Pt(vs0))} | {(c.State == 0 ? "-" : Pt(step) + (SignatureMismatches(s[c.State - 1], c) == 0 ? " (identical outcomes)" : ""))} | {Percentile(wins, 0.5)}/{Percentile(wins, 0.9)} | {Percentile(losses, 0.5)} | {F(c.Avg(m => m.FirstEnemyUnitLossTick))} / {F(c.Avg(m => m.FirstPlayerUnitLossTick))} | {F(c.Avg(m => m.LanesWipedEnemy))}/{F(c.Avg(m => m.LanesWipedPlayer))} | {F(c.Avg(m => m.OverflowToEnemy))} ({F(c.Avg(m => m.OverflowToEnemy / (double)Math.Max(1, m.Ticks)))}) | {F(c.Avg(m => m.AvatarDamageToEnemy))}/{F(c.Avg(m => m.AvatarDamageToPlayer))} | {F(c.Avg(m => m.PlayerBodiesAliveEnd))} | {F(c.Avg(m => m.BackSlotTickSum > 0 ? m.BackAliveTickSum / (double)m.BackSlotTickSum : 0))} | {F(c.Avg(m => m.BackEnergy))} |");
                }
                md.AppendLine();
                md.AppendLine($"### {col}: paired win-rate change state 3 vs state 0 by stage (AI archetype)");
                md.AppendLine("| stage (AI) | change | win rate state 0 -> 3 |");
                md.AppendLine("|---|---|---|");
                for (int ar = 0; ar < Archetypes.Length; ar++)
                    md.AppendLine($"| {Archetypes[ar]} | {Pt(PairedWinChange(s[0], s[3], (int)Archetypes[ar]))} | {Pct(s[0].WinRateFor((int)Archetypes[ar]))} -> {Pct(s[3].WinRateFor((int)Archetypes[ar]))} |");
                md.AppendLine();
                Cell repeat = a.DeterminismRepeat.First(x => x.Collection == col);
                md.AppendLine($"Determinism check ({col}): state 0 re-run on the same seeds differs in {SignatureMismatches(s[0], repeat)} of {s[0].N} matches (0 = deterministic).");
                md.AppendLine();
                md.AppendLine($"### {col}: one card evolved to state 3 (others base) - paired change vs state 0 (single-card dominance)");
                md.AppendLine("| card | win rate | paired change | share of the all-evolved gain |");
                md.AppendLine("|---|---|---|---|");
                double allGain = PairedWinChange(s[0], s[3]).Mean;
                foreach (Cell c in a.Singles.Where(x => x.Collection == col).OrderByDescending(x => x.WinRate))
                {
                    Paired p = PairedWinChange(s[0], c);
                    md.AppendLine($"| {c.Label} | {Pct(c.WinRate)} | {Pt(p)} | {(Math.Abs(allGain) < 1e-9 ? "-" : Pct(p.Mean / allGain))} |");
                }
                md.AppendLine();
            }
            md.AppendLine("A change smaller than its paired ±95% is not distinguishable from noise at this sample size.");
            File.WriteAllText(Path.Combine(dir, stem + ".md"), md.ToString());
            Debug.Log($"[EvolutionAnalysis] {stem} written to {dir}");
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.AI;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// P1413 / P1421 / P1423, run under the owner's one-time simulation exception (register row OWNER DIRECTION v2). Drives the real battle code through
    /// <see cref="BattleRedesignScenarioRunner"/> (see its header for exactly what is real and what the harness owns). Reports NUMBERS, not conclusions; the
    /// only hard assertions are about the harness itself (it reproduces the controller; the BS33 table is complete). Everything else is collected into the report.
    /// </summary>
    public partial class BattleRedesignV2Tests
    {
        private const int Battles = 300;
        private const double ClashSeconds = 2.9;
        private const string SuiteDoc = "BATTLE_REDESIGN_V2_SIMULATION_2026-11-17.md";
        private const string TraceDoc = "BATTLE_REDESIGN_HP_TRACE_2026-11-17.md";

        private readonly List<GameObject> _spawned = new List<GameObject>();

        [SetUp]
        public void SetUp() => LaneBattleResolver.ResetRulesToDefault();

        [TearDown]
        public void TearDown()
        {
            LaneBattleResolver.ResetRulesToDefault();
            PlayerBattleState.ClearShuffleSeedForTests();
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        private List<Card> LoadPool()
        {
            var go = new GameObject("RedesignV2CardDatabase");
            _spawned.Add(go);
            go.AddComponent<CardDatabase>().Initialize();
            return CardDatabase.Instance.AllCards.ToList();
        }

        private BattleController NewController()
        {
            var go = new GameObject("RedesignV2Controller");
            _spawned.Add(go);
            return go.AddComponent<BattleController>();
        }

        private static void Dispose(BattleController c)
        {
            if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject);
        }

        private List<MatchRecord> Records(List<Card> pool, ProfileConfig profile, ScenarioKnobs p, ScenarioKnobs e, MatchSetup setup = null, int battles = Battles) =>
            BattleRedesignScenarioRunner.Run(pool, profile, p, e, BattleRedesignScenarioRunner.Seeds(battles), NewController, Dispose, setup);

        private ScenarioMetrics Measure(List<Card> pool, ProfileConfig profile, ScenarioKnobs p, ScenarioKnobs e, string label, MatchSetup setup = null, int battles = Battles) =>
            ScenarioMetrics.From(label, profile.Label, Records(pool, profile, p, e, setup, battles));

        // ------------------------------------------------------------------ BS33 parameter table
        // docs/BS33_COOLDOWN_SPELL_MODEL.md "P1415 / P1416 correction - authoritative cooldown closure": no cooldown shorter than today, strikes longer, fastest spell 2 ticks.
        private static readonly Dictionary<string, int> Bs33Cooldowns = new Dictionary<string, int>
        {
            { "firestorm", 4 }, { "mend", 4 }, { "war_cry", 5 }, { "divine_bolt", 8 }, { "cinder_lash", 2 }, { "ember_wave", 3 }, { "fault_line", 5 }, { "vital_spark", 2 },
            { "renewal", 6 }, { "rallying_gale", 3 }, { "banner_of_ashes", 6 }, { "sun_lance", 6 }, { "stone_judgment", 10 }, { "tempest_brand", 4 }, { "magma_rend", 7 },
            { "blood_price", 7 }, { "grave_mend", 8 }, { "celestial_verdict", 12 }, { "aegis_return", 6 }, { "ember_guard", 4 }, { "earthward", 6 }, { "stonewall", 7 },
            { "veil_of_zeus", 8 }, { "cleansing_root", 3 }, { "gale_break", 3 }, { "infernal_mark", 3 }, { "thunder_decree", 8 }, { "ashfall", 8 }, { "stormchain", 7 },
            { "scorched_sky", 10 }, { "leyline_draw", 5 }, { "oracle_sight", 5 }, { "windstep", 4 }, { "seismic_swap", 6 }, { "volcanic_prison", 7 }, { "titan_seal", 8 },
        };

        /// <summary>Variant A = BS's closure table (fastest spell 2 ticks). Variant B = the owner's weak-spell 1 tick for Cinder Lash and Vital Spark ONLY.</summary>
        private static Dictionary<string, int> Cooldowns(bool weakSpellsOneTick)
        {
            var d = new Dictionary<string, int>(Bs33Cooldowns);
            if (weakSpellsOneTick) { d["cinder_lash"] = 1; d["vital_spark"] = 1; }
            return d;
        }

        private static readonly int[] Bs33HpBonus = { 0, 1, 1, 1, 2, 2, 2, 2 };
        private static readonly int[] Bs33EnergyCost = { 0, 4, 6, 8, 11, 15, 19, 24 };
        private static readonly int[] Bs33WindowsNormal = { 4, 8, 12, 16, 20 };
        private static readonly int[] Bs33WindowsLong = { 4, 8, 12, 16, 20, 24, 28, 32 };

        private static int Bs33Resistance(Card c)
        {
            bool knight = c.Class == CardClass.Knight;
            if (knight && c.Rarity == 7) return 2;
            if (knight && c.Rarity >= 4 && c.Rarity <= 6) return 1;
            if (!knight && c.Rarity >= 6 && c.Rarity <= 7) return 1;
            return 0;
        }

        private static ScenarioKnobs V2(string name, ProfileConfig profile, bool @long, CasterPolicy policy, bool weakOneTick = false)
        {
            ScenarioKnobs k = BattleRedesignScenarioRunner.Baseline().Clone(name);
            k.Bs33Order = true;
            k.Policy = policy;
            k.MaxTicks = @long ? 36 : 24;
            k.HpBonusByRarity = Bs33HpBonus;
            k.HpCap = 12;
            k.ResistanceOf = Bs33Resistance;
            k.CooldownById = Cooldowns(weakOneTick);
            k.SpellsCostEnergy = false;
            k.SlotCount = profile.AvatarLevel >= 20 ? 4 : 3;
            k.MaxCastsPerBattle = @long ? 8 : 5;
            k.AvatarStrikeCapPerSide = 2;
            k.EnergyBasePerTick = 5;
            k.EnergyPerLivingBackCard = 2;
            k.EnergyCap = 100;
            k.EnergyStart = 0;
            k.ReinforcementEnergyCostByRarity = Bs33EnergyCost;
            k.ReinforcementWindows = @long ? Bs33WindowsLong : Bs33WindowsNormal;
            return k;
        }

        private static ScenarioKnobs Base(string name, CasterPolicy policy, int maxTicks = 12)
        {
            ScenarioKnobs k = BattleRedesignScenarioRunner.Baseline().Clone(name);
            k.Policy = policy;
            k.MaxTicks = maxTicks;
            return k;
        }

        // ------------------------------------------------------------------ report helpers
        private static string CastsById(IEnumerable<MatchRecord> records, int battles)
        {
            var counts = new Dictionary<string, int>();
            foreach (MatchRecord r in records)
                foreach (CastEvent e in r.Casts)
                {
                    string id = string.IsNullOrEmpty(e.SpellId) ? "?" : e.SpellId;
                    counts[id] = counts.TryGetValue(id, out int n) ? n + 1 : 1;
                }

            if (counts.Count == 0) return "(none)";
            return string.Join(", ", counts.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {BattleRedesignScenarioRunner.F(kv.Value / (double)battles)}"));
        }

        private static string Row(StringBuilder sb, ScenarioMetrics m) { sb.Append(BattleRedesignScenarioRunner.MarkdownRow(m)); return null; }

        // ================================================================== 1. fidelity of the custom tick loop
        [Test]
        public void CustomTickLoop_MatchesTheControllerWhenNobodyCasts()
        {
            List<Card> pool = LoadPool();
            ProfileConfig profile = BattleRedesignScenarioRunner.DefaultProfiles[0];
            ScenarioKnobs none = Base("no casting", CasterPolicy.None);
            int mismatches = 0, compared = 0;
            var detail = new List<string>();

            for (int seed = 1000; seed < 1040; seed++)
            {
                MatchRecord mine = BattleRedesignScenarioRunner.PlayOne(pool, profile, none, none, seed, NewController, Dispose);
                if (mine == null) continue;
                (int ticks, int pHp, int eHp)? reference = ControllerReference(pool, profile, seed);
                if (reference == null) continue;
                compared++;
                if (mine.Ticks != reference.Value.ticks || mine.PlayerAvatarEnd != reference.Value.pHp || mine.EnemyAvatarEnd != reference.Value.eHp)
                {
                    mismatches++;
                    detail.Add($"seed {seed}: harness ticks {mine.Ticks} P {mine.PlayerAvatarEnd} E {mine.EnemyAvatarEnd} vs controller ticks {reference.Value.ticks} P {reference.Value.pHp} E {reference.Value.eHp}");
                }
            }

            Assert.Greater(compared, 30, "enough comparable seeds");
            Assert.AreEqual(0, mismatches, "The harness tick loop must reproduce BattleController.AdvanceCombatTick when nobody casts: " + string.Join(" | ", detail));
        }

        private (int ticks, int pHp, int eHp)? ControllerReference(List<Card> pool, ProfileConfig profile, int seed)
        {
            var empire = new MyriadOfDragons.Empire.PlayerEmpireData();
            empire.SetLevelsForTesting(profile.AvatarLevel, profile.CastleLevel, barracksLevel: 25);
            empire.InitializeTCGModifiers();
            var economy = new BattleController.MatchEconomy(empire.ResourceCap, empire.Turn1Resource, empire.StartingAvatarHealth);
            var rng = new System.Random(seed);
            List<Card> pd = pool.OrderBy(_ => rng.Next()).Take(empire.DeckSlotCount).ToList();
            List<Card> ed = pool.OrderBy(_ => rng.Next()).Take(empire.DeckSlotCount).ToList();
            PlayerBattleState.SetShuffleSeedForTests(seed);
            BattleController c = NewController();
            try
            {
                c.StartMatch(pd, ed, economy, economy, profile.AvatarLevel, null, AIEnemySpellbookResolver.ResolveSpellbook(profile.Tier).Select(s => s.Id).ToList(), profile.Tier, seed);
                c.DealFormationHand(c.PlayerState);
                c.DealFormationHand(c.EnemyState);
                BattleRedesignScenarioRunner.DeployWholeSquad(c, c.PlayerState);
                SimpleAIOpponent.TakeTurn(c, AIArchetype.Balanced);
                if (!c.ConfirmFormation()) return null;
                while (c.Phase == BattlePhase.Combat) c.AdvanceCombatTick();
                return (c.TickCount, c.PlayerState.AvatarHealth, c.EnemyState.AvatarHealth);
            }
            finally
            {
                PlayerBattleState.ClearShuffleSeedForTests();
                Dispose(c);
            }
        }

        // ================================================================== 2. the BS33 table is complete
        [Test]
        public void Bs33CooldownTable_CoversEveryCatalogSpell_AndNothingElse()
        {
            List<AvatarSpell> catalog = AvatarSpell.CreateCatalog();
            CollectionAssert.AreEquivalent(catalog.Select(s => s.Id).ToList(), Bs33Cooldowns.Keys.ToList(), "BS33's 36 ids must be exactly the shipped catalogue ids.");
        }

        // ================================================================== 3. the suite
        [Test]
        public void V2_Simulation_Suite_WritesTheReport()
        {
            List<Card> pool = LoadPool();
            Assert.Greater(pool.Count, 20);
            var doc = new StringBuilder();
            var violations = new List<string>();
            void Check(bool ok, string msg) { if (!ok) violations.Add(msg); }

            doc.AppendLine("# Battle redesign - simulation results (P1413 / P1421 / P1423)");
            doc.AppendLine();
            doc.AppendLine("Numbers, not conclusions. In-engine: the real `BattleController` set-up and the real `LaneBattleResolver`; the harness owns only the tick loop (see the header of `BattleRedesignScenarioRunner.cs`). Run under the owner's one-time simulation exception (register row OWNER DIRECTION v2). Parameter source: `docs/BS33_SPELL_AND_BATTLE_REDESIGN_V2.md` and `docs/BS33_COOLDOWN_SPELL_MODEL.md` (closure sections; integration worktree docs folder).");
            doc.AppendLine();
            doc.AppendLine($"- {Battles} paired seeds (1000..{1000 + Battles - 1}) per scenario per profile unless a section says otherwise; decks, shuffles and gate rolls are seeded, so every scenario sees the same battles.");
            doc.AppendLine("- Profiles: Avatar10/Castle10 (Novice tier loadout, 3 slots under BS33) and Avatar25/Castle15 (Apprentice tier loadout, 4 slots under BS33 as Avatar >= 20).");
            doc.AppendLine("- **Win / draw definitions changed from the first baseline doc**: a win is an Avatar KO OR higher Avatar-HP fraction at the cap (the controller's own cap rule); *true draw* = both Avatars die together or equal HP fraction at the cap. 'KO / cap' is how the battle ended.");
            doc.AppendLine("- Casting policies: **AI** = `AISpellCaster` candidates + the 45% gate + one 10% AvatarStrike commitment roll per match; **Human-like** = best ready spell every tick by a unit-HP score (see `BattleRedesignPolicies.cs`; it never chooses draw, reposition, silence, cleanse, dispel or vulnerability). Both sides use the same policy unless a row says otherwise.");
            doc.AppendLine($"- Clash time {ClashSeconds} s (battle_spotlight.json per BS33); seconds below are ticks x {ClashSeconds}.");
            doc.AppendLine();

            // ---------------------------------------------------------- A. baseline, both policies
            doc.AppendLine("## A. Baseline - today's rules (12 ticks, spells cost Energy, native tick order)");
            doc.AppendLine();
            doc.Append(BattleRedesignScenarioRunner.MarkdownHeader());
            var casts = new StringBuilder();
            var baselineMetrics = new Dictionary<string, ScenarioMetrics>();
            foreach (ProfileConfig profile in BattleRedesignScenarioRunner.DefaultProfiles)
            {
                ScenarioKnobs ai = Base("baseline AI-policy mirrored", CasterPolicy.AiGated);
                ScenarioKnobs human = Base("baseline human-like mirrored", CasterPolicy.HumanLike);
                List<MatchRecord> rAi = Records(pool, profile, ai, ai);
                List<MatchRecord> rHu = Records(pool, profile, human, human);
                ScenarioMetrics mAi = ScenarioMetrics.From(ai.Name, profile.Label, rAi);
                ScenarioMetrics mHu = ScenarioMetrics.From(human.Name, profile.Label, rHu);
                ScenarioMetrics mCross = Measure(pool, profile, human, ai, "baseline human-like (P) vs AI-policy (E)");
                doc.Append(BattleRedesignScenarioRunner.MarkdownRow(mAi));
                doc.Append(BattleRedesignScenarioRunner.MarkdownRow(mHu));
                doc.Append(BattleRedesignScenarioRunner.MarkdownRow(mCross));
                casts.AppendLine($"- {profile.Label} AI policy casts per battle (both sides) by id: {CastsById(rAi, rAi.Count)}");
                casts.AppendLine($"- {profile.Label} human-like casts per battle (both sides) by id: {CastsById(rHu, rHu.Count)}");
                baselineMetrics[profile.Label + "|ai"] = mAi;
                baselineMetrics[profile.Label + "|human"] = mHu;
            }

            doc.AppendLine();
            doc.Append(casts);
            doc.AppendLine();

            // ---------------------------------------------------------- B. HP-doubling trace and the no-spell isolation
            var trace = new StringBuilder();
            trace.AppendLine("# Why did doubling card HP shorten battles? - trace (P1423 item 2)");
            trace.AppendLine();
            trace.AppendLine("Spells OFF for every run here (CasterPolicy.None), so only the lane resolver is in play. Each tick line shows both boards after the clash (card id atk/hp), the per-lane clash outcome (cleared flags and overflow that reached an Avatar) and both Avatar HP. Seeds 1000-1002, profile Avatar10/Castle10.");
            trace.AppendLine();
            ProfileConfig p0 = BattleRedesignScenarioRunner.DefaultProfiles[0];
            ScenarioKnobs x1 = Base("hp x1", CasterPolicy.None);
            ScenarioKnobs x2 = Base("hp x2", CasterPolicy.None); x2.HpMultiplier = 2.0;
            foreach ((string label, ScenarioKnobs pk, ScenarioKnobs ek) in new[] { ("x1 vs x1", x1, x1), ("x2 vs x2", x2, x2), ("x2 (player) vs x1 (enemy)", x2, x1) })
            {
                for (int seed = 1000; seed < 1003; seed++)
                {
                    trace.AppendLine($"### {label}, seed {seed}");
                    trace.AppendLine("```");
                    BattleRedesignScenarioRunner.PlayOne(pool, p0, pk, ek, seed, NewController, Dispose, null, (tick, c, res, rec) => trace.AppendLine(DescribeTick(tick, c, res)));
                    trace.AppendLine("```");
                }
            }

            string tracePath = DocPath(TraceDoc);
            // Aggregates with spells OFF, to separate the resolver's own effect from spell behaviour.
            doc.AppendLine("## B. HP doubling: is the shortening the lane resolver or the spells? (aggregates, spells OFF vs ON)");
            doc.AppendLine();
            doc.Append(BattleRedesignScenarioRunner.MarkdownHeader());
            foreach (ProfileConfig profile in BattleRedesignScenarioRunner.DefaultProfiles)
            {
                ScenarioKnobs off1 = Base("hp x1, spells OFF", CasterPolicy.None);
                ScenarioKnobs off2 = Base("hp x2, spells OFF", CasterPolicy.None); off2.HpMultiplier = 2.0;
                ScenarioKnobs on1 = Base("hp x1, AI spells", CasterPolicy.AiGated);
                ScenarioKnobs on2 = Base("hp x2, AI spells", CasterPolicy.AiGated); on2.HpMultiplier = 2.0;
                Row(doc, Measure(pool, profile, off1, off1, off1.Name + " [mirrored]"));
                Row(doc, Measure(pool, profile, off2, off2, off2.Name + " [mirrored]"));
                Row(doc, Measure(pool, profile, on1, on1, on1.Name + " [mirrored]"));
                Row(doc, Measure(pool, profile, on2, on2, on2.Name + " [mirrored]"));
                Row(doc, Measure(pool, profile, off2, off1, "hp x2 (P) vs hp x1 (E), spells OFF"));
            }

            doc.AppendLine();
            doc.AppendLine($"Per-tick board traces for three seeds are in `docs/{TraceDoc}`.");
            doc.AppendLine();

            // ---------------------------------------------------------- C. BS33 v2 scenario, cooldown variants A and B
            doc.AppendLine("## C. BS33 v2 scenario at 24 ticks, cooldown variants A and B");
            doc.AppendLine();
            doc.AppendLine("Applied as `docs/BS33_SPELL_AND_BATTLE_REDESIGN_V2.md` and the closure in `docs/BS33_COOLDOWN_SPELL_MODEL.md` say: HP +1/+1/+1/+2/+2/+2/+2 capped at 12; integer spell resistance (Knight R4-6 = 1, non-Knight R6-7 = 1, Knight R7 = 2); spells cost no Energy; 3 slots below Avatar 20, else 4; **Energy option C**: the opening formation is paid in Resource exactly as today, Energy starts at 0, +5 per clash +2 per living Back card (cap 100, income after the clash) and pays ONLY reinforcement deployments (4/6/8/11/15/19/24 by rarity) at windows 4/8/12/16/20, as many cards as Energy and the leftover hand allow; BS33 order (cast, clash, cooldowns and Energy, reinforcement); commander spell cap 5 per side; **AvatarStrike cap 2 per side**, earliest after 3 completed clashes (unchanged).");
            doc.AppendLine();
            doc.AppendLine("- **Variant A** = BS's closure cooldown table (no cooldown shorter than today, strikes 6-12 ticks, fastest spell 2 ticks).");
            doc.AppendLine("- **Variant B** = the same table, except the owner's weak spells Cinder Lash and Vital Spark are 1 tick (about 3 s).");
            doc.AppendLine();
            doc.Append(BattleRedesignScenarioRunner.MarkdownHeader());
            var v2Detail = new StringBuilder();
            foreach (ProfileConfig profile in BattleRedesignScenarioRunner.DefaultProfiles)
            {
                foreach (bool weak in new[] { false, true })
                {
                    foreach (CasterPolicy policy in new[] { CasterPolicy.AiGated, CasterPolicy.HumanLike })
                    {
                        ScenarioKnobs k = V2($"v2 24t variant {(weak ? "B (weak 1 tick)" : "A (BS table)")} {(policy == CasterPolicy.AiGated ? "AI-policy" : "human-like")} mirrored", profile, false, policy, weak);
                        List<MatchRecord> r = Records(pool, profile, k, k);
                        ScenarioMetrics m = ScenarioMetrics.From(k.Name, profile.Label, r);
                        doc.Append(BattleRedesignScenarioRunner.MarkdownRow(m));
                        int n = Math.Max(1, r.Count);
                        v2Detail.AppendLine($"- **{k.Name}**, {profile.Label}: clash time to result avg {BattleRedesignScenarioRunner.F(m.AverageTicks * ClashSeconds, "0.0")} s at 1x / {BattleRedesignScenarioRunner.F(m.AverageTicks * ClashSeconds / 2, "0.0")} s at 2x; " +
                            $"casts by id per battle (both sides): {CastsById(r, n)}; AvatarStrike casts per side {BattleRedesignScenarioRunner.F(r.Average(x => (x.PlayerStrikes + x.EnemyStrikes) / 2.0))}; " +
                            $"reinforcements per battle {BattleRedesignScenarioRunner.F(m.AverageReinforcementsPerBattle)} (R1..R7 {string.Join("/", Enumerable.Range(1, 7).Select(i => BattleRedesignScenarioRunner.F(r.Average(x => (double)x.ReinforcementsByRarity[i]))))}; Energy spent R1..R7 {string.Join("/", Enumerable.Range(1, 7).Select(i => BattleRedesignScenarioRunner.F(r.Average(x => (double)x.ReinforcementEnergyByRarity[i]))))}); " +
                            $"ticks the player's Energy sat at the cap {BattleRedesignScenarioRunner.F(r.Average(x => (double)x.EnergyCappedTicks))}; resistance prevented {BattleRedesignScenarioRunner.F(m.AverageResistancePrevented)} spell damage per battle; unit HP removed per battle by spells {BattleRedesignScenarioRunner.F(m.AverageSpellUnitHp)} vs clashes {BattleRedesignScenarioRunner.F(m.AverageClashUnitHp)}; max casts one side one battle {m.MaxCastsOneSideOneBattle}.");
                        Check(m.MaxCastsOneSideOneBattle <= 5, $"{k.Name}: cast cap exceeded ({m.MaxCastsOneSideOneBattle})");
                        Check(r.All(x => x.PlayerStrikes <= 2 && x.EnemyStrikes <= 2), $"{k.Name}: AvatarStrike cap exceeded");
                    }
                }
            }

            doc.AppendLine();
            doc.AppendLine("Detail per row:");
            doc.Append(v2Detail);
            doc.AppendLine();
            doc.AppendLine("Not measured: ready-but-unused spell time, hero-cast count (none modelled), Tactical Puzzle solvability.");
            doc.AppendLine();

            // ---------------------------------------------------------- D. draw rate at 12 / 24
            doc.AppendLine("## D. Draw rate and cap fraction at 12 and 24 ticks");
            doc.AppendLine();
            doc.AppendLine("**Can the cap be raised in the test project only?** Not by changing `BattleController.MaxCombatTicks` (a `const` compiled into the controller; `AdvanceCombatTick` also hard-codes the Energy income and per-tick cast guards). It CAN be varied from the test project by driving the clock ourselves: the harness calls the real `ResolveTurnAndAdvance(tick)` per tick and settles an undecided battle at its own cap on Avatar-HP fraction, the controller's own rule. `CustomTickLoop_MatchesTheControllerWhenNobodyCasts` checks the 12-tick behaviour against the controller seed by seed. Caveat: the resolver's overtime multipliers (x1.5 from tick 7, x2 from tick 10) and siege (from tick 7) are tick-based consts, so a 24-tick fight spends most of its length in late overtime.");
            doc.AppendLine();
            doc.AppendLine("'Both commanders alive at the cap' = cap-decided. 'True draw' = both die together or equal HP fraction at the cap.");
            doc.AppendLine();
            doc.AppendLine("| rules | policy | profile | cap | battles | avg ticks | KO | both commanders alive at the cap | true draw | P win | E win |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (ProfileConfig profile in BattleRedesignScenarioRunner.DefaultProfiles)
            {
                foreach (int cap in new[] { 12, 24 })
                {
                    foreach (CasterPolicy policy in new[] { CasterPolicy.AiGated, CasterPolicy.HumanLike })
                    {
                        var rows = new List<ScenarioKnobs>
                        {
                            Base("today's rules", policy, cap),
                            V2("BS33 v2 variant A", profile, false, policy, false),
                            V2("BS33 v2 variant B", profile, false, policy, true),
                        };
                        rows[1].MaxTicks = cap;
                        rows[2].MaxTicks = cap;
                        foreach (ScenarioKnobs k in rows)
                        {
                            List<MatchRecord> r = Records(pool, profile, k, k);
                            ScenarioMetrics m = ScenarioMetrics.From(k.Name, profile.Label, r);
                            doc.AppendLine($"| {k.Name} | {(policy == CasterPolicy.AiGated ? "AI" : "human-like")} | {profile.Label} | {cap} | {m.Battles} | {BattleRedesignScenarioRunner.F(m.AverageTicks)} | {BattleRedesignScenarioRunner.Pct(m.KoRate)} | {BattleRedesignScenarioRunner.Pct(m.CapRate)} | {BattleRedesignScenarioRunner.Pct(m.TrueDrawRate)} | {BattleRedesignScenarioRunner.Pct(m.PlayerWinRate)} | {BattleRedesignScenarioRunner.Pct(m.EnemyWinRate)} |");
                        }
                    }
                }
            }

            doc.AppendLine();
            doc.AppendLine("(v2 rows at cap 12 use the first two reinforcement windows only.)");
            doc.AppendLine();

            // ---------------------------------------------------------- stage-1 fairness
            Stage1Fairness(pool, doc);

            // ---------------------------------------------------------- E. probes
            doc.AppendLine("## E. Probes (P1421)");
            doc.AppendLine();
            ProbeA(pool, doc);
            ProbeB(pool, doc);

            doc.AppendLine("## G. Limits (read before using a number)");
            doc.AppendLine("- Resistance is exactly the BS33 rule for the three spell-damage effects (a temporary Shield of min(resistance, damage) on the defending unit for that cast); it is not applied to anything else.");
            doc.AppendLine("- The HP conversion is applied to deployed units' base HP from the card's rarity (capped at 12); lane bonuses (+1 Middle HP) come on top, so a Middle unit can exceed 12.");
            doc.AppendLine("- Reinforcement uses the leftover hand after the opening formation; the hand is not refilled in combat, so reinforcement counts are bounded by what is left in hand. The controller's reinforcement synergy re-buff is not applied.");
            doc.AppendLine("- The human-like policy is a transparent approximation of an attentive player; a better policy changes every cast number. The AI policy is the shipped `AISpellCaster` and is deliberately restrained.");
            doc.AppendLine("- Deployment, deck choice (random from the full card pool) and the loadouts (tier resolver, cut to the slot count) are the harness's, not a campaign stage's, except in the probes that say otherwise.");
            doc.AppendLine("- 'Win rate' in a mirrored run measures the harness's fairness (near 50% / draws), not a player win rate.");
            doc.AppendLine();
            doc.AppendLine("## H. Harness checks");
            if (violations.Count == 0) doc.AppendLine("All harness checks held (cast cap, AvatarStrike cap).");
            else foreach (string v in violations) doc.AppendLine("- **VIOLATED**: " + v);

            WriteDoc(SuiteDoc, doc.ToString());
            Directory.CreateDirectory(Path.GetDirectoryName(tracePath));
            File.WriteAllText(tracePath, trace.ToString(), new UTF8Encoding(false));
            Debug.Log("[BattleRedesign] wrote " + DocPath(SuiteDoc) + " and " + tracePath);
            Assert.IsEmpty(violations, string.Join(" | ", violations));
        }

        // ------------------------------------------------------------------ P1459 follow-ups
        private const string FollowupDoc = "BATTLE_REDESIGN_FOLLOWUP_P1459_2026-11-17.md";
        private static string P(double v) => BattleRedesignScenarioRunner.Pct(v);
        private static string N(double v, string f = "0.00") => BattleRedesignScenarioRunner.F(v, f);

        [Test]
        public void V2_Followup_P1459_WritesTheReport()
        {
            List<Card> pool = LoadPool();
            var doc = new StringBuilder();
            doc.AppendLine("# Battle redesign - follow-ups (P1459)");
            doc.AppendLine();
            doc.AppendLine("Same harness and rules as `BATTLE_REDESIGN_V2_SIMULATION_2026-11-17.md`; numbers, not conclusions. Only test-project code changed; the resolver statics used here (`ExposedAvatarSiegeFraction`) are public and reset after every battle.");
            doc.AppendLine();
            FollowupWeak(pool, doc);
            FollowupProbeB(pool, doc);
            FollowupVerdict(pool, doc);
            FollowupLength(pool, doc);
            WriteDoc(FollowupDoc, doc.ToString());
            Debug.Log("[BattleRedesign] wrote " + DocPath(FollowupDoc));
        }

        // 1 ---------------------------------------------------------------------------------
        private void FollowupWeak(List<Card> pool, StringBuilder doc)
        {
            doc.AppendLine("## 1. Variants A / B with Cinder Lash and Vital Spark IN the mirrored loadouts");
            doc.AppendLine();
            doc.AppendLine("Loadouts (same for both sides): Avatar10 = Cinder Lash, Vital Spark, Firestorm (3 slots); Avatar25 = Cinder Lash, Vital Spark, Fault Line, Stone Judgment (4 slots). BS33 v2 rules, 24-tick cap, 300 paired seeds. **A** = closure table (Cinder Lash 2, Vital Spark 2 ticks); **B** = both 1 tick. 'today' = the same loadout under today's rules (12 ticks, spells cost Energy).");
            doc.AppendLine();
            doc.AppendLine("| rules | policy | profile | casts/side (P/E) | cinder_lash + vital_spark casts/battle (both sides) | spell share of unit dmg | avg ticks | clash time 1x (s) | cap rate (both alive at cap) | true draw | KO |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (ProfileConfig profile in BattleRedesignScenarioRunner.DefaultProfiles)
            {
                string[] loadout = profile.AvatarLevel >= 20 ? new[] { "cinder_lash", "vital_spark", "fault_line", "stone_judgment" } : new[] { "cinder_lash", "vital_spark", "firestorm" };
                foreach (CasterPolicy policy in new[] { CasterPolicy.AiGated, CasterPolicy.HumanLike })
                {
                    var rows = new List<(string label, ScenarioKnobs k)>
                    {
                        ("today 12t", Base("today", policy)),
                        ("v2 A (2 tick)", V2("A", profile, false, policy, false)),
                        ("v2 B (1 tick)", V2("B", profile, false, policy, true)),
                    };
                    foreach ((string label, ScenarioKnobs k) in rows)
                    {
                        k.LoadoutIds = loadout; k.SlotCount = 0;
                        List<MatchRecord> r = Records(pool, profile, k, k);
                        ScenarioMetrics m = ScenarioMetrics.From(label, profile.Label, r);
                        double weak = r.Sum(x => x.Casts.Count(c => c.SpellId == "cinder_lash" || c.SpellId == "vital_spark")) / (double)Math.Max(1, r.Count);
                        doc.AppendLine($"| {label} | {(policy == CasterPolicy.AiGated ? "AI" : "human-like")} | {profile.Label} | {N(m.CastsPerSidePerBattle)} ({N(m.PlayerCastsPerBattle)}/{N(m.EnemyCastsPerBattle)}) | {N(weak)} | {P(m.SpellShareOfUnitDamage)} | {N(m.AverageTicks)} | {N(m.AverageTicks * ClashSeconds, "0.0")} | {P(m.CapRate)} | {P(m.TrueDrawRate)} | {P(m.KoRate)} |");
                    }
                }
            }

            doc.AppendLine();
        }

        // 2 ---------------------------------------------------------------------------------
        private void FollowupProbeB(List<Card> pool, StringBuilder doc)
        {
            doc.AppendLine("## 2. Probe (b) check: why exactly 3.00 kills");
            doc.AppendLine();
            doc.AppendLine("The enemy's FIRST cast, per battle (human-like policy, Novice loadout cut to 3 slots, player = 10 random rarity-1 cards with no spells, same seeds). 'units before' = player units alive just before that cast; 'cleared board' = the cast killed all of them. The four rows separate the two things that changed between the old 0.09 and the new 3.00: WHEN the first cast happens (BS33 order = before clash 1) and WHAT the units are (HP bonus, resistance).");
            doc.AppendLine();
            doc.AppendLine("| rows | enemy deck | battles | battles with a cast | first-cast tick avg (completed clashes) | most common first spell | units before avg | kills avg | cleared the whole board | kills >= 1 |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            List<Card> r1 = pool.Where(c => c.Rarity == 1 && !c.Retired).ToList();
            ProfileConfig profile = BattleRedesignScenarioRunner.DefaultProfiles[0];
            foreach (bool enemyR1 in new[] { false, true })
            {
                foreach (string kind in new[] { "today (native order, x1 HP)", "today HP + BS33 order", "v2 HP/resistance + native order", "full v2" })
                {
                    ScenarioKnobs pk = kind == "full v2" ? V2("p", profile, false, CasterPolicy.None) : Base("p", CasterPolicy.None);
                    pk.LoadoutIds = new string[0];
                    ScenarioKnobs ek = kind == "full v2" ? V2("e", profile, false, CasterPolicy.HumanLike) : Base("e", CasterPolicy.HumanLike);
                    ek.MaxCastsPerBattle = int.MaxValue;
                    if (kind == "today HP + BS33 order") { pk.Bs33Order = true; ek.Bs33Order = true; }
                    if (kind == "v2 HP/resistance + native order")
                    {
                        ScenarioKnobs v = V2("v", profile, false, CasterPolicy.HumanLike);
                        ek.HpBonusByRarity = v.HpBonusByRarity; ek.HpCap = v.HpCap; ek.ResistanceOf = v.ResistanceOf;
                        pk.HpBonusByRarity = v.HpBonusByRarity; pk.HpCap = v.HpCap; pk.ResistanceOf = v.ResistanceOf;
                    }

                    var setup = new MatchSetup
                    {
                        PlayerDeck = (p, r) => r1.OrderBy(_ => r.Next()).Take(10).ToList(),
                        EnemyDeck = enemyR1 ? (Func<List<Card>, System.Random, List<Card>>)((p, r) => r1.OrderBy(_ => r.Next()).Take(10).ToList()) : null,
                    };
                    List<MatchRecord> rec = Records(pool, profile, pk, ek, setup);
                    List<CastEvent> first = rec.Select(x => x.Casts.FirstOrDefault(c => !c.Player)).Where(c => c != null).ToList();
                    string common = first.Count == 0 ? "-" : first.GroupBy(c => c.SpellId ?? "?").OrderByDescending(g => g.Count()).First().Key + " (" + P(first.GroupBy(c => c.SpellId ?? "?").Max(g => g.Count()) / (double)first.Count) + ")";
                    doc.AppendLine($"| {kind} | {(enemyR1 ? "R1 pool" : "full pool")} | {rec.Count} | {first.Count} | {N(first.Count == 0 ? 0 : first.Average(c => (double)c.Tick))} | {common} | {N(first.Count == 0 ? 0 : first.Average(c => (double)c.UnitsBefore))} | {N(first.Count == 0 ? 0 : first.Average(c => (double)c.UnitsKilled))} | {P(first.Count == 0 ? 0 : first.Count(c => c.UnitsBefore > 0 && c.UnitsKilled == c.UnitsBefore) / (double)first.Count)} | {P(first.Count == 0 ? 0 : first.Count(c => c.UnitsKilled >= 1) / (double)first.Count)} |");
                }
            }

            doc.AppendLine();
            doc.AppendLine("Cast-by-cast sample (full v2, R1 pool, first 8 seeds): spell, completed clashes, units before, kills, unit HP removed.");
            doc.AppendLine();
            {
                ScenarioKnobs pk = V2("p", profile, false, CasterPolicy.None); pk.LoadoutIds = new string[0];
                ScenarioKnobs ek = V2("e", profile, false, CasterPolicy.HumanLike); ek.MaxCastsPerBattle = int.MaxValue;
                var setup = new MatchSetup
                {
                    PlayerDeck = (p, r) => r1.OrderBy(_ => r.Next()).Take(10).ToList(),
                    EnemyDeck = (p, r) => r1.OrderBy(_ => r.Next()).Take(10).ToList(),
                };
                foreach (MatchRecord x in Records(pool, profile, pk, ek, setup, 8))
                    doc.AppendLine($"- seed {x.Seed}: " + string.Join("; ", x.Casts.Where(c => !c.Player).Take(3).Select(c => $"{c.SpellId} t{c.Tick} before {c.UnitsBefore} killed {c.UnitsKilled} hp {c.UnitHp}")));
            }

            doc.AppendLine();
        }

        // 3 ---------------------------------------------------------------------------------
        private void FollowupVerdict(List<Card> pool, StringBuilder doc)
        {
            doc.AppendLine("## 3. Celestial Verdict alone, strike cap 2 on, player Avatar HP 320");
            doc.AppendLine();
            doc.AppendLine("Player: 10 starter cards, human-like, loadout = Celestial Verdict only (damage 150, 12-tick cooldown, earliest cast after 3 completed clashes), BS33 v2 rules, 24-tick cap, enemy casts nothing. Enemy deck = the stage's real deck; enemy Avatar HP 320 (asked) and 626 (BS33 commanderHp). 'Control' = identical battle with no player spell, same seeds. 'Strike decided' = seeds where the control did NOT end in a player KO win and the strike run did.");
            doc.AppendLine();
            doc.AppendLine("| stage | enemy Avatar HP | battles | P win (strike) | P win (control) | strikes cast avg | wins with <= 1 strike cast | KO tick avg / median / min / max (strike) | KO tick avg (control) | strike share of Avatar damage | strike decided |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            ProfileConfig profile = new ProfileConfig { Label = "Avatar1/Castle1", AvatarLevel = 1, CastleLevel = 1, Tier = AIDifficultyTier.Novice };
            foreach (string stageId in new[] { "1-1", "1-10" })
            {
                CampaignStageData stage = CampaignMapPresenter.GetStageForTests(stageId);
                if (stage == null || stage.enemyDeckCardIds == null) { doc.AppendLine($"| {stageId} | stage data unavailable | | | | | | | | | |"); continue; }
                foreach (int eHp in new[] { 320, 626 })
                {
                    var setup = new MatchSetup { PlayerDeck = (p, r) => DeckOf(p, StarterDeckIds), EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = 320, EnemyAvatarHp = eHp };
                    ScenarioKnobs pk = V2("strike", profile, false, CasterPolicy.HumanLike); pk.LoadoutIds = new[] { "celestial_verdict" }; pk.SlotCount = 0; pk.MaxCastsPerBattle = int.MaxValue;
                    ScenarioKnobs ck = V2("control", profile, false, CasterPolicy.None); ck.LoadoutIds = new string[0];
                    ScenarioKnobs ek = V2("enemy", profile, false, CasterPolicy.None); ek.LoadoutIds = new string[0];
                    List<MatchRecord> s = Records(pool, profile, pk, ek, setup);
                    List<MatchRecord> c = Records(pool, profile, ck, ek, setup);
                    List<int> ticks = s.Where(x => x.PlayerWon && x.End == EndKind.Ko).Select(x => x.WinnerTick).OrderBy(t => t).ToList();
                    List<MatchRecord> cw = c.Where(x => x.PlayerWon && x.End == EndKind.Ko).ToList();
                    int decided = s.Zip(c, (a, b) => a.PlayerWon && !(b.PlayerWon && b.End == EndKind.Ko)).Count(v => v);
                    double sa = s.Sum(x => (double)x.SpellAvatarHp), ca = s.Sum(x => (double)x.ClashAvatarHp);
                    doc.AppendLine($"| {stageId} | {eHp} | {s.Count} | {P(s.Count(x => x.PlayerWon) / (double)s.Count)} | {P(c.Count(x => x.PlayerWon) / (double)c.Count)} | {N(s.Average(x => (double)x.PlayerStrikes))} | {P(s.Count(x => x.PlayerWon && x.PlayerStrikes <= 1) / (double)Math.Max(1, s.Count(x => x.PlayerWon)))} | " +
                        $"{(ticks.Count == 0 ? "-" : N(ticks.Average()) + " / " + ticks[ticks.Count / 2] + " / " + ticks[0] + " / " + ticks[ticks.Count - 1])} | {N(cw.Count == 0 ? 0 : cw.Average(x => (double)x.WinnerTick))} | {P(sa + ca > 0 ? sa / (sa + ca) : 0)} | {decided} of {s.Count} |");
                }
            }

            doc.AppendLine();
        }

        // 4 ---------------------------------------------------------------------------------
        private void FollowupLength(List<Card> pool, StringBuilder doc)
        {
            doc.AppendLine("## 4. Battle-length lever test: Avatar HP multiplier x ramp delay x siege strength");
            doc.AppendLine();
            doc.AppendLine("BS33 v2 rules, variant A cooldowns, mirrored, **cap 60 ticks** (so the cap does not bind), reinforcement windows every 4 ticks to 56, commander cast cap 8, strike cap 2. Levers (test-project only): **Avatar HP x** = both Avatars' starting HP multiplied; **ramp delay d** = the resolver is given `tick - d`, so the overtime multipliers (x1.5 from tick 7, x2 from tick 10) and the exposed-Avatar siege (from tick 7) all start d ticks later (7+d / 10+d); **siege fraction** = resolver `ExposedAvatarSiegeFraction`, 6% (default) or 3% of the Avatar's own max HP per tick, scaled by the same overtime curve. 'stalled battle' = at least 3 consecutive ticks with zero unit damage and zero Avatar damage; 'stall ticks' = average such ticks per battle. 100 paired seeds per row.");
            doc.AppendLine();
            doc.AppendLine("| profile | spells | Avatar HP x | ramp delay d (overtime / late / siege start) | siege % | battles | avg ticks | p10 / p90 | KO | cap (60) | true draw | stalled battles | stall ticks avg | casts/side |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (ProfileConfig profile in BattleRedesignScenarioRunner.DefaultProfiles)
            {
                foreach (CasterPolicy policy in new[] { CasterPolicy.None, CasterPolicy.AiGated, CasterPolicy.HumanLike })
                {
                    foreach (double hp in new[] { 1.0, 2.0, 3.0 })
                    {
                        foreach (int d in new[] { 0, 12, 24 })
                        {
                            foreach (float siege in new[] { 0.06f, 0.03f })
                            {
                                ScenarioKnobs k = V2("lever", profile, true, policy, false);
                                k.MaxTicks = 60;
                                k.ReinforcementWindows = Enumerable.Range(1, 14).Select(i => i * 4).ToArray();
                                k.AvatarHpMultiplier = hp; k.TickShift = d; k.SiegeFraction = siege;
                                List<MatchRecord> r = Records(pool, profile, k, k, null, 100);
                                ScenarioMetrics m = ScenarioMetrics.From("lever", profile.Label, r);
                                doc.AppendLine($"| {profile.Label} | {(policy == CasterPolicy.None ? "off" : policy == CasterPolicy.AiGated ? "AI" : "human-like")} | x{N(hp, "0")} | {d} ({7 + d} / {10 + d} / {7 + d}) | {N(siege * 100, "0")}% | {m.Battles} | {N(m.AverageTicks, "0.0")} | {N(m.P10Ticks, "0")} / {N(m.P90Ticks, "0")} | {P(m.KoRate)} | {P(m.CapRate)} | {P(m.TrueDrawRate)} | {P(m.StallRate)} | {N(m.AverageStallTicks, "0.0")} | {N(m.CastsPerSidePerBattle)} |");
                            }
                        }
                    }
                }
            }

            doc.AppendLine();
        }

        // ------------------------------------------------------------------ P1467 grid
        private const string GridDoc = "BATTLE_REDESIGN_GRID_P1467_2026-11-17.md";
        private const int GridBattles = 150;

        private static ScenarioKnobs GridCell(ProfileConfig profile, CasterPolicy policy, double avatarHp, double unitHpPost, bool warmup = true, int shift = 11, int cap = 28)
        {
            ScenarioKnobs k = V2("cell", profile, false, policy, false);
            k.MaxTicks = cap;
            k.EarliestCastCompleted = warmup ? 3 : 0;      // no cast before 3 completed clashes: the first spell lands before clash 4
            k.TickShift = shift;                          // overtime 7+shift, late overtime 10+shift, siege 7+shift
            k.AvatarHpMultiplier = avatarHp;
            k.HpPostMultiplier = unitHpPost;
            k.ReinforcementWindows = new[] { 4, 8, 12, 16, 20, 24 };
            return k;
        }

        [Test]
        public void V2_Grid_P1467_WritesTheReport()
        {
            List<Card> pool = LoadPool();
            var doc = new StringBuilder();
            doc.AppendLine("# Battle redesign - grid (P1467)");
            doc.AppendLine();
            doc.AppendLine("Same harness and BS33 v2 rules as the earlier docs (variant A cooldowns, minimum cooldown 2, spells cost no Energy, Energy option C reinforcement at windows 4/8/12/16/20/24, commander cast cap 5 per side, AvatarStrike cap 2). Added for this grid:");
            doc.AppendLine("- **Spell warm-up**: no commander spell before 3 completed clashes (clashes 1-3 are spell-free); the earliest spell damage lands before clash 4. One cast per side per tick (the loop's rule). Applies to both sides and both policies.");
            doc.AppendLine("- **Overtime start tick 18**: the resolver is given `tick - 11`, so overtime x1.5 starts at tick 18, late overtime x2 at tick 21 and the exposed-Avatar siege at tick 18; siege strength unchanged (6% of the Avatar's own max HP per tick, scaled by the overtime curve).");
            doc.AppendLine("- **Hard normal cap tick 28**: an undecided battle at tick 28 is settled on Avatar HP fraction.");
            doc.AppendLine("- **Avatar HP** x2 / x2.5 / x3 (both Avatars). **Unit HP**: the BS33 rarity bonus (+1 R1-3, +2 R4-7, capped at 12), then, for the two right-hand columns, multiplied by 1.25 / 1.5 and rounded half up (the x1.25/x1.5 is applied after the cap, so a unit can exceed 12). Lane bonuses come on top as before.");
            doc.AppendLine($"- {GridBattles} paired seeds per row. Seconds = ticks x {ClashSeconds} (1x speed). 'stalled' = a run of >= 3 consecutive ticks with zero unit and zero Avatar damage (the earlier measured 12-33% figure used the same definition). 'cap' = both Avatars alive at tick 28. 'spell share' = share of unit HP removed by spells.");
            doc.AppendLine();

            var cells = new List<(string label, double av, double hp)>();
            cells.Add(("REF Avatar x1, unit +v2", 1.0, 1.0));
            foreach (double av in new[] { 2.0, 2.5, 3.0 })
                foreach (double hp in new[] { 1.0, 1.25, 1.5 })
                    cells.Add(($"Avatar x{av:0.0#}, unit +v2" + (hp > 1.0 ? $" x{hp:0.00}" : ""), av, hp));

            doc.AppendLine("## 1. Mirrored battles per cell");
            doc.AppendLine();
            doc.AppendLine("| cell | profile | policy | avg ticks | seconds 1x | p90 ticks | stalled battles | stall ticks avg | true draw | cap rate (28) | KO | spell share unit dmg | casts/side |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach ((string label, double av, double hp) in cells)
                foreach (ProfileConfig profile in BattleRedesignScenarioRunner.DefaultProfiles)
                    foreach (CasterPolicy policy in new[] { CasterPolicy.AiGated, CasterPolicy.HumanLike })
                    {
                        ScenarioKnobs k = GridCell(profile, policy, av, hp);
                        ScenarioMetrics m = ScenarioMetrics.From(label, profile.Label, Records(pool, profile, k, k, null, GridBattles));
                        doc.AppendLine($"| {label} | {profile.Label} | {(policy == CasterPolicy.AiGated ? "AI" : "human-like")} | {N(m.AverageTicks, "0.0")} | {N(m.AverageTicks * ClashSeconds, "0")} | {N(m.P90Ticks, "0")} | {P(m.StallRate)} | {N(m.AverageStallTicks, "0.0")} | {P(m.TrueDrawRate)} | {P(m.CapRate)} | {P(m.KoRate)} | {P(m.SpellShareOfUnitDamage)} | {N(m.CastsPerSidePerBattle)} |");
                    }

            doc.AppendLine();
            doc.AppendLine("## 2. Chapter 1 clear time (Avatar1/Castle1, player = the 10 starter cards, human-like, loadout Firestorm + Mend + War Cry)");
            doc.AppendLine();
            doc.AppendLine("Enemy = the stage's real deck. Enemy AI per BS: **1-1** no spells; **1-2** one support spell (Vital Spark); **1-3** one spell (Cinder Lash, lane damage 2); no enemy cast before clash 4 (and no player cast before clash 4, the warm-up). Avatar HP: player 320 x A, enemy 626 x A (stage scaling not applied). Clear time = tick of the player's KO win (average over player KO wins); a win is a KO or the higher Avatar HP at tick 28.");
            doc.AppendLine();
            doc.AppendLine("| cell | stage | battles | player win | clear tick avg | clear seconds 1x | p90 ticks | stalled battles | enemy casts avg | player casts avg |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            ProfileConfig ch1 = new ProfileConfig { Label = "Avatar1/Castle1", AvatarLevel = 1, CastleLevel = 1, Tier = AIDifficultyTier.Novice };
            foreach ((string label, double av, double hp) in cells)
            {
                foreach ((string stageId, string[] enemyIds) in new[] { ("1-1", new string[0]), ("1-2", new[] { "vital_spark" }), ("1-3", new[] { "cinder_lash" }) })
                {
                    CampaignStageData stage = CampaignMapPresenter.GetStageForTests(stageId);
                    if (stage == null || stage.enemyDeckCardIds == null) { doc.AppendLine($"| {label} | {stageId} | stage data unavailable | | | | | | | |"); continue; }
                    var setup = new MatchSetup { PlayerDeck = (p, r) => DeckOf(p, StarterDeckIds), EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = 320, EnemyAvatarHp = 626 };
                    ScenarioKnobs pk = GridCell(ch1, CasterPolicy.HumanLike, av, hp);
                    pk.LoadoutIds = new[] { "firestorm", "mend", "war_cry" }; pk.SlotCount = 0; pk.MaxCastsPerBattle = int.MaxValue;
                    ScenarioKnobs ek = GridCell(ch1, enemyIds.Length == 0 ? CasterPolicy.None : CasterPolicy.AiGated, av, hp);
                    ek.LoadoutIds = enemyIds; ek.SlotCount = 0;
                    List<MatchRecord> r = Records(pool, ch1, pk, ek, setup, GridBattles);
                    ScenarioMetrics m = ScenarioMetrics.From(label, ch1.Label, r);
                    doc.AppendLine($"| {label} | {stageId} | {m.Battles} | {P(m.PlayerWinRate)} | {N(m.AverageVictoryTick, "0.0")} | {N(m.AverageVictoryTick * ClashSeconds, "0")} | {N(m.P90Ticks, "0")} | {P(m.StallRate)} | {N(m.EnemyCastsPerBattle)} | {N(m.PlayerCastsPerBattle)} |");
                }
            }

            doc.AppendLine();
            doc.AppendLine("## 3. Per-rarity win rate");
            doc.AppendLine();
            doc.AppendLine("Player deck = 10 random cards of ONE rarity (fewer if the pool has fewer; the card count is shown), human-like, Avatar25/Castle15 profile; enemy deck = 10 random cards from the whole pool, human-like. 60 paired seeds per cell and rarity. Win = KO or higher Avatar HP at tick 28; draw = both die together or equal HP at the cap. Read the columns across a row: a flat row means rarity does not matter in that cell.");
            doc.AppendLine();
            doc.AppendLine("| cell | R1 | R2 | R3 | R4 | R5 | R6 | R7 |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|");
            ProfileConfig mid = BattleRedesignScenarioRunner.DefaultProfiles[1];
            foreach ((string label, double av, double hp) in cells)
            {
                var cols = new List<string>();
                for (int rarity = 1; rarity <= 7; rarity++)
                {
                    List<Card> rr = pool.Where(c => c.Rarity == rarity && !c.Retired).ToList();
                    if (rr.Count < 3) { cols.Add($"n/a ({rr.Count} cards)"); continue; }
                    var setup = new MatchSetup { PlayerDeck = (p, r) => rr.OrderBy(_ => r.Next()).Take(10).ToList() };
                    ScenarioKnobs k = GridCell(mid, CasterPolicy.HumanLike, av, hp);
                    ScenarioMetrics m = ScenarioMetrics.From(label, mid.Label, Records(pool, mid, k, k, setup, 60));
                    cols.Add($"{P(m.PlayerWinRate)} (draw {P(m.TrueDrawRate)}; {Math.Min(10, rr.Count)} cards)");
                }

                doc.AppendLine($"| {label} | {string.Join(" | ", cols)} |");
            }

            doc.AppendLine();
            WriteDoc(GridDoc, doc.ToString());
            Debug.Log("[BattleRedesign] wrote " + DocPath(GridDoc));
        }

        // ------------------------------------------------------------------ P1474
        private const string P1474Doc = "BATTLE_REDESIGN_P1474_2026-11-17.md";

        [Test]
        public void V2_P1474_WritesTheReport()
        {
            List<Card> pool = LoadPool();
            var doc = new StringBuilder();
            doc.AppendLine("# Battle redesign - P1474 (per-rarity diagnosis, Chapter 1 limits)");
            doc.AppendLine();
            doc.AppendLine("Grid cell used where a cell is needed: Avatar HP x2, unit HP +v2, warm-up (first cast before clash 4), overtime start 18, cap 28, human-like both sides (see `BATTLE_REDESIGN_GRID_P1467_2026-11-17.md`).");
            doc.AppendLine();
            ProfileConfig mid = BattleRedesignScenarioRunner.DefaultProfiles[1];

            doc.AppendLine("## 1. Why the per-rarity table was not credible");
            doc.AppendLine();
            doc.AppendLine("Player deck = ONE rarity (up to 10 cards of it, fewer if the pool has fewer); enemy deck = 10 random cards from the whole pool. 'as played' = the normal opening Resource budget (Avatar25/Castle15). 'free' = both sides get enough Resource to deploy their whole dealt hand, which removes Resource cost from the comparison and leaves card quality. Power = sum of Attack + Health of the units on the board at lock-in (after the v2 HP bonus). 60 paired seeds per row.");
            doc.AppendLine();
            doc.AppendLine("| deck rarity | cards in pool | avg Resource cost | avg Attack | avg Health | formation | player units deployed | player power | enemy units deployed | enemy power | player win | draw |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (bool free in new[] { false, true })
                for (int rarity = 1; rarity <= 7; rarity++)
                {
                    List<Card> rr = pool.Where(c => c.Rarity == rarity && !c.Retired).ToList();
                    if (rr.Count < 3) { doc.AppendLine($"| R{rarity} | {rr.Count} | too few | | | | | | | | | |"); continue; }
                    var setup = new MatchSetup { FreeFormation = free, PlayerDeck = (p, r) => rr.OrderBy(_ => r.Next()).Take(10).ToList() };
                    ScenarioKnobs k = GridCell(mid, CasterPolicy.HumanLike, 2.0, 1.0);
                    List<MatchRecord> rec = Records(pool, mid, k, k, setup, 60);
                    ScenarioMetrics m = ScenarioMetrics.From("r", mid.Label, rec);
                    doc.AppendLine($"| R{rarity} | {rr.Count} | {N(rr.Average(c => (double)c.ResourceCost), "0.0")} | {N(rr.Average(c => (double)c.Attack), "0.0")} | {N(rr.Average(c => (double)c.Health), "0.0")} | {(free ? "free" : "as played")} | {N(rec.Average(x => (double)x.PlayerDeployed), "0.0")} | {N(rec.Average(x => (double)x.PlayerPower), "0")} | {N(rec.Average(x => (double)x.EnemyDeployed), "0.0")} | {N(rec.Average(x => (double)x.EnemyPower), "0")} | {P(m.PlayerWinRate)} | {P(m.TrueDrawRate)} |");
                }

            doc.AppendLine();
            doc.AppendLine("## 2. Usable table: rarity-only deck vs rarity-only deck, free formation (row = player, column = enemy; player win %, draws counted as not a win)");
            doc.AppendLine();
            doc.AppendLine("40 paired seeds per cell. Both sides deploy their whole dealt hand (up to 9 units); the only difference is the cards.");
            doc.AppendLine();
            doc.AppendLine("| player vs enemy | R1 | R2 | R3 | R4 | R5 | R6 | R7 | row average |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|");
            for (int a = 1; a <= 7; a++)
            {
                List<Card> ra = pool.Where(c => c.Rarity == a && !c.Retired).ToList();
                var cols = new List<string>();
                var vals = new List<double>();
                for (int b = 1; b <= 7; b++)
                {
                    List<Card> rb = pool.Where(c => c.Rarity == b && !c.Retired).ToList();
                    if (ra.Count < 3 || rb.Count < 3) { cols.Add("n/a"); continue; }
                    var setup = new MatchSetup
                    {
                        FreeFormation = true,
                        PlayerDeck = (p, r) => ra.OrderBy(_ => r.Next()).Take(10).ToList(),
                        EnemyDeck = (p, r) => rb.OrderBy(_ => r.Next()).Take(10).ToList(),
                    };
                    ScenarioKnobs k = GridCell(mid, CasterPolicy.HumanLike, 2.0, 1.0);
                    ScenarioMetrics m = ScenarioMetrics.From("x", mid.Label, Records(pool, mid, k, k, setup, 40));
                    cols.Add(P(m.PlayerWinRate));
                    vals.Add(m.PlayerWinRate);
                }

                doc.AppendLine($"| R{a} ({ra.Count} cards) | {string.Join(" | ", cols)} | {(vals.Count == 0 ? "n/a" : P(vals.Average()))} |");
            }

            doc.AppendLine();
            doc.AppendLine("## 3. Chapter 1 AI limits: were they applied, and clear times");
            doc.AppendLine();
            doc.AppendLine("What the P1467 grid applied: 1-1 enemy policy None and an empty loadout (zero slots); 1-2 one slot = Vital Spark; 1-3 one slot = Cinder Lash (LaneDamage, magnitude 2 in the catalog), no enemy cast before 3 completed clashes (the first cast lands before clash 4). Because the loadout holds only that one spell, no AvatarStrike, silence, draw or reposition can be chosen. What was NOT limited: how OFTEN the one spell is cast. Cinder Lash has a 2-tick cooldown and the AI casts it on a 45% roll each tick it is ready, capped at 5 casts per side, so over a 13-17 tick battle it casts 2.6-4.3 times. The table re-checks the limits from the cast log (violations = enemy casts that are before clash 4, a different spell, an AvatarStrike, or on 1-3 not a lane-damage spell) and adds a variant with a hard cap of 2 casts per battle for the 1-3 enemy (my reading of a possible limit, not a BS number).");
            doc.AppendLine();
            doc.AppendLine("| Avatar HP | unit HP | stage | enemy cast cap | battles | player win | clear tick avg | clear seconds (2.9 s/tick) | p90 ticks | enemy casts avg | limit violations |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            ProfileConfig ch1 = new ProfileConfig { Label = "Avatar1/Castle1", AvatarLevel = 1, CastleLevel = 1, Tier = AIDifficultyTier.Novice };
            foreach (double av in new[] { 2.0, 2.5, 3.0 })
                foreach (double hp in new[] { 1.0, 1.5 })
                    foreach ((string stageId, string[] enemyIds) in new[] { ("1-1", new string[0]), ("1-2", new[] { "vital_spark" }), ("1-3", new[] { "cinder_lash" }) })
                        foreach (int castCap in stageId == "1-3" ? new[] { 5, 2 } : new[] { 5 })
                        {
                            CampaignStageData stage = CampaignMapPresenter.GetStageForTests(stageId);
                            if (stage == null || stage.enemyDeckCardIds == null) continue;
                            var setup = new MatchSetup { PlayerDeck = (p, r) => DeckOf(p, StarterDeckIds), EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = 320, EnemyAvatarHp = 626 };
                            ScenarioKnobs pk = GridCell(ch1, CasterPolicy.HumanLike, av, hp);
                            pk.LoadoutIds = new[] { "firestorm", "mend", "war_cry" }; pk.SlotCount = 0; pk.MaxCastsPerBattle = int.MaxValue;
                            ScenarioKnobs ek = GridCell(ch1, enemyIds.Length == 0 ? CasterPolicy.None : CasterPolicy.AiGated, av, hp);
                            ek.LoadoutIds = enemyIds; ek.SlotCount = 0; ek.MaxCastsPerBattle = castCap;
                            List<MatchRecord> r = Records(pool, ch1, pk, ek, setup, GridBattles);
                            ScenarioMetrics m = ScenarioMetrics.From("c", ch1.Label, r);
                            int viol = r.Sum(x => x.Casts.Count(c => !c.Player && (c.Tick < 3 || enemyIds.Length == 0 || c.SpellId != enemyIds[0] || c.Effect == SpellEffect.AvatarStrike || (stageId == "1-3" && c.Effect != SpellEffect.LaneDamage))));
                            doc.AppendLine($"| x{av:0.0#} | +v2{(hp > 1 ? " x1.50" : "")} | {stageId} | {(stageId == "1-3" ? castCap.ToString() : "n/a")} | {m.Battles} | {P(m.PlayerWinRate)} | {N(m.AverageVictoryTick, "0.0")} | {N(m.AverageVictoryTick * ClashSeconds, "0")} | {N(m.P90Ticks, "0")} | {N(m.EnemyCastsPerBattle)} | {viol} |");
                        }

            doc.AppendLine();
            WriteDoc(P1474Doc, doc.ToString());
            Debug.Log("[BattleRedesign] wrote " + DocPath(P1474Doc));
        }

        [Test]
        public void V2_P1474b_RarityFix_WritesTheReport()
        {
            List<Card> pool = LoadPool();
            var doc = new StringBuilder();
            doc.AppendLine("# Battle redesign - P1474b (per-rarity, enemy deployed with the same routine as the player)");
            doc.AppendLine();
            doc.AppendLine("Grid cell used where a cell is needed: Avatar HP x2, unit HP +v2, warm-up (first cast before clash 4), overtime start 18, cap 28, human-like both sides (see `BATTLE_REDESIGN_GRID_P1467_2026-11-17.md`).");
            doc.AppendLine();
            ProfileConfig mid = BattleRedesignScenarioRunner.DefaultProfiles[1];

            doc.AppendLine("## 1. Per-rarity deck vs random pool deck, both sides deployed by the same routine");
            doc.AppendLine();
            doc.AppendLine("Player deck = ONE rarity (up to 10 cards of it, fewer if the pool has fewer); enemy deck = 10 random cards from the whole pool. 'as played' = the normal opening Resource budget (Avatar25/Castle15). 'free' = both sides get enough Resource to deploy their whole dealt hand, which removes Resource cost from the comparison and leaves card quality. Power = sum of Attack + Health of the units on the board at lock-in (after the v2 HP bonus). 60 paired seeds per row.");
            doc.AppendLine();
            doc.AppendLine("| deck rarity | cards in pool | avg Resource cost | avg Attack | avg Health | formation | player units deployed | player power | enemy units deployed | enemy power | player win | draw |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (bool free in new[] { false, true })
                for (int rarity = 1; rarity <= 7; rarity++)
                {
                    List<Card> rr = pool.Where(c => c.Rarity == rarity && !c.Retired).ToList();
                    if (rr.Count < 3) { doc.AppendLine($"| R{rarity} | {rr.Count} | too few | | | | | | | | | |"); continue; }
                    var setup = new MatchSetup { FreeFormation = free, SymmetricDeploy = true, PlayerDeck = (p, r) => rr.OrderBy(_ => r.Next()).Take(10).ToList() };
                    ScenarioKnobs k = GridCell(mid, CasterPolicy.HumanLike, 2.0, 1.0);
                    List<MatchRecord> rec = Records(pool, mid, k, k, setup, 60);
                    ScenarioMetrics m = ScenarioMetrics.From("r", mid.Label, rec);
                    doc.AppendLine($"| R{rarity} | {rr.Count} | {N(rr.Average(c => (double)c.ResourceCost), "0.0")} | {N(rr.Average(c => (double)c.Attack), "0.0")} | {N(rr.Average(c => (double)c.Health), "0.0")} | {(free ? "free" : "as played")} | {N(rec.Average(x => (double)x.PlayerDeployed), "0.0")} | {N(rec.Average(x => (double)x.PlayerPower), "0")} | {N(rec.Average(x => (double)x.EnemyDeployed), "0.0")} | {N(rec.Average(x => (double)x.EnemyPower), "0")} | {P(m.PlayerWinRate)} | {P(m.TrueDrawRate)} |");
                }

            doc.AppendLine();
            doc.AppendLine("## 2. Usable table: rarity-only deck vs rarity-only deck, free formation (row = player, column = enemy; player win %, draws counted as not a win)");
            doc.AppendLine();
            doc.AppendLine("40 paired seeds per cell. Both sides deploy their whole dealt hand (up to 9 units); the only difference is the cards.");
            doc.AppendLine();
            doc.AppendLine("| player vs enemy | R1 | R2 | R3 | R4 | R5 | R6 | R7 | row average |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|");
            for (int a = 1; a <= 7; a++)
            {
                List<Card> ra = pool.Where(c => c.Rarity == a && !c.Retired).ToList();
                var cols = new List<string>();
                var vals = new List<double>();
                for (int b = 1; b <= 7; b++)
                {
                    List<Card> rb = pool.Where(c => c.Rarity == b && !c.Retired).ToList();
                    if (ra.Count < 3 || rb.Count < 3) { cols.Add("n/a"); continue; }
                    var setup = new MatchSetup
                    {
                        FreeFormation = true, SymmetricDeploy = true,
                        PlayerDeck = (p, r) => ra.OrderBy(_ => r.Next()).Take(10).ToList(),
                        EnemyDeck = (p, r) => rb.OrderBy(_ => r.Next()).Take(10).ToList(),
                    };
                    ScenarioKnobs k = GridCell(mid, CasterPolicy.HumanLike, 2.0, 1.0);
                    ScenarioMetrics m = ScenarioMetrics.From("x", mid.Label, Records(pool, mid, k, k, setup, 40));
                    cols.Add(P(m.PlayerWinRate));
                    vals.Add(m.PlayerWinRate);
                }

                doc.AppendLine($"| R{a} ({ra.Count} cards) | {string.Join(" | ", cols)} | {(vals.Count == 0 ? "n/a" : P(vals.Average()))} |");
            }

            doc.AppendLine();
            doc.AppendLine();
            WriteDoc(P1474bDoc, doc.ToString());
            Debug.Log("[BattleRedesign] wrote " + DocPath(P1474bDoc));
        }

        private const string P1474bDoc = "BATTLE_REDESIGN_P1474B_RARITY_2026-11-17.md";

        // ------------------------------------------------------------------ P1480
        private const string P1480Doc = "BATTLE_REDESIGN_P1480_2026-11-17.md";

        private static List<Card> MixDeck(List<Card> pool, int[] countsByRarity, System.Random r)
        {
            var deck = new List<Card>();
            for (int rarity = 1; rarity < countsByRarity.Length; rarity++)
                deck.AddRange(pool.Where(c => c.Rarity == rarity && !c.Retired).OrderBy(_ => r.Next()).Take(countsByRarity[rarity]));
            return deck;
        }

        [Test]
        public void V2_P1480_WritesTheReport()
        {
            List<Card> pool = LoadPool();
            var doc = new StringBuilder();
            doc.AppendLine("# Battle redesign - P1480 (rarity matrix detail, slot weights, mixed decks, Chapter 1 cap 1)");
            doc.AppendLine();
            doc.AppendLine("Cell rules where one is needed: Avatar HP x2, unit HP +v2, warm-up, overtime start 18, cap 28, human-like both sides (P1467 grid). Both sides are deployed by the same routine (`SymmetricDeploy`).");
            doc.AppendLine();

            // ---- 2. slot weights from the code
            doc.AppendLine("## 2. Lane slot weights (read from the code)");
            doc.AppendLine();
            doc.AppendLine("`Card.SlotWeight => Rarity >= 5 ? 2 : 1`; `LaneState.MaxSlots = 3`; `LaneState.HasRoomFor(card) => card.SlotWeight <= FreeSlots`.");
            doc.AppendLine();
            doc.AppendLine("| rarity | slot weight (measured from the loaded cards) | max units of that rarity in one lane | max units on a 3-lane board |");
            doc.AppendLine("|---|---|---|---|");
            for (int rarity = 1; rarity <= 7; rarity++)
            {
                List<int> w = pool.Where(c => c.Rarity == rarity && !c.Retired).Select(c => c.SlotWeight).Distinct().OrderBy(x => x).ToList();
                int weight = w.Count == 0 ? 0 : w[0];
                int perLane = weight == 0 ? 0 : 3 / weight;
                doc.AppendLine($"| R{rarity} | {string.Join("/", w)} | {perLane} | {perLane * 3} |");
            }

            doc.AppendLine();
            doc.AppendLine("So a rarity-5+ card takes 2 of a lane's 3 slots: two of them never fit in one lane (4 > 3), a lane holds at most one 5+ card plus one rarity 1-4 card (2 + 1), and a deck of only R5-R7 can field 3 units. The measured deployed units in the earlier tables (R5-R7 = 3.0, R1-R4 = 8-9) match this exactly.");
            doc.AppendLine();

            // ---- 1. matrix with draws and both-wiped
            doc.AppendLine("## 1. Rarity-only deck vs rarity-only deck: win / loss / draw and both-wiped-in-clash-1 per cell");
            doc.AppendLine();
            doc.AppendLine("Free formation (Resource not binding), same deploy routine both sides, 40 paired seeds per cell. Cell = player win / enemy win / true draw (both die together or equal HP at the cap); 'wiped1' = share of battles in which neither side had a living unit after clash 1; 'stall' = share with a run of >= 3 zero-damage ticks.");
            doc.AppendLine();
            doc.AppendLine("| player vs enemy | R1 | R2 | R3 | R4 | R5 | R6 | R7 |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|");
            ProfileConfig mid = BattleRedesignScenarioRunner.DefaultProfiles[1];
            for (int a = 1; a <= 7; a++)
            {
                List<Card> ra = pool.Where(c => c.Rarity == a && !c.Retired).ToList();
                var cols = new List<string>();
                for (int b = 1; b <= 7; b++)
                {
                    List<Card> rb = pool.Where(c => c.Rarity == b && !c.Retired).ToList();
                    var setup = new MatchSetup
                    {
                        FreeFormation = true, SymmetricDeploy = true,
                        PlayerDeck = (p, r) => ra.OrderBy(_ => r.Next()).Take(10).ToList(),
                        EnemyDeck = (p, r) => rb.OrderBy(_ => r.Next()).Take(10).ToList(),
                    };
                    ScenarioKnobs k = GridCell(mid, CasterPolicy.HumanLike, 2.0, 1.0);
                    List<MatchRecord> rec = Records(pool, mid, k, k, setup, 40);
                    ScenarioMetrics m = ScenarioMetrics.From("x", mid.Label, rec);
                    double wiped = rec.Count(x => x.BothWipedAfterClash1) / (double)rec.Count;
                    cols.Add($"{P(m.PlayerWinRate)} / {P(m.EnemyWinRate)} / {P(m.TrueDrawRate)}; wiped1 {P(wiped)}; stall {P(m.StallRate)}; {N(m.AverageTicks, "0.0")}t");
                }

                doc.AppendLine($"| R{a} ({ra.Count} cards) | {string.Join(" | ", cols)} |");
            }

            doc.AppendLine();

            // ---- 3. mixed decks by level band
            doc.AppendLine("## 3. Mixed-rarity decks by player-level band");
            doc.AppendLine();
            doc.AppendLine("Opposition = a random 10-card deck from the whole pool (same as the earlier per-rarity tables), same deploy routine, **as-played Resource** for the band, human-like both sides, Avatar x2, unit +v2, 60 paired seeds. Decks (cards per rarity R1..R7): **Starter-like** 4/3/3/0/0/0/0; **Mid** 0/2/3/3/2/0/0; **Balanced** 1/2/2/2/1/1/1; **Top** 0/0/0/3/3/2/2. 'random pool' = the player also uses a random pool deck, as a symmetry check (should be near 50%). Bands: Avatar/Castle level 5/5, 10/10, 25/15, 40/25. Power = sum of Attack + Health of the units on the board at lock-in.");
            doc.AppendLine();
            doc.AppendLine("| band | player deck | player win | enemy win | draw | player units | player power | enemy units | enemy power | avg ticks | stalled |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            var bands = new[]
            {
                new ProfileConfig { Label = "Avatar5/Castle5", AvatarLevel = 5, CastleLevel = 5, Tier = AIDifficultyTier.Novice },
                new ProfileConfig { Label = "Avatar10/Castle10", AvatarLevel = 10, CastleLevel = 10, Tier = AIDifficultyTier.Novice },
                new ProfileConfig { Label = "Avatar25/Castle15", AvatarLevel = 25, CastleLevel = 15, Tier = AIDifficultyTier.Apprentice },
                new ProfileConfig { Label = "Avatar40/Castle25", AvatarLevel = 40, CastleLevel = 25, Tier = AIDifficultyTier.Veteran },
            };
            var mixes = new List<(string name, int[] counts)>
            {
                ("random pool (symmetry check)", null),
                ("Starter-like 4/3/3/0/0/0/0", new[] { 0, 4, 3, 3, 0, 0, 0, 0 }),
                ("Mid 0/2/3/3/2/0/0", new[] { 0, 0, 2, 3, 3, 2, 0, 0 }),
                ("Balanced 1/2/2/2/1/1/1", new[] { 0, 1, 2, 2, 2, 1, 1, 1 }),
                ("Top 0/0/0/3/3/2/2", new[] { 0, 0, 0, 0, 3, 3, 2, 2 }),
            };
            foreach (ProfileConfig band in bands)
                foreach ((string name, int[] counts) in mixes)
                {
                    var setup = new MatchSetup
                    {
                        SymmetricDeploy = true,
                        PlayerDeck = counts == null ? (Func<List<Card>, System.Random, List<Card>>)null : ((p, r) => MixDeck(p, counts, r)),
                    };
                    ScenarioKnobs k = GridCell(band, CasterPolicy.HumanLike, 2.0, 1.0);
                    List<MatchRecord> rec = Records(pool, band, k, k, setup, 60);
                    ScenarioMetrics m = ScenarioMetrics.From("m", band.Label, rec);
                    doc.AppendLine($"| {band.Label} | {name} | {P(m.PlayerWinRate)} | {P(m.EnemyWinRate)} | {P(m.TrueDrawRate)} | {N(rec.Average(x => (double)x.PlayerDeployed), "0.0")} | {N(rec.Average(x => (double)x.PlayerPower), "0")} | {N(rec.Average(x => (double)x.EnemyDeployed), "0.0")} | {N(rec.Average(x => (double)x.EnemyPower), "0")} | {N(m.AverageTicks, "0.0")} | {P(m.StallRate)} |");
                }

            doc.AppendLine();

            // ---- 4. Chapter 1, stage 1-3, hard cap of 1 enemy cast
            doc.AppendLine("## 4. Chapter 1 stage 1-3 with a hard cap of 1 enemy cast per battle");
            doc.AppendLine();
            doc.AppendLine("Enemy: Cinder Lash only (lane damage 2), no cast before clash 4, at most 1 cast per battle. Player: 10 starter cards, Firestorm + Mend + War Cry, human-like. Avatar HP: player 320 x A, enemy 626 x A. Grid-cell rules otherwise (warm-up, overtime 18, cap 28). 150 paired seeds. Violations = enemy casts before clash 4, a different spell or a non-lane-damage spell.");
            doc.AppendLine();
            doc.AppendLine("| Avatar HP | unit HP | battles | player win | clear tick avg | clear seconds (2.9 s/tick) | p90 ticks | enemy casts avg | violations |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|");
            ProfileConfig ch1 = new ProfileConfig { Label = "Avatar1/Castle1", AvatarLevel = 1, CastleLevel = 1, Tier = AIDifficultyTier.Novice };
            CampaignStageData s13 = CampaignMapPresenter.GetStageForTests("1-3");
            foreach (double av in new[] { 2.0, 2.5, 3.0 })
                foreach (double hp in new[] { 1.0, 1.5 })
                {
                    if (s13 == null || s13.enemyDeckCardIds == null) { doc.AppendLine("| stage 1-3 data unavailable | | | | | | | | |"); break; }
                    var setup = new MatchSetup { PlayerDeck = (p, r) => DeckOf(p, StarterDeckIds), EnemyDeck = (p, r) => DeckOf(p, s13.enemyDeckCardIds), PlayerAvatarHp = 320, EnemyAvatarHp = 626 };
                    ScenarioKnobs pk = GridCell(ch1, CasterPolicy.HumanLike, av, hp);
                    pk.LoadoutIds = new[] { "firestorm", "mend", "war_cry" }; pk.SlotCount = 0; pk.MaxCastsPerBattle = int.MaxValue;
                    ScenarioKnobs ek = GridCell(ch1, CasterPolicy.AiGated, av, hp);
                    ek.LoadoutIds = new[] { "cinder_lash" }; ek.SlotCount = 0; ek.MaxCastsPerBattle = 1;
                    List<MatchRecord> r = Records(pool, ch1, pk, ek, setup, GridBattles);
                    ScenarioMetrics m = ScenarioMetrics.From("c", ch1.Label, r);
                    int viol = r.Sum(x => x.Casts.Count(c => !c.Player && (c.Tick < 3 || c.SpellId != "cinder_lash" || c.Effect != SpellEffect.LaneDamage)));
                    doc.AppendLine($"| x{av:0.0#} | +v2{(hp > 1 ? " x1.50" : "")} | {m.Battles} | {P(m.PlayerWinRate)} | {N(m.AverageVictoryTick, "0.0")} | {N(m.AverageVictoryTick * ClashSeconds, "0")} | {N(m.P90Ticks, "0")} | {N(m.EnemyCastsPerBattle)} | {viol} |");
                }

            doc.AppendLine();
            WriteDoc(P1480Doc, doc.ToString());
            Debug.Log("[BattleRedesign] wrote " + DocPath(P1480Doc));
        }

        // ------------------------------------------------------------------ P1545
        private const string P1545Doc = "BATTLE_REDESIGN_P1545_2026-11-17.md";

        private static ScenarioKnobs ShippedCell(ProfileConfig profile, CasterPolicy policy, double avatarHp, double unitHp, bool capAt12, bool everyFour)
        {
            ScenarioKnobs k = BattleRedesignScenarioRunner.Baseline().Clone("shipped");
            k.Policy = policy;
            k.MaxTicks = 28;
            k.TickShift = 11;            // overtime x1.5 + siege from real tick 18
            k.LateOvertimeAt = 24;       // late overtime x2 from real tick 24
            k.AvatarHpMultiplier = avatarHp;
            k.HpPostMultiplier = unitHp;
            k.HpPostCap = capAt12 ? 12 : 0;
            k.ShippedResourceReinforcement = true;
            k.ReinforcementWindows = everyFour ? new[] { 4, 8, 12, 16, 20, 24 } : new[] { 4, 8 };
            return k;
        }

        [Test]
        public void V2_P1545_WritesTheReport()
        {
            List<Card> pool = LoadPool();
            var doc = new StringBuilder();
            doc.AppendLine("# Battle redesign - P1545 (key cells on the SHIPPED ruleset)");
            doc.AppendLine();
            doc.AppendLine("Ruleset: no rarity HP bonus; spells cost Energy (the current catalog and cooldowns); Energy +18 per tick plus 2 per living back-lane card (cap 100); mirrored AI casting through the same caster policies as before (AI = AISpellCaster plus the 45% gate, human-like = best ready spell), tier loadouts, no warm-up, no commander cast cap, shipped AvatarStrike minimum tick; spells cast after each clash as in production. Reinforcement as in production: **player only**, costs the real leftover Resource, no Energy price. 'shipped windows' = after clashes 4 and 8; 'every 4' = 4/8/12/16/20/24. The enemy never reinforces (production has no AI reinforcement).");
            doc.AppendLine("Cap and ramp: the harness drives the real `BattleController` and the real `LaneBattleResolver` through `ResolveTurnAndAdvance` with its own tick loop, so the production `MaxCombatTicks = 12` constant is never consulted (no source copy needed). Hard cap = tick 28, overtime x1.5 and exposed-Avatar siege from tick 18, late overtime x2 from tick 24 (siege strength unchanged). Both sides deployed by the same routine. Unit HP = base HP x multiplier rounded half up ('round') or the same capped at max(base, 12) ('cap12'). Avatar HP multiplies both Avatars. Seconds = ticks x 2.9. 150 paired seeds per row. 'win' = player win (KO or higher Avatar HP fraction at the cap); mirrored rows are not 50% because only the player reinforces. 'stalled' = run of >= 3 zero-damage ticks.");
            doc.AppendLine();
            doc.AppendLine("## 1. Mirrored battles");
            doc.AppendLine();
            doc.AppendLine("| reinforce | Avatar HP | unit HP | profile | policy | avg ticks | seconds | p90 | stalled | cap hit | true draw | player win | enemy win | spell share unit dmg | casts/side |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            var unitVariants = new List<(string label, double hp, bool cap)> { ("x1.0", 1.0, false), ("x1.25 round", 1.25, false), ("x1.25 cap12", 1.25, true), ("x1.5 round", 1.5, false), ("x1.5 cap12", 1.5, true) };
            ProfileConfig[] profiles = BattleRedesignScenarioRunner.DefaultProfiles;
            foreach (bool every in new[] { false, true })
                foreach (double av in new[] { 1.0, 2.0, 3.0 })
                    foreach ((string ul, double hp, bool cap) in unitVariants)
                        foreach (ProfileConfig profile in profiles)
                            foreach (CasterPolicy policy in new[] { CasterPolicy.AiGated, CasterPolicy.HumanLike })
                            {
                                ScenarioKnobs k = ShippedCell(profile, policy, av, hp, cap, every);
                                ScenarioMetrics m = ScenarioMetrics.From("s", profile.Label, Records(pool, profile, k, k, new MatchSetup { SymmetricDeploy = true }, GridBattles));
                                doc.AppendLine($"| {(every ? "every 4" : "4 and 8")} | x{av:0.0} | {ul} | {profile.Label} | {(policy == CasterPolicy.AiGated ? "AI" : "human-like")} | {N(m.AverageTicks, "0.0")} | {N(m.AverageTicks * ClashSeconds, "0")} | {N(m.P90Ticks, "0")} | {P(m.StallRate)} | {P(m.CapRate)} | {P(m.TrueDrawRate)} | {P(m.PlayerWinRate)} | {P(m.EnemyWinRate)} | {P(m.SpellShareOfUnitDamage)} | {N(m.CastsPerSidePerBattle)} |");
                            }

            doc.AppendLine();
            doc.AppendLine("## 2. Chapter 1 at Avatar x3, shipped rules (reinforce 4 and 8)");
            doc.AppendLine();
            doc.AppendLine("Player: 10 starter cards, Firestorm + Mend + War Cry (Energy-costed), human-like, Avatar HP 320 x 3; enemy = the stage deck, Avatar HP 626 x 3. Enemy variants: 'mirrored' = the shipped AI casting with its tier loadout (Novice, no cast cap), 'BS limits' = the earlier proposal (1-1 none, 1-2 Vital Spark only, 1-3 Cinder Lash only, at most 1 cast per battle, none before clash 4). Win = KO or higher Avatar HP at tick 28.");
            doc.AppendLine();
            doc.AppendLine("| enemy | unit HP | stage | player win | clear tick avg | clear seconds | p90 ticks | cap hit | enemy casts avg |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|");
            ProfileConfig ch1 = new ProfileConfig { Label = "Avatar1/Castle1", AvatarLevel = 1, CastleLevel = 1, Tier = AIDifficultyTier.Novice };
            foreach (bool mirrored in new[] { true, false })
                foreach (double hp in new[] { 1.0, 1.5 })
                    foreach ((string stageId, string[] enemyIds) in new[] { ("1-1", new string[0]), ("1-2", new[] { "vital_spark" }), ("1-3", new[] { "cinder_lash" }) })
                    {
                        CampaignStageData stage = CampaignMapPresenter.GetStageForTests(stageId);
                        if (stage == null || stage.enemyDeckCardIds == null) continue;
                        var setup = new MatchSetup { PlayerDeck = (p, r) => DeckOf(p, StarterDeckIds), EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = 320, EnemyAvatarHp = 626 };
                        ScenarioKnobs pk = ShippedCell(ch1, CasterPolicy.HumanLike, 3.0, hp, false, false);
                        pk.LoadoutIds = new[] { "firestorm", "mend", "war_cry" }; pk.SlotCount = 0;
                        ScenarioKnobs ek = ShippedCell(ch1, mirrored ? CasterPolicy.AiGated : (enemyIds.Length == 0 ? CasterPolicy.None : CasterPolicy.AiGated), 3.0, hp, false, false);
                        if (!mirrored) { ek.LoadoutIds = enemyIds; ek.SlotCount = 0; ek.MaxCastsPerBattle = 1; ek.EarliestCastCompleted = 3; }
                        ScenarioMetrics m = ScenarioMetrics.From("c", ch1.Label, Records(pool, ch1, pk, ek, setup, GridBattles));
                        doc.AppendLine($"| {(mirrored ? "mirrored" : "BS limits")} | x{hp:0.0#} | {stageId} | {P(m.PlayerWinRate)} | {N(m.AverageVictoryTick, "0.0")} | {N(m.AverageVictoryTick * ClashSeconds, "0")} | {N(m.P90Ticks, "0")} | {P(m.CapRate)} | {N(m.EnemyCastsPerBattle)} |");
                    }

            doc.AppendLine();
            WriteDoc(P1545Doc, doc.ToString());
            Debug.Log("[BattleRedesign] wrote " + DocPath(P1545Doc));
        }

        // ------------------------------------------------------------------ P1566
        private const string P1566Doc = "BATTLE_REDESIGN_P1566_2026-11-17.md";

        private static ScenarioKnobs Ch1Shipped(CasterPolicy policy, string[] loadout, bool enemy)
        {
            ScenarioKnobs k = BattleRedesignScenarioRunner.Baseline().Clone("ch1");
            k.Policy = policy;
            k.MaxTicks = BattleController.MaxCombatTicks;       // shipped cap 12, shipped overtime/siege ticks (no shift)
            k.ShippedResourceReinforcement = true;
            k.ReinforcementWindows = new[] { 4, 8 };
            k.LoadoutIds = loadout; k.SlotCount = 0;
            if (enemy) { k.MaxCastsPerBattle = 1; k.EarliestCastCompleted = 3; }
            return k;
        }

        [Test]
        public void V2_P1566_WritesTheReport()
        {
            List<Card> pool = LoadPool();
            var np = new PlayerProfile { LoadStatus = SaveLoadStatus.NewGame };
            GameBootstrap.SeedIfNewProfileForTests(np);
            np.ApplyDataToEmpire();
            int l1 = np.Empire.StartingAvatarHealth;
            var doc = new StringBuilder();
            doc.AppendLine("# Battle redesign - P1566 (Chapter 1 length on the shipped rules)");
            doc.AppendLine();
            doc.AppendLine($"Shipped rules: cap {BattleController.MaxCombatTicks}, shipped overtime/siege ticks, no rarity HP bonus, no unit HP change, spells cost Energy, Energy +18 plus 2 per back-lane card, player-only reinforcement from leftover Resource after clashes 4 and 8. Player: brand-new level-1 profile (`new PlayerEmpireData()`: default starting Avatar HP = **{l1}**), the 10 starter cards, human-like, Firestorm + Mend + War Cry. Enemy = the stage deck, BS Chapter 1 spell limits (1-1 none; 1-2 Vital Spark only; 1-3 Cinder Lash only; at most 1 cast, none before clash 4), deployed by the real `SimpleAIOpponent`. 150 paired seeds per row. Ticks are over ALL battles (not only wins). Stall = a run of >= 3 zero-damage ticks. 'cap' = both Avatars alive at the cap. A battle that ends at tick <= 4 never reaches the clash-4 reinforcement/spell window.");
            doc.AppendLine();
            ProfileConfig ch1 = new ProfileConfig { Label = "Avatar1/Castle1", AvatarLevel = 1, CastleLevel = 1, Tier = AIDifficultyTier.Novice };
            var stages = new[] { ("1-1", new string[0]), ("1-2", new[] { "vital_spark" }), ("1-3", new[] { "cinder_lash" }) };
            string header = "| player Avatar HP | enemy Avatar HP | stage | avg ticks | p10 | p90 | player win | stall | cap hit | KO | ends by clash 4 | meets target |\n|---|---|---|---|---|---|---|---|---|---|---|---|";

            ScenarioMetrics Run(string stageId, string[] enemyIds, int? pHp, int? eHp, out double byFour)
            {
                CampaignStageData stage = CampaignMapPresenter.GetStageForTests(stageId);
                var setup = new MatchSetup { PlayerDeck = (p, r) => DeckOf(p, StarterDeckIds), EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = pHp, EnemyAvatarHp = eHp };
                ScenarioKnobs pk = Ch1Shipped(CasterPolicy.HumanLike, new[] { "firestorm", "mend", "war_cry" }, false);
                ScenarioKnobs ek = Ch1Shipped(enemyIds.Length == 0 ? CasterPolicy.None : CasterPolicy.AiGated, enemyIds, true);
                List<MatchRecord> rec = Records(pool, ch1, pk, ek, setup, GridBattles);
                byFour = rec.Count(x => x.Ticks <= 4) / (double)rec.Count;
                return ScenarioMetrics.From("c", ch1.Label, rec);
            }

            string Row(string pl, string el, string stageId, ScenarioMetrics m, double byFour)
            {
                bool ok = m.AverageTicks >= 7 && m.P10Ticks >= 5 && m.StallRate < 0.05 && m.PlayerWinRate >= 0.97;
                return $"| {pl} | {el} | {stageId} | {N(m.AverageTicks, "0.0")} | {N(m.P10Ticks, "0")} | {N(m.P90Ticks, "0")} | {P(m.PlayerWinRate)} | {P(m.StallRate)} | {P(m.CapRate)} | {P(m.KoRate)} | {P(byFour)} | {(ok ? "YES" : "")} |";
            }

            doc.AppendLine("## 1. Today (what a brand-new profile gets)");
            doc.AppendLine();
            doc.AppendLine(header);
            foreach (var (pHp, eHp, tag) in new (int?, int?, string)[] { (l1, 626, "l1"), (320, 626, "320/626") })
                foreach (var (stageId, enemyIds) in stages)
                {
                    ScenarioMetrics m = Run(stageId, enemyIds, pHp, eHp, out double b4);
                    doc.AppendLine(Row(pHp.ToString() + (pHp == l1 ? " (level-1 default)" : ""), eHp.ToString(), stageId, m, b4));
                }

            doc.AppendLine();
            doc.AppendLine("## 2. Avatar HP grid (player = 320 x a, enemy = 626 x b; unit HP unchanged)");
            doc.AppendLine();
            doc.AppendLine("Target: avg >= 7, p10 >= 5, stall < 5%, player win >= 97% on every one of 1-1, 1-2, 1-3.");
            doc.AppendLine();
            doc.AppendLine(header);
            var passes = new List<string>();
            foreach (int ph in new[] { l1, 320, 640 })
                foreach (double b in new[] { 1.0, 1.5, 2.0, 2.5, 3.0 })
                {
                    bool all = true;
                    foreach (var (stageId, enemyIds) in stages)
                    {
                        ScenarioMetrics m = Run(stageId, enemyIds, ph, (int)(626 * b), out double b4);
                        doc.AppendLine(Row(ph.ToString(), $"{(int)(626 * b)} (x{b:0.#})", stageId, m, b4));
                        all &= m.AverageTicks >= 7 && m.P10Ticks >= 5 && m.StallRate < 0.05 && m.PlayerWinRate >= 0.97;
                    }

                    if (all) passes.Add($"{ph} / {(int)(626 * b)}");
                }

            doc.AppendLine();
            doc.AppendLine("Cells meeting the target on all three stages (player / enemy Avatar HP): " + (passes.Count == 0 ? "none" : string.Join(", ", passes)));
            doc.AppendLine();
            WriteDoc(P1566Doc, doc.ToString());
            Debug.Log("[BattleRedesign] wrote " + DocPath(P1566Doc));
        }

        // ------------------------------------------------------------------ P1572
        private const string P1572Doc = "BATTLE_REDESIGN_P1572_2026-11-17.md";

        [Test]
        public void V2_P1572_WritesTheReport()
        {
            List<Card> pool = LoadPool();
            var np = new PlayerProfile { LoadStatus = SaveLoadStatus.NewGame };
            GameBootstrap.SeedIfNewProfileForTests(np);
            np.ApplyDataToEmpire();
            int l1 = np.Empire.StartingAvatarHealth;
            var doc = new StringBuilder();
            doc.AppendLine("# Battle redesign - P1572 (Chapter 1 length, real per-stage enemy Avatar HP)");
            doc.AppendLine();
            doc.AppendLine($"Same rules as P1566 (shipped, cap {BattleController.MaxCombatTicks}, BS Chapter 1 spell limits, player-only reinforcement after clashes 4 and 8, unit HP unchanged). Player Avatar HP = {l1} (seeded level-1 profile). Enemy Avatar HP = per-stage base x hpScale, base 170 (CR's code read): today 1-1 = 170 x 2.3 = 391, 1-2 = 170, 1-3 = 170. 'multiple' multiplies today's HP. 150 seeds per row (Chapter 1 is deterministic, so p10 = p90 unless a spell roll varies). Seconds = ticks x 2.9. 'meets' = avg >= 7, p10 >= 5, stall < 5%, win >= 97%, and avg <= 10 (two ticks of margin under the cap).");
            doc.AppendLine();
            doc.AppendLine("| stage | multiple | hpScale | enemy HP | avg ticks | seconds | p10 | p90 | win | stall | cap hit | KO | meets |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            ProfileConfig ch1 = new ProfileConfig { Label = "Avatar1/Castle1", AvatarLevel = 1, CastleLevel = 1, Tier = AIDifficultyTier.Novice };
            var stages = new[] { ("1-1", new string[0], 2.3), ("1-2", new[] { "vital_spark" }, 1.0), ("1-3", new[] { "cinder_lash" }, 1.0) };
            foreach (var (stageId, enemyIds, today) in stages)
                foreach (double mult in new[] { 1.0, 1.5, 2.0, 3.0, 4.0 })
                {
                    CampaignStageData stage = CampaignMapPresenter.GetStageForTests(stageId);
                    int eHp = (int)Math.Round(170 * today * mult);
                    var setup = new MatchSetup { PlayerDeck = (p, r) => DeckOf(p, StarterDeckIds), EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = l1, EnemyAvatarHp = eHp };
                    ScenarioKnobs pk = Ch1Shipped(CasterPolicy.HumanLike, new[] { "firestorm", "mend", "war_cry" }, false);
                    ScenarioKnobs ek = Ch1Shipped(enemyIds.Length == 0 ? CasterPolicy.None : CasterPolicy.AiGated, enemyIds, true);
                    ScenarioMetrics m = ScenarioMetrics.From("c", ch1.Label, Records(pool, ch1, pk, ek, setup, GridBattles));
                    bool ok = m.AverageTicks >= 7 && m.P10Ticks >= 5 && m.StallRate < 0.05 && m.PlayerWinRate >= 0.97 && m.AverageTicks <= 10;
                    doc.AppendLine($"| {stageId} | x{mult:0.0} | {today * mult:0.00} | {eHp} | {N(m.AverageTicks, "0.0")} | {N(m.AverageTicks * ClashSeconds, "0")} | {N(m.P10Ticks, "0")} | {N(m.P90Ticks, "0")} | {P(m.PlayerWinRate)} | {P(m.StallRate)} | {P(m.CapRate)} | {P(m.KoRate)} | {(ok ? "YES" : "")} |");
                }

            doc.AppendLine();
            WriteDoc(P1572Doc, doc.ToString());
            Debug.Log("[BattleRedesign] wrote " + DocPath(P1572Doc));
        }

        // ------------------------------------------------------------------ P1575
        private const string P1575Doc = "BATTLE_REDESIGN_P1575_2026-11-17.md";

        private sealed class StageCell { public string Id; public int Chapter; public string Label; public double Scale; public int EnemyHp; public ScenarioMetrics M; }

        [Test]
        public void V2_P1575_WritesTheReport()
        {
            List<Card> pool = LoadPool();
            const int seeds = 60;
            var bands = new Dictionary<int, (int level, int castle, AIDifficultyTier tier)>
            {
                { 1, (7, 3, AIDifficultyTier.Novice) },
                { 2, (35, 7, AIDifficultyTier.Veteran) },
                { 3, (62, 10, AIDifficultyTier.Master) },
            };
            var doc = new StringBuilder();
            doc.AppendLine("# Battle redesign - P1575 (closed-test campaign, chapters 1-3, per-stage enemy HP)");
            doc.AppendLine();
            doc.AppendLine("Shipped rules, cap 12, shipped overtime/siege, no unit HP change, spells cost Energy, player-only reinforcement from leftover Resource after clashes 4 and 8, the real `SimpleAIOpponent` deploys the enemy. Player = the 10 starter cards (the cohort model of docs/SIM_DECISIONS_2026-10-17.md section 7 has no card growth, so this is the weakest realistic deck), human-like, Barracks 25. Player profile per chapter band (the typical middle level of section 4a and the Castle level of section 7): chapter 1 = Avatar 7 / Castle 3, chapter 2 = Avatar 35 / Castle 7, chapter 3 = Avatar 62 / Castle 10. Player Avatar HP = the live rule for that profile. **Enemy Avatar HP is read from `SoloAIScalingSystem.GenerateAIOpponentForStage`** (player HP x the chapter tier ratio, times `stage_enemy_hp_scale.json`); 'today' = that value. 'scale s' = the unscaled tier HP times s (so s replaces today's hpScale; s = 1 is the plain tier HP). Spells: chapter 1 = the BS limits (1-1 none; 1-2 Vital Spark only; 1-3 Cinder Lash only, 1 cast, none before clash 4; stages 1-4 to 1-12 have no spell limit: the shipped mirrored AI with the Novice tier loadout, human-like player with Firestorm + Mend + War Cry); chapters 2-3 = the shipped mirrored AI with the chapter tier loadout (Veteran / Master) for both sides, human-like for the player. " + seeds + " paired seeds per cell. Seconds = ticks x 2.9. 'stall' = a run of >= 3 zero-damage ticks; 'cap' = both Avatars alive at tick 12.");
            doc.AppendLine();
            var cells = new List<StageCell>();
            List<CampaignStageData> stageList = CampaignMapPresenter.GetAllStagesForTests().Where(s => s != null && s.stageId != null && SoloAIScalingSystem.ChapterOfStage(s.stageId) >= 1 && SoloAIScalingSystem.ChapterOfStage(s.stageId) <= 3).ToList();
            doc.AppendLine($"Stages found: chapter 1 = {stageList.Count(s => SoloAIScalingSystem.ChapterOfStage(s.stageId) == 1)}, chapter 2 = {stageList.Count(s => SoloAIScalingSystem.ChapterOfStage(s.stageId) == 2)}, chapter 3 = {stageList.Count(s => SoloAIScalingSystem.ChapterOfStage(s.stageId) == 3)}.");
            doc.AppendLine();
            doc.AppendLine("| stage | chapter | cell | scale s | enemy HP | player HP | avg ticks | seconds | p10 | p90 | win | stall | cap hit | KO |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (CampaignStageData stage in stageList)
            {
                int ch = SoloAIScalingSystem.ChapterOfStage(stage.stageId);
                var band = bands[ch];
                var empire = new PlayerEmpireData();
                empire.SetLevelsForTesting(band.level, band.castle, barracksLevel: 25);
                empire.InitializeTCGModifiers();
                int playerHp = empire.StartingAvatarHealth;
                float today = SoloAIScalingSystem.StageHpScaleOf(stage.stageId);
                int todayHp = new SoloAIScalingSystem().GenerateAIOpponentForStage(empire, stage.stageId).MaxAvatarHealth;
                SoloAIScalingSystem.SetStageHpScaleForTests(stage.stageId, 1f);
                int baseHp = new SoloAIScalingSystem().GenerateAIOpponentForStage(empire, stage.stageId).MaxAvatarHealth;
                SoloAIScalingSystem.SetStageHpScaleForTests(stage.stageId, Mathf.Approximately(today, 1f) ? (float?)null : today);

                var profile = new ProfileConfig { Label = $"A{band.level}/C{band.castle}", AvatarLevel = band.level, CastleLevel = band.castle, Tier = band.tier };
                string[] ids1 = stage.stageId == "1-1" ? new string[0] : stage.stageId == "1-2" ? new[] { "vital_spark" } : stage.stageId == "1-3" ? new[] { "cinder_lash" } : null;
                var plan = new List<(string cell, double s, int hp)> { ("today", today, todayHp) };
                foreach (double s in new[] { 1.0, 1.5, 2.0, 3.0, 4.0, 6.0 }) plan.Add(("sweep", s, (int)Math.Round(baseHp * s)));
                foreach (var (cell, s, hp) in plan)
                {
                    var setup = new MatchSetup { PlayerDeck = (p, r) => DeckOf(p, StarterDeckIds), EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = playerHp, EnemyAvatarHp = hp };
                    ScenarioKnobs pk, ek;
                    if (ch == 1)
                    {
                        pk = Ch1Shipped(CasterPolicy.HumanLike, new[] { "firestorm", "mend", "war_cry" }, false);
                        ek = ids1 != null ? Ch1Shipped(ids1.Length == 0 ? CasterPolicy.None : CasterPolicy.AiGated, ids1, true) : Ch1Shipped(CasterPolicy.AiGated, null, false);
                    }
                    else
                    {
                        pk = Ch1Shipped(CasterPolicy.HumanLike, null, false);
                        ek = Ch1Shipped(CasterPolicy.AiGated, null, false);
                    }

                    ScenarioMetrics m = ScenarioMetrics.From("s", profile.Label, Records(pool, profile, pk, ek, setup, seeds));
                    cells.Add(new StageCell { Id = stage.stageId, Chapter = ch, Label = cell, Scale = s, EnemyHp = hp, M = m });
                    doc.AppendLine($"| {stage.stageId} | {ch} | {cell} | {s:0.00} | {hp} | {playerHp} | {N(m.AverageTicks, "0.0")} | {N(m.AverageTicks * ClashSeconds, "0")} | {N(m.P10Ticks, "0")} | {N(m.P90Ticks, "0")} | {P(m.PlayerWinRate)} | {P(m.StallRate)} | {P(m.CapRate)} | {P(m.KoRate)} |");
                }
            }

            doc.AppendLine();
            doc.AppendLine("## Per chapter, per scale s (sweep cells): how many stages meet the targets");
            doc.AppendLine();
            doc.AppendLine("Meets = avg ticks 7-10, p10 >= 5, stall < 5%, cap hit < 5%, win within 5 points of today's win rate on that stage. 'win drops' lists the stages whose win rate falls by more than 5 points against today.");
            doc.AppendLine();
            doc.AppendLine("| chapter | scale s | stages | meet all | avg of avg ticks | avg p10 | avg win | avg win today | stages with avg < 7 | stages with avg > 10 | win drops > 5 pts |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (int ch in new[] { 1, 2, 3 })
                foreach (double s in new[] { 1.0, 1.5, 2.0, 3.0, 4.0, 6.0 })
                {
                    var rows = cells.Where(c => c.Chapter == ch && c.Label == "sweep" && Math.Abs(c.Scale - s) < 1e-9).ToList();
                    var todayRows = cells.Where(c => c.Chapter == ch && c.Label == "today").ToDictionary(c => c.Id);
                    int meet = rows.Count(r => r.M.AverageTicks >= 7 && r.M.AverageTicks <= 10 && r.M.P10Ticks >= 5 && r.M.StallRate < 0.05 && r.M.CapRate < 0.05 && r.M.PlayerWinRate >= todayRows[r.Id].M.PlayerWinRate - 0.05);
                    List<string> drops = rows.Where(r => r.M.PlayerWinRate < todayRows[r.Id].M.PlayerWinRate - 0.05).Select(r => $"{r.Id} ({P(todayRows[r.Id].M.PlayerWinRate)} -> {P(r.M.PlayerWinRate)})").ToList();
                    doc.AppendLine($"| {ch} | {s:0.0} | {rows.Count} | {meet} | {N(rows.Average(r => r.M.AverageTicks), "0.0")} | {N(rows.Average(r => r.M.P10Ticks), "0.0")} | {P(rows.Average(r => r.M.PlayerWinRate))} | {P(rows.Average(r => todayRows[r.Id].M.PlayerWinRate))} | {rows.Count(r => r.M.AverageTicks < 7)} | {rows.Count(r => r.M.AverageTicks > 10)} | {(drops.Count == 0 ? "none" : string.Join("; ", drops))} |");
                }

            doc.AppendLine();
            WriteDoc(P1575Doc, doc.ToString());
            Debug.Log("[BattleRedesign] wrote " + DocPath(P1575Doc));
        }

        // ------------------------------------------------------------------ P1552
        private const string P1552Doc = "BATTLE_REDESIGN_P1552_2026-11-17.md";

        private static ScenarioKnobs LeverCell(ProfileConfig profile, CasterPolicy policy, double av, double hpMult, int atkDelta, double atkMult, int siegeAt, double chip)
        {
            ScenarioKnobs k = ShippedCell(profile, policy, av, hpMult, false, false);
            k.AtkDelta = atkDelta; k.AtkMultiplier = atkMult;
            k.TickShift = siegeAt - 7;           // overtime x1.5 and the exposed-Avatar siege both start at tick siegeAt; late overtime stays at tick 24
            k.ChipLeak = chip;
            return k;
        }

        [Test]
        public void V2_P1552_WritesTheReport()
        {
            List<Card> pool = LoadPool();
            const int diagSeeds = 100;
            var doc = new StringBuilder();
            doc.AppendLine("# Battle redesign - P1552 (stall diagnosis and lever search on the shipped rules)");
            doc.AppendLine();
            doc.AppendLine("Shipped rules as in P1545: no rarity HP bonus, spells cost Energy, Energy +18 plus 2 per back-lane card, mirrored AI casting (AI = AISpellCaster + 45% gate; human-like = best ready spell), tier loadouts, player-only reinforcement from leftover Resource after clashes 4 and 8, real `LaneBattleResolver` and `BattleController.ResolveTurnAndAdvance` driven by the harness loop. Hard cap tick 28; overtime x1.5 and the exposed-Avatar siege from the 'siege at' tick, late overtime x2 from tick 24 (the resolver has ONE start tick for overtime and siege, so they move together). Both sides deployed by the same routine. Unit HP = base x multiplier rounded half up. Seconds = ticks x 2.9. Stall = run of >= 3 zero-damage ticks (no unit HP lost, no Avatar damage).");
            doc.AppendLine();

            // ---------------- 1. diagnosis
            doc.AppendLine("## 1. Diagnosis: what a stalled tick looks like");
            doc.AppendLine();
            doc.AppendLine("A tick counts as stalled when it deals no unit and no Avatar damage. The board is read right after that clash (nothing died, so it equals the board that clashed). Per lane pair: **both empty**; **empty vs units with 0 attack**; **both sides occupied, all 0 attack**; **damaging** (should be impossible on a stalled tick: attack > 0 against an occupied lane always costs HP, and attack against an empty lane overflows to the Avatar). 'Hands' = cards left in hand; 'afford' = a hand card the side's leftover Resource could pay for. The resolver has no armour or damage reduction, so 'equal armour' cannot occur; overflow to the Avatar already fires whenever the opposing lane has no living unit, so 'no overflow' only happens when the attacker has 0 attack.");
            doc.AppendLine();
            doc.AppendLine("| cell | profile | policy | battles | stalled ticks | share of ALL ticks | board empty on BOTH sides (all 3 lanes) | one side has no units at all | both sides have units | lane pairs: both empty | lane pairs: empty vs 0-attack units | lane pairs: both occupied 0-attack | lane pairs: damaging (anomaly) | avg living units player / enemy | stalled ticks with a card in hand (either) | ... and affordable | on a reinforcement window tick |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (double hp in new[] { 1.0, 1.5 })
                foreach (ProfileConfig profile in BattleRedesignScenarioRunner.DefaultProfiles)
                    foreach (CasterPolicy policy in new[] { CasterPolicy.AiGated, CasterPolicy.HumanLike })
                    {
                        ScenarioKnobs k = LeverCell(profile, policy, 3.0, hp, 0, 1.0, 18, 0);
                        long stalledTicks = 0, allTicks = 0, bothEmpty = 0, oneSideNone = 0, bothHave = 0, pairEE = 0, pairEZ = 0, pairZZ = 0, pairDmg = 0, handAny = 0, afford = 0, window = 0, unitsP = 0, unitsE = 0;
                        var prev = new Dictionary<MatchRecord, int>();
                        int battles = 0;
                        foreach (int seed in BattleRedesignScenarioRunner.Seeds(diagSeeds))
                        {
                            MatchRecord rec = BattleRedesignScenarioRunner.PlayOne(pool, profile, k, k, seed, NewController, Dispose, new MatchSetup { SymmetricDeploy = true }, (tick, c, last, r) =>
                            {
                                prev.TryGetValue(r, out int before);
                                prev[r] = r.StallTicks;
                                allTicks++;
                                if (r.StallTicks <= before) return;
                                stalledTicks++;
                                int pLive = 0, eLive = 0, ee = 0, ez = 0, zz = 0, dmg = 0;
                                foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                                {
                                    var pu = c.PlayerState.Lanes[lane].Cards.Where(u => u != null && u.IsAlive).ToList();
                                    var eu = c.EnemyState.Lanes[lane].Cards.Where(u => u != null && u.IsAlive).ToList();
                                    pLive += pu.Count; eLive += eu.Count;
                                    int pa = pu.Sum(u => u.Attack), ea = eu.Sum(u => u.Attack);
                                    if (pu.Count == 0 && eu.Count == 0) ee++;
                                    else if (pu.Count == 0 || eu.Count == 0) { if ((pu.Count == 0 ? ea : pa) == 0) ez++; else dmg++; }
                                    else if (pa == 0 && ea == 0) zz++;
                                    else dmg++;
                                }

                                pairEE += ee; pairEZ += ez; pairZZ += zz; pairDmg += dmg;
                                unitsP += pLive; unitsE += eLive;
                                if (pLive == 0 && eLive == 0) bothEmpty++;
                                else if (pLive == 0 || eLive == 0) oneSideNone++;
                                else bothHave++;
                                bool hand = c.PlayerState.Hand.Count > 0 || c.EnemyState.Hand.Count > 0;
                                if (hand) handAny++;
                                if (c.PlayerState.Hand.Any(h => h.ResourceCost <= c.PlayerState.Resource) || c.EnemyState.Hand.Any(h => h.ResourceCost <= c.EnemyState.Resource)) afford++;
                                if (Array.IndexOf(k.ReinforcementWindows, tick) >= 0) window++;
                            });
                            if (rec != null) battles++;
                        }

                        double d = Math.Max(1, stalledTicks);
                        doc.AppendLine($"| x3 / units x{hp:0.0#} | {profile.Label} | {(policy == CasterPolicy.AiGated ? "AI" : "human-like")} | {battles} | {stalledTicks} | {P(stalledTicks / (double)Math.Max(1, allTicks))} | {P(bothEmpty / d)} | {P(oneSideNone / d)} | {P(bothHave / d)} | {P(pairEE / (3 * d))} | {P(pairEZ / (3 * d))} | {P(pairZZ / (3 * d))} | {P(pairDmg / (3 * d))} | {N(unitsP / d, "0.0")} / {N(unitsE / d, "0.0")} | {P(handAny / d)} | {P(afford / d)} | {P(window / d)} |");
                    }

            doc.AppendLine();

            // ---------------- 2. levers
            var levers = new List<(string name, double av, double hp, int atkD, double atkM, int siege, double chip)>
            {
                ("B0 base: Avatar x3, units HP x1.5", 3.0, 1.5, 0, 1.0, 18, 0),
                ("A1 ATK +1", 3.0, 1.5, 1, 1.0, 18, 0),
                ("A2 ATK x1.25", 3.0, 1.5, 0, 1.25, 18, 0),
                ("S14 siege/overtime at 14", 3.0, 1.5, 0, 1.0, 14, 0),
                ("S12 siege/overtime at 12", 3.0, 1.5, 0, 1.0, 12, 0),
                ("C25 chip leak 25% of attack to the Avatar", 3.0, 1.5, 0, 1.0, 18, 0.25),
                ("V2 Avatar x2", 2.0, 1.5, 0, 1.0, 18, 0),
                ("A1+S14", 3.0, 1.5, 1, 1.0, 14, 0),
                ("A1+S12", 3.0, 1.5, 1, 1.0, 12, 0),
                ("A2+S14", 3.0, 1.5, 0, 1.25, 14, 0),
                ("A2+S12", 3.0, 1.5, 0, 1.25, 12, 0),
                ("A1+S14+V2", 2.0, 1.5, 1, 1.0, 14, 0),
                ("A2+S14+V2", 2.0, 1.5, 0, 1.25, 14, 0),
                ("A1+S12+V2", 2.0, 1.5, 1, 1.0, 12, 0),
                ("A2+S12+V2", 2.0, 1.5, 0, 1.25, 12, 0),
                ("A1+S14+C25", 3.0, 1.5, 1, 1.0, 14, 0.25),
                ("A1+S14+V2+C25", 2.0, 1.5, 1, 1.0, 14, 0.25),
            };
            doc.AppendLine("## 2. Levers (150 paired seeds per row)");
            doc.AppendLine();
            doc.AppendLine("Base = Avatar x3 and unit HP x1.5 (the P1545 cell that still stalled). 'ATK x1.25' rounds half up per unit. 'chip leak' is a harness-side lever I added (the resolver cannot do it without a code change): each tick, for every lane pair where BOTH lanes hold living units, 25% of each side's lane attack (rounded) is also removed from the other Avatar. Real overflow already exists in the resolver (damage past a lane with no living units goes to the Avatar), so 'overflow when a lane is empty' is the shipped behaviour and is the base, not a lever. Targets: stall < 5%, avg >= 16 ticks, cap hit < 5%, Chapter 1 clear 100%.");
            doc.AppendLine();
            doc.AppendLine("| cell | profile | policy | avg ticks | seconds | p90 | stalled | cap hit | true draw | player win | KO |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            var summary = new List<(string name, double avgTicks, double maxStall, double maxCap, double minTicks)>();
            foreach (var lv in levers)
            {
                var avgs = new List<double>(); double maxStall = 0, maxCap = 0;
                foreach (ProfileConfig profile in BattleRedesignScenarioRunner.DefaultProfiles)
                    foreach (CasterPolicy policy in new[] { CasterPolicy.AiGated, CasterPolicy.HumanLike })
                    {
                        ScenarioKnobs k = LeverCell(profile, policy, lv.av, lv.hp, lv.atkD, lv.atkM, lv.siege, lv.chip);
                        ScenarioMetrics m = ScenarioMetrics.From(lv.name, profile.Label, Records(pool, profile, k, k, new MatchSetup { SymmetricDeploy = true }, GridBattles));
                        avgs.Add(m.AverageTicks); maxStall = Math.Max(maxStall, m.StallRate); maxCap = Math.Max(maxCap, m.CapRate);
                        doc.AppendLine($"| {lv.name} | {profile.Label} | {(policy == CasterPolicy.AiGated ? "AI" : "human-like")} | {N(m.AverageTicks, "0.0")} | {N(m.AverageTicks * ClashSeconds, "0")} | {N(m.P90Ticks, "0")} | {P(m.StallRate)} | {P(m.CapRate)} | {P(m.TrueDrawRate)} | {P(m.PlayerWinRate)} | {P(m.KoRate)} |");
                    }

                summary.Add((lv.name, avgs.Average(), maxStall, maxCap, avgs.Min()));
            }

            doc.AppendLine();
            doc.AppendLine("## 3. Chapter 1 under each cell (BS limits, real enemy HP 391 / 170 / 170 and player 200, both x the cell's Avatar multiple; units HP x1.5 and the cell's ATK lever on both sides; 150 seeds)");
            doc.AppendLine();
            doc.AppendLine("| cell | 1-1 win / avg ticks | 1-2 win / avg ticks | 1-3 win / avg ticks | Chapter 1 all 100% |");
            doc.AppendLine("|---|---|---|---|---|");
            ProfileConfig ch1 = new ProfileConfig { Label = "Avatar1/Castle1", AvatarLevel = 1, CastleLevel = 1, Tier = AIDifficultyTier.Novice };
            var ch1Ok = new Dictionary<string, bool>();
            foreach (var lv in levers)
            {
                var cols = new List<string>(); bool all = true;
                foreach (var (stageId, enemyIds, eHp) in new[] { ("1-1", new string[0], 391), ("1-2", new[] { "vital_spark" }, 170), ("1-3", new[] { "cinder_lash" }, 170) })
                {
                    CampaignStageData stage = CampaignMapPresenter.GetStageForTests(stageId);
                    var setup = new MatchSetup { PlayerDeck = (p, r) => DeckOf(p, StarterDeckIds), EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = 200, EnemyAvatarHp = eHp };
                    ScenarioKnobs pk = LeverCell(ch1, CasterPolicy.HumanLike, lv.av, lv.hp, lv.atkD, lv.atkM, lv.siege, lv.chip);
                    pk.LoadoutIds = new[] { "firestorm", "mend", "war_cry" }; pk.SlotCount = 0;
                    ScenarioKnobs ek = LeverCell(ch1, enemyIds.Length == 0 ? CasterPolicy.None : CasterPolicy.AiGated, lv.av, lv.hp, lv.atkD, lv.atkM, lv.siege, lv.chip);
                    ek.LoadoutIds = enemyIds; ek.SlotCount = 0; ek.MaxCastsPerBattle = 1; ek.EarliestCastCompleted = 3;
                    ScenarioMetrics m = ScenarioMetrics.From("c", ch1.Label, Records(pool, ch1, pk, ek, setup, GridBattles));
                    cols.Add($"{P(m.PlayerWinRate)} / {N(m.AverageTicks, "0.0")}");
                    all &= m.PlayerWinRate >= 0.999;
                }

                ch1Ok[lv.name] = all;
                doc.AppendLine($"| {lv.name} | {string.Join(" | ", cols)} | {(all ? "yes" : "NO")} |");
            }

            doc.AppendLine();
            doc.AppendLine("## 4. Cells meeting every target");
            doc.AppendLine();
            doc.AppendLine("Across the four (profile, policy) rows of a cell: worst stall rate < 5%, worst cap-hit rate < 5%, and the lowest of the four average-tick values >= 16; plus Chapter 1 all 100%.");
            doc.AppendLine();
            doc.AppendLine("| cell | mean avg ticks | min avg ticks | worst stall | worst cap hit | Chapter 1 100% | meets all |");
            doc.AppendLine("|---|---|---|---|---|---|---|");
            foreach (var sm in summary)
            {
                bool ok = sm.maxStall < 0.05 && sm.maxCap < 0.05 && sm.minTicks >= 16 && ch1Ok[sm.name];
                doc.AppendLine($"| {sm.name} | {N(sm.avgTicks, "0.0")} | {N(sm.minTicks, "0.0")} | {P(sm.maxStall)} | {P(sm.maxCap)} | {(ch1Ok[sm.name] ? "yes" : "no")} | {(ok ? "YES" : "")} |");
            }

            doc.AppendLine();
            WriteDoc(P1552Doc, doc.ToString());
            Debug.Log("[BattleRedesign] wrote " + DocPath(P1552Doc));
        }

        // ------------------------------------------------------------------ P1588
        private const string P1588Doc = "BATTLE_REDESIGN_P1588_2026-11-17.md";

        private static readonly Dictionary<string, double> P1588Plan = new Dictionary<string, double>
        {
            { "1-1", 6.9 }, { "1-2", 4.0 }, { "1-3", 4.0 }, { "1-4", 3.0 }, { "1-5", 3.0 }, { "1-6", 1.5 },
            { "1-7", 3.0 }, { "1-8", 3.0 }, { "1-9", 3.0 }, { "1-10", 2.9 }, { "1-11", 1.5 }, { "1-12", 1.5 },
        };

        private static List<Card> WeakenDeck(List<Card> deck, List<Card> pool, int replace)
        {
            var result = new List<Card>(deck);
            List<Card> strongest = deck.OrderByDescending(c => c.Attack + c.Health).Take(replace).ToList();
            List<Card> weakest = pool.Where(c => !c.Retired && c.Rarity <= 2 && !deck.Contains(c)).OrderBy(c => c.Attack + c.Health).ThenBy(c => c.Id).Take(replace).ToList();
            for (int i = 0; i < strongest.Count && i < weakest.Count; i++) result[result.IndexOf(strongest[i])] = weakest[i];
            return result;
        }

        [Test]
        public void V2_P1588_WritesTheReport()
        {
            List<Card> pool = LoadPool();
            const int seeds = 60;
            var bands = new Dictionary<int, (int level, int castle, AIDifficultyTier tier)>
            {
                { 1, (7, 3, AIDifficultyTier.Novice) },
                { 2, (35, 7, AIDifficultyTier.Veteran) },
                { 3, (62, 10, AIDifficultyTier.Master) },
            };
            var midCounts = new Dictionary<int, int[]> { { 1, new[] { 0, 3, 3, 2, 2, 0, 0, 0 } }, { 2, new[] { 0, 1, 3, 3, 3, 0, 0, 0 } }, { 3, new[] { 0, 0, 2, 4, 4, 0, 0, 0 } } };
            int[] strongCounts = { 0, 0, 0, 0, 6, 4, 0, 0 };
            var doc = new StringBuilder();
            doc.AppendLine("# Battle redesign - P1588 (robustness of the campaign HP plan across player deck tiers)");
            doc.AppendLine();
            doc.AppendLine("Same harness and rules as P1575 (shipped rules, cap 12, spells cost Energy, player-only reinforcement after clashes 4 and 8, real `SimpleAIOpponent` deployment, BS limits on 1-1 to 1-3 only, chapter 2/3 = shipped mirrored AI with the chapter tier loadout on both sides). Player band per chapter: Avatar 7 / Castle 3, Avatar 35 / Castle 7, Avatar 62 / Castle 10; HP by the live rule. Enemy HP: 'today' = `GenerateAIOpponentForStage` as shipped; 'plan' = the UNSCALED tier HP times the plan hpScale (the same meaning of s as P1575; it replaces today's value, e.g. 1-1 6.9 replaces 2.3). Plan: chapter 1 = 1-1 6.9, 1-2 4.0, 1-3 4.0, 1-4 3.0, 1-5 3.0, 1-6 1.5, 1-7 3.0, 1-8 3.0, 1-9 3.0, 1-10 2.9, 1-11 1.5, 1-12 1.5; chapters 2 and 3 all 4.0.");
            doc.AppendLine("Player decks (10 cards): **starter** = the 10 starter cards; **mid** = a random draw per seed of rarity 1-4 cards (chapter 1: 3xR1 3xR2 2xR3 2xR4; chapter 2: 1xR1 3xR2 3xR3 3xR4; chapter 3: 2xR2 4xR3 4xR4); **strong** = 6xR4 + 4xR5 (R5 cards take two lane slots). Loadouts: chapter 1 = Firestorm + Mend + War Cry for every deck; chapters 2-3 = the tier loadout. " + seeds + " paired seeds per cell. 'win' = KO or higher Avatar HP at the cap; '3-star' = win with TicksTaken <= 10; 'spell share' = share of unit HP removed by spells. Seconds = ticks x 2.9.");
            doc.AppendLine();
            doc.AppendLine("## 1. Per stage");
            doc.AppendLine();
            doc.AppendLine("| stage | deck | cell | enemy HP | avg ticks | p10 | p90 | win | stall | cap hit | spell share | 3-star |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");

            var agg = new List<(int ch, string deck, string cell, string stage, ScenarioMetrics m, double star, double win)>();
            var flags = new List<string>();
            List<CampaignStageData> stageList = CampaignMapPresenter.GetAllStagesForTests().Where(s => s != null && s.stageId != null && SoloAIScalingSystem.ChapterOfStage(s.stageId) >= 1 && SoloAIScalingSystem.ChapterOfStage(s.stageId) <= 3).ToList();
            foreach (CampaignStageData stage in stageList)
            {
                int ch = SoloAIScalingSystem.ChapterOfStage(stage.stageId);
                var band = bands[ch];
                var empire = new PlayerEmpireData();
                empire.SetLevelsForTesting(band.level, band.castle, barracksLevel: 25);
                empire.InitializeTCGModifiers();
                int playerHp = empire.StartingAvatarHealth;
                float today = SoloAIScalingSystem.StageHpScaleOf(stage.stageId);
                int todayHp = new SoloAIScalingSystem().GenerateAIOpponentForStage(empire, stage.stageId).MaxAvatarHealth;
                SoloAIScalingSystem.SetStageHpScaleForTests(stage.stageId, 1f);
                int baseHp = new SoloAIScalingSystem().GenerateAIOpponentForStage(empire, stage.stageId).MaxAvatarHealth;
                SoloAIScalingSystem.SetStageHpScaleForTests(stage.stageId, Mathf.Approximately(today, 1f) ? (float?)null : today);
                double planScale = ch == 1 ? P1588Plan[stage.stageId] : 4.0;
                int planHp = (int)Math.Round(baseHp * planScale);

                var profile = new ProfileConfig { Label = $"A{band.level}/C{band.castle}", AvatarLevel = band.level, CastleLevel = band.castle, Tier = band.tier };
                string[] ids1 = stage.stageId == "1-1" ? new string[0] : stage.stageId == "1-2" ? new[] { "vital_spark" } : stage.stageId == "1-3" ? new[] { "cinder_lash" } : null;
                foreach (string deckName in new[] { "starter", "mid", "strong" })
                {
                    Func<List<Card>, System.Random, List<Card>> deck = deckName == "starter" ? (Func<List<Card>, System.Random, List<Card>>)((p, r) => DeckOf(p, StarterDeckIds))
                        : deckName == "mid" ? (p, r) => MixDeck(p, midCounts[ch], r) : (p, r) => MixDeck(p, strongCounts, r);
                    var results = new Dictionary<string, (ScenarioMetrics m, double star)>();
                    foreach (var (cell, hp) in new[] { ("today", todayHp), ("plan", planHp) })
                    {
                        var setup = new MatchSetup { PlayerDeck = deck, EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = playerHp, EnemyAvatarHp = hp };
                        ScenarioKnobs pk, ek;
                        if (ch == 1)
                        {
                            pk = Ch1Shipped(CasterPolicy.HumanLike, new[] { "firestorm", "mend", "war_cry" }, false);
                            ek = ids1 != null ? Ch1Shipped(ids1.Length == 0 ? CasterPolicy.None : CasterPolicy.AiGated, ids1, true) : Ch1Shipped(CasterPolicy.AiGated, null, false);
                        }
                        else
                        {
                            pk = Ch1Shipped(CasterPolicy.HumanLike, null, false);
                            ek = Ch1Shipped(CasterPolicy.AiGated, null, false);
                        }

                        List<MatchRecord> rec = Records(pool, profile, pk, ek, setup, seeds);
                        ScenarioMetrics m = ScenarioMetrics.From("s", profile.Label, rec);
                        double star = rec.Count == 0 ? 0 : rec.Count(x => x.PlayerWon && x.Ticks <= 10) / (double)rec.Count;
                        results[cell] = (m, star);
                        agg.Add((ch, deckName, cell, stage.stageId, m, star, m.PlayerWinRate));
                        doc.AppendLine($"| {stage.stageId} | {deckName} | {cell} | {hp} | {N(m.AverageTicks, "0.0")} | {N(m.P10Ticks, "0")} | {N(m.P90Ticks, "0")} | {P(m.PlayerWinRate)} | {P(m.StallRate)} | {P(m.CapRate)} | {P(m.SpellShareOfUnitDamage)} | {P(star)} |");
                    }

                    ScenarioMetrics pm = results["plan"].m, tm = results["today"].m;
                    var why = new List<string>();
                    if (stage.stageId == "1-10") why.Add("stage 1-10 (asked)");
                    if (pm.AverageTicks < 5) why.Add($"avg {N(pm.AverageTicks, "0.0")} < 5");
                    if (pm.AverageTicks > 10) why.Add($"avg {N(pm.AverageTicks, "0.0")} > 10");
                    if (pm.PlayerWinRate < tm.PlayerWinRate - 0.05) why.Add($"win {P(tm.PlayerWinRate)} -> {P(pm.PlayerWinRate)}");
                    if (why.Count > 0) flags.Add($"| {stage.stageId} | {deckName} | {string.Join("; ", why)} |");
                }
            }

            doc.AppendLine();
            doc.AppendLine("## 2. Per chapter and deck (plan cell; 'today' for comparison)");
            doc.AppendLine();
            doc.AppendLine("| chapter | deck | stages | avg of avg ticks | stages < 5 ticks | stages > 10 ticks | avg p10 | avg win plan | avg win today | avg stall | avg cap hit | avg 3-star plan | avg 3-star today |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (int ch in new[] { 1, 2, 3 })
                foreach (string deckName in new[] { "starter", "mid", "strong" })
                {
                    var pl = agg.Where(a => a.ch == ch && a.deck == deckName && a.cell == "plan").ToList();
                    var td = agg.Where(a => a.ch == ch && a.deck == deckName && a.cell == "today").ToList();
                    doc.AppendLine($"| {ch} | {deckName} | {pl.Count} | {N(pl.Average(a => a.m.AverageTicks), "0.0")} | {pl.Count(a => a.m.AverageTicks < 5)} | {pl.Count(a => a.m.AverageTicks > 10)} | {N(pl.Average(a => a.m.P10Ticks), "0.0")} | {P(pl.Average(a => a.win))} | {P(td.Average(a => a.win))} | {P(pl.Average(a => a.m.StallRate))} | {P(pl.Average(a => a.m.CapRate))} | {P(pl.Average(a => a.star))} | {P(td.Average(a => a.star))} |");
                }

            doc.AppendLine();
            doc.AppendLine("## 3. Flags (plan cell)");
            doc.AppendLine();
            doc.AppendLine("Stage 1-10 always listed; any stage with average < 5 or > 10 ticks; any win-rate drop > 5 points against today (same deck).");
            doc.AppendLine();
            doc.AppendLine("| stage | deck | reason |");
            doc.AppendLine("|---|---|---|");
            foreach (string f in flags) doc.AppendLine(f);

            doc.AppendLine();
            doc.AppendLine("## 4. Can 1-6, 1-11 and 1-12 be lengthened by a weaker enemy deck?");
            doc.AppendLine();
            doc.AppendLine("Player = the 10 starter cards (the only tier these stages are balanced on). Enemy deck variants built from the stage's own deck: **stage deck** = as shipped; **weak-2** = its 2 strongest cards (Attack + Health) replaced by the 2 weakest rarity 1-2 pool cards not already in the deck; **weak-4** = its 4 strongest replaced the same way. The stage decks are shown first. Cells at hpScale 1.5 (the plan) and 3.0 (the value the other stages use), enemy HP = unscaled tier HP x s.");
            doc.AppendLine();
            ProfileConfig p1 = new ProfileConfig { Label = "A7/C3", AvatarLevel = 7, CastleLevel = 3, Tier = AIDifficultyTier.Novice };
            var e1 = new PlayerEmpireData(); e1.SetLevelsForTesting(7, 3, barracksLevel: 25); e1.InitializeTCGModifiers();
            doc.AppendLine("| stage | enemy deck (name R/ATK/HP) |");
            doc.AppendLine("|---|---|");
            foreach (string sid in new[] { "1-6", "1-11", "1-12" })
            {
                CampaignStageData st = CampaignMapPresenter.GetStageForTests(sid);
                List<Card> dk = DeckOf(pool, st.enemyDeckCardIds);
                doc.AppendLine($"| {sid} | {string.Join(", ", dk.Select(c => $"{c.DisplayName} R{c.Rarity}/{c.Attack}/{c.Health}"))} |");
            }

            doc.AppendLine();
            doc.AppendLine("| stage | enemy deck | s | enemy HP | avg ticks | p10 | p90 | win | stall | cap hit | 3-star |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (string sid in new[] { "1-6", "1-11", "1-12" })
            {
                CampaignStageData st = CampaignMapPresenter.GetStageForTests(sid);
                SoloAIScalingSystem.SetStageHpScaleForTests(sid, 1f);
                int baseHp = new SoloAIScalingSystem().GenerateAIOpponentForStage(e1, sid).MaxAvatarHealth;
                SoloAIScalingSystem.SetStageHpScaleForTests(sid, sid == "1-1" ? 2.3f : (float?)null);
                foreach (var (variant, k) in new[] { ("stage deck", 0), ("weak-2", 2), ("weak-4", 4) })
                    foreach (double s in new[] { 1.5, 3.0 })
                    {
                        int hp = (int)Math.Round(baseHp * s);
                        var setup = new MatchSetup { PlayerDeck = (p, r) => DeckOf(p, StarterDeckIds), EnemyDeck = (p, r) => k == 0 ? DeckOf(p, st.enemyDeckCardIds) : WeakenDeck(DeckOf(p, st.enemyDeckCardIds), p, k), PlayerAvatarHp = e1.StartingAvatarHealth, EnemyAvatarHp = hp };
                        ScenarioKnobs pk = Ch1Shipped(CasterPolicy.HumanLike, new[] { "firestorm", "mend", "war_cry" }, false);
                        ScenarioKnobs ek = Ch1Shipped(CasterPolicy.AiGated, null, false);
                        List<MatchRecord> rec = Records(pool, p1, pk, ek, setup, seeds);
                        ScenarioMetrics m = ScenarioMetrics.From("w", p1.Label, rec);
                        double star = rec.Count == 0 ? 0 : rec.Count(x => x.PlayerWon && x.Ticks <= 10) / (double)rec.Count;
                        doc.AppendLine($"| {sid} | {variant} | {s:0.0} | {hp} | {N(m.AverageTicks, "0.0")} | {N(m.P10Ticks, "0")} | {N(m.P90Ticks, "0")} | {P(m.PlayerWinRate)} | {P(m.StallRate)} | {P(m.CapRate)} | {P(star)} |");
                    }
            }

            doc.AppendLine();
            WriteDoc(P1588Doc, doc.ToString());
            Debug.Log("[BattleRedesign] wrote " + DocPath(P1588Doc));
        }

        // ------------------------------------------------------------------ P1593
        private const string P1593Doc = "BATTLE_REDESIGN_P1593_2026-11-17.md";

        [Test]
        public void V2_P1593_WritesTheReport()
        {
            List<Card> pool = LoadPool();
            const int seeds = 60;
            var doc = new StringBuilder();
            doc.AppendLine("# Battle redesign - P1593 (Chapter 1 hpScale tuning, starter and mid decks)");
            doc.AppendLine();
            doc.AppendLine("Harness and rules as P1588 (shipped rules, cap 12, Avatar 7 / Castle 3 player band, player HP by the live rule, real `SimpleAIOpponent`, mirrored Novice AI with the tier loadout, human-like player with Firestorm + Mend + War Cry). hpScale s = the UNSCALED tier HP x s (187 for stages 1-2 and on). Decks: **starter** = the 10 starter cards; **mid** = per seed 3xR1 3xR2 2xR3 2xR4. 3-star = win with TicksTaken <= 10. " + seeds + " paired seeds per cell. Pick rule: the highest s where the starter deck keeps win >= 97% AND 3-star >= 85%.");
            doc.AppendLine();
            doc.AppendLine("## 1. Sweep");
            doc.AppendLine();
            doc.AppendLine("| stage | s | enemy HP | deck | avg ticks | p10 | p90 | win | 3-star | passes pick rule (starter) |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            var empire = new PlayerEmpireData();
            empire.SetLevelsForTesting(7, 3, barracksLevel: 25);
            empire.InitializeTCGModifiers();
            int playerHp = empire.StartingAvatarHealth;
            var profile = new ProfileConfig { Label = "A7/C3", AvatarLevel = 7, CastleLevel = 3, Tier = AIDifficultyTier.Novice };
            int[] midCounts = { 0, 3, 3, 2, 2, 0, 0, 0 };
            var plan = new List<(string id, double[] scales)>
            {
                ("1-4", new[] { 1.5, 2.0, 2.5, 3.0 }), ("1-5", new[] { 1.5, 2.0, 2.5, 3.0 }), ("1-7", new[] { 1.5, 2.0, 2.5, 3.0 }),
                ("1-8", new[] { 1.5, 2.0, 2.5, 3.0 }), ("1-9", new[] { 1.5, 2.0, 2.5, 3.0 }), ("1-10", new[] { 1.5, 2.0, 2.5, 3.0 }),
                ("1-6", new[] { 1.5, 1.75, 2.0, 2.25, 2.5, 3.0 }), ("1-11", new[] { 1.5, 1.75, 2.0, 2.25, 2.5, 3.0 }), ("1-12", new[] { 1.5, 1.75, 2.0, 2.25, 2.5, 3.0 }),
            };
            var picks = new List<string>();
            var baseHpOf = new Dictionary<string, int>();
            foreach (var (id, scales) in plan)
            {
                CampaignStageData stage = CampaignMapPresenter.GetStageForTests(id);
                float today = SoloAIScalingSystem.StageHpScaleOf(id);
                SoloAIScalingSystem.SetStageHpScaleForTests(id, 1f);
                int baseHp = new SoloAIScalingSystem().GenerateAIOpponentForStage(empire, id).MaxAvatarHealth;
                SoloAIScalingSystem.SetStageHpScaleForTests(id, Mathf.Approximately(today, 1f) ? (float?)null : today);
                baseHpOf[id] = baseHp;
                double best = -1; string bestText = "none passes";
                foreach (double s in scales)
                {
                    int hp = (int)Math.Round(baseHp * s);
                    var passRow = new Dictionary<string, (ScenarioMetrics m, double star)>();
                    foreach (string deckName in new[] { "starter", "mid" })
                    {
                        Func<List<Card>, System.Random, List<Card>> deck = deckName == "starter" ? (Func<List<Card>, System.Random, List<Card>>)((p, r) => DeckOf(p, StarterDeckIds)) : (p, r) => MixDeck(p, midCounts, r);
                        var setup = new MatchSetup { PlayerDeck = deck, EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = playerHp, EnemyAvatarHp = hp };
                        ScenarioKnobs pk = Ch1Shipped(CasterPolicy.HumanLike, new[] { "firestorm", "mend", "war_cry" }, false);
                        ScenarioKnobs ek = Ch1Shipped(CasterPolicy.AiGated, null, false);
                        List<MatchRecord> rec = Records(pool, profile, pk, ek, setup, seeds);
                        ScenarioMetrics m = ScenarioMetrics.From("s", profile.Label, rec);
                        double star = rec.Count == 0 ? 0 : rec.Count(x => x.PlayerWon && x.Ticks <= 10) / (double)rec.Count;
                        passRow[deckName] = (m, star);
                    }

                    var st = passRow["starter"];
                    bool pass = st.m.PlayerWinRate >= 0.97 && st.star >= 0.85;
                    if (pass && s > best) { best = s; bestText = $"{s:0.##} (starter {N(st.m.AverageTicks, "0.0")} ticks, win {P(st.m.PlayerWinRate)}, 3-star {P(st.star)})"; }
                    foreach (string deckName in new[] { "starter", "mid" })
                    {
                        var r = passRow[deckName];
                        doc.AppendLine($"| {id} | {s:0.##} | {hp} | {deckName} | {N(r.m.AverageTicks, "0.0")} | {N(r.m.P10Ticks, "0")} | {N(r.m.P90Ticks, "0")} | {P(r.m.PlayerWinRate)} | {P(r.star)} | {(deckName == "starter" ? (pass ? "YES" : "no") : "")} |");
                    }
                }

                picks.Add($"| {id} | {bestText} |");
            }

            doc.AppendLine();
            doc.AppendLine("## 2. Pick per stage (highest s with starter win >= 97% and 3-star >= 85%)");
            doc.AppendLine();
            doc.AppendLine("| stage | pick |");
            doc.AppendLine("|---|---|");
            foreach (string p in picks) doc.AppendLine(p);

            // ---------------- isolation
            doc.AppendLine();
            doc.AppendLine("## 3. Why do 1-6, 1-11 and 1-12 collapse? (starter deck, 100 seeds)");
            doc.AppendLine();
            doc.AppendLine("The three stage decks have 3 cards each. Columns: how the player loses (his Avatar reaches 0, versus a lower HP fraction at the tick-12 cap); Avatar damage by lane (overflow into the Avatar, per battle, summed over both sides' lanes: 'to player' is what the enemy's lane deals); the player's lane coverage right after clash 1 (lanes that still hold a living unit, of 3) and living units; the enemy's survivors; and the enemy deck's raw numbers.");
            doc.AppendLine();
            doc.AppendLine("| stage | s | enemy HP | win | loss = player Avatar KO | loss = cap on HP fraction | to player F / M / B | to enemy F / M / B | player lanes occupied after clash 1 | player / enemy units after clash 1 | player Avatar HP end (avg, losses) | enemy Avatar HP end (avg, losses) | first tick a player lane empties | enemy deck: units / total ATK / total HP |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (string id in new[] { "1-6", "1-11", "1-12", "1-4" })
            {
                CampaignStageData stage = CampaignMapPresenter.GetStageForTests(id);
                List<Card> dk = DeckOf(pool, stage.enemyDeckCardIds);
                foreach (double s in new[] { 1.5, 2.0, 2.5, 3.0 })
                {
                    int hp = (int)Math.Round(baseHpOf[id] * s);
                    var setup = new MatchSetup { PlayerDeck = (p, r) => DeckOf(p, StarterDeckIds), EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = playerHp, EnemyAvatarHp = hp };
                    ScenarioKnobs pk = Ch1Shipped(CasterPolicy.HumanLike, new[] { "firestorm", "mend", "war_cry" }, false);
                    ScenarioKnobs ek = Ch1Shipped(CasterPolicy.AiGated, null, false);
                    int n = 0, wins = 0, lossKo = 0, lossCap = 0;
                    var toP = new double[3]; var toE = new double[3];
                    double lanes = 0, pu = 0, eu = 0, pEnd = 0, eEnd = 0, firstEmpty = 0; int firstEmptyN = 0;
                                        foreach (int seed in BattleRedesignScenarioRunner.Seeds(100))
                    {
                        MatchRecord rec = BattleRedesignScenarioRunner.PlayOne(pool, profile, pk, ek, seed, NewController, Dispose, setup, (tick, c, last, r) =>
                        {
                            if (last.LaneResults != null)
                                foreach (LaneClashResult lr in last.LaneResults)
                                {
                                    int li = lr.Lane == Lane.Front ? 0 : lr.Lane == Lane.Middle ? 1 : 2;
                                    toP[li] += lr.OverflowToA; toE[li] += lr.OverflowToB;
                                }

                            if (tick == 1)
                            {
                                lanes += new[] { Lane.Front, Lane.Middle, Lane.Back }.Count(l => c.PlayerState.Lanes[l].Cards.Any(u => u != null && u.IsAlive));
                                pu += c.PlayerState.Lanes.Values.Sum(l => l.Cards.Count(u => u != null && u.IsAlive));
                                eu += c.EnemyState.Lanes.Values.Sum(l => l.Cards.Count(u => u != null && u.IsAlive));
                            }

                        });
                        if (rec == null) continue;
                        n++;
                        if (rec.PlayerWon) wins++;
                        else
                        {
                            pEnd += rec.PlayerAvatarEnd; eEnd += rec.EnemyAvatarEnd;
                            if (rec.End == EndKind.Ko || rec.End == EndKind.BothKo) lossKo++; else lossCap++;
                            if (rec.FirstUnitDeathTick > 0) { firstEmpty += rec.FirstUnitDeathTick; firstEmptyN++; }
                        }
                    }

                    int losses = Math.Max(1, n - wins);
                    doc.AppendLine($"| {id} | {s:0.##} | {hp} | {P(wins / (double)Math.Max(1, n))} | {lossKo} | {lossCap} | {N(toP[0] / n, "0.0")} / {N(toP[1] / n, "0.0")} / {N(toP[2] / n, "0.0")} | {N(toE[0] / n, "0.0")} / {N(toE[1] / n, "0.0")} / {N(toE[2] / n, "0.0")} | {N(lanes / n, "0.0")} | {N(pu / n, "0.0")} / {N(eu / n, "0.0")} | {(n - wins == 0 ? "-" : N(pEnd / losses, "0"))} | {(n - wins == 0 ? "-" : N(eEnd / losses, "0"))} | {(firstEmptyN == 0 ? "-" : N(firstEmpty / firstEmptyN, "0.0"))} (first unit death, losses) | {dk.Count} / {dk.Sum(c => c.Attack)} / {dk.Sum(c => c.Health)} |");
                }
            }

            doc.AppendLine();
            WriteDoc(P1593Doc, doc.ToString());
            Debug.Log("[BattleRedesign] wrote " + DocPath(P1593Doc));
        }

        // ------------------------------------------------------------------ P1597
        private const string P1597Doc = "BATTLE_REDESIGN_P1597_2026-11-17.md";

        [Test]
        public void V2_P1597_WritesTheReport()
        {
            List<Card> pool = LoadPool();
            const int seeds = 60;
            var doc = new StringBuilder();
            doc.AppendLine("# Battle redesign - P1597 (Back-lane formation on 1-6, 1-11, 1-12; siege vs overflow damage)");
            doc.AppendLine();
            doc.AppendLine("Same harness as P1593 (shipped rules, cap 12, Avatar 7 / Castle 3 player, real `SimpleAIOpponent` for the enemy, mirrored Novice AI, human-like Firestorm + Mend + War Cry). Player formations: **harness** = the P1588/P1593 routine (`DeployWholeSquad`: strongest card first, first lane with room in the order Front, Middle, Back); **AUTO** = the production `AutoFormation.Deploy` (one card per lane per round, order Front, Middle, Back, cheapest slot weight then highest cost then highest attack); **back-first** = the strongest affordable card is placed in the Back lane first, then the harness routine fills the rest. hpScale s = unscaled tier HP x s. Damage to an Avatar is split from the resolver's own result: **siege** = `SiegeDamageToSide*` (the exposed-Avatar siege, already includes its overtime scaling); **overflow** = the rest of `DamageDealtToSide*` (lane overflow after the overtime multiplier). " + seeds + " paired seeds per cell. 3-star = win with TicksTaken <= 10.");
            doc.AppendLine();
            var empire = new PlayerEmpireData();
            empire.SetLevelsForTesting(7, 3, barracksLevel: 25);
            empire.InitializeTCGModifiers();
            int playerHp = empire.StartingAvatarHealth;
            var profile = new ProfileConfig { Label = "A7/C3", AvatarLevel = 7, CastleLevel = 3, Tier = AIDifficultyTier.Novice };
            int[] midCounts = { 0, 3, 3, 2, 2, 0, 0, 0 };
            string[] formationNames = { "harness (front first)", "AUTO (production)", "back-first" };

            doc.AppendLine("## 1. Cells");
            doc.AppendLine();
            doc.AppendLine("| stage | deck | formation | s | enemy HP | win | avg ticks | 3-star | lock-in units F / M / B | to player, all battles: overflow / siege | to player, in losses: overflow / siege | to enemy, all battles: overflow / siege |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
            var best = new Dictionary<string, double>();
            var formationSamples = new Dictionary<string, string>();
            foreach (string id in new[] { "1-6", "1-11", "1-12" })
            {
                CampaignStageData stage = CampaignMapPresenter.GetStageForTests(id);
                float today = SoloAIScalingSystem.StageHpScaleOf(id);
                SoloAIScalingSystem.SetStageHpScaleForTests(id, 1f);
                int baseHp = new SoloAIScalingSystem().GenerateAIOpponentForStage(empire, id).MaxAvatarHealth;
                SoloAIScalingSystem.SetStageHpScaleForTests(id, Mathf.Approximately(today, 1f) ? (float?)null : today);
                foreach (string deckName in new[] { "starter", "mid" })
                    for (int f = 0; f < 3; f++)
                        foreach (double s in new[] { 1.5, 1.75, 2.0, 2.5, 3.0 })
                        {
                            int hp = (int)Math.Round(baseHp * s);
                            Func<List<Card>, System.Random, List<Card>> deck = deckName == "starter" ? (Func<List<Card>, System.Random, List<Card>>)((p, r) => DeckOf(p, StarterDeckIds)) : (p, r) => MixDeck(p, midCounts, r);
                            var setup = new MatchSetup { PlayerDeck = deck, EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = playerHp, EnemyAvatarHp = hp, PlayerFormation = f };
                            ScenarioKnobs pk = Ch1Shipped(CasterPolicy.HumanLike, new[] { "firestorm", "mend", "war_cry" }, false);
                            ScenarioKnobs ek = Ch1Shipped(CasterPolicy.AiGated, null, false);
                            int n = 0, wins = 0, stars = 0, losses = 0;
                            double ticks = 0, ovP = 0, siP = 0, ovE = 0, siE = 0, ovPL = 0, siPL = 0;
                            var lane = new double[3];
                            foreach (int seed in BattleRedesignScenarioRunner.Seeds(seeds))
                            {
                                double bOvP = 0, bSiP = 0, bOvE = 0, bSiE = 0;
                                MatchRecord rec = BattleRedesignScenarioRunner.PlayOne(pool, profile, pk, ek, seed, NewController, Dispose, setup, (tick, c, last, r) =>
                                {
                                    bSiP += last.SiegeDamageToSideA; bOvP += last.DamageDealtToSideA - last.SiegeDamageToSideA;
                                    bSiE += last.SiegeDamageToSideB; bOvE += last.DamageDealtToSideB - last.SiegeDamageToSideB;
                                });
                                if (rec == null) continue;
                                n++; ticks += rec.Ticks;
                                for (int i = 0; i < 3; i++) lane[i] += rec.PlayerLaneUnits[i];
                                ovP += bOvP; siP += bSiP; ovE += bOvE; siE += bSiE;
                                if (rec.PlayerWon) { wins++; if (rec.Ticks <= 10) stars++; }
                                else { losses++; ovPL += bOvP; siPL += bSiP; }
                                string key = $"{deckName}|{f}";
                                if (!formationSamples.ContainsKey(key)) formationSamples[key] = rec.PlayerFormationText;
                            }

                            double win = wins / (double)Math.Max(1, n);
                            string bk = $"{id}|{deckName}|{f}";
                            if (win >= 0.97 && (!best.ContainsKey(bk) || s > best[bk])) best[bk] = s;
                            doc.AppendLine($"| {id} | {deckName} | {formationNames[f]} | {s:0.##} | {hp} | {P(win)} | {N(ticks / Math.Max(1, n), "0.0")} | {P(stars / (double)Math.Max(1, n))} | {N(lane[0] / n, "0.0")} / {N(lane[1] / n, "0.0")} / {N(lane[2] / n, "0.0")} | {N(ovP / n, "0")} / {N(siP / n, "0")} | {(losses == 0 ? "-" : N(ovPL / losses, "0") + " / " + N(siPL / losses, "0"))} | {N(ovE / n, "0")} / {N(siE / n, "0")} |");
                        }
            }

            doc.AppendLine();
            doc.AppendLine("## 2. Highest hpScale with win >= 97% (of 1.5, 1.75, 2.0, 2.5, 3.0)");
            doc.AppendLine();
            doc.AppendLine("| stage | deck | harness (front first) | AUTO (production) | back-first |");
            doc.AppendLine("|---|---|---|---|---|");
            foreach (string id in new[] { "1-6", "1-11", "1-12" })
                foreach (string deckName in new[] { "starter", "mid" })
                {
                    string C(int f) => best.TryGetValue($"{id}|{deckName}|{f}", out double v) ? v.ToString("0.##") : "none";
                    doc.AppendLine($"| {id} | {deckName} | {C(0)} | {C(1)} | {C(2)} |");
                }

            doc.AppendLine();
            doc.AppendLine("## 3. What each formation puts on the board (first seed, Avatar 7 / Castle 3 resource budget)");
            doc.AppendLine();
            doc.AppendLine("| deck | formation | lanes |");
            doc.AppendLine("|---|---|---|");
            foreach (string deckName in new[] { "starter", "mid" })
                for (int f = 0; f < 3; f++)
                    doc.AppendLine($"| {deckName} | {formationNames[f]} | {formationSamples[$"{deckName}|{f}"]} |");

            doc.AppendLine();
            WriteDoc(P1597Doc, doc.ToString());
            Debug.Log("[BattleRedesign] wrote " + DocPath(P1597Doc));
        }

        // ------------------------------------------------------------------ P1603
        private const string P1603Doc = "BATTLE_REDESIGN_P1603_2026-11-17.md";

        [Test]
        public void V2_P1603_WritesTheReport()
        {
            List<Card> pool = LoadPool();
            const int seeds = 60;
            var bands = new Dictionary<int, (int level, int castle, AIDifficultyTier tier)>
            {
                { 1, (7, 3, AIDifficultyTier.Novice) },
                { 2, (35, 7, AIDifficultyTier.Veteran) },
                { 3, (62, 10, AIDifficultyTier.Master) },
            };
            var midCounts = new Dictionary<int, int[]> { { 1, new[] { 0, 3, 3, 2, 2, 0, 0, 0 } }, { 2, new[] { 0, 1, 3, 3, 3, 0, 0, 0 } }, { 3, new[] { 0, 0, 2, 4, 4, 0, 0, 0 } } };
            int[] strongCounts = { 0, 0, 0, 0, 6, 4, 0, 0 };
            var doc = new StringBuilder();
            doc.AppendLine("# Battle redesign - P1603 (whole campaign under AUTO and the empty-Back harness formation)");
            doc.AppendLine();
            doc.AppendLine("Harness and rules as P1588/P1597 (shipped rules, cap 12, spells cost Energy, player-only reinforcement after clashes 4 and 8, real `SimpleAIOpponent` deployment, BS limits on 1-1 to 1-3 only, chapters 2-3 shipped mirrored AI with the chapter tier loadout on both sides). Player band: Avatar 7 / Castle 3, Avatar 35 / Castle 7, Avatar 62 / Castle 10; HP by the live rule. Formations: **AUTO** = production `AutoFormation.Deploy` (fills Front, Middle and Back); **empty-Back** = the earlier harness routine (`DeployWholeSquad`, Front then Middle then Back first-fit; with these decks and budgets it leaves the Back lane empty). hpScale s = the unscaled tier HP x s (replaces today's value). Decks: starter, mid (random per seed: chapter 1 = 3xR1 3xR2 2xR3 2xR4; chapter 2 = 1xR1 3xR2 3xR3 3xR4; chapter 3 = 2xR2 4xR3 4xR4), strong (6xR4 + 4xR5). " + seeds + " paired seeds per cell. 3-star = win with TicksTaken <= 10. Every chapter 1 stage is included; chapters 2 and 3 are sampled at 6 stages each (evenly spaced: 2-1, 2-5, 2-9, 2-13, 2-17, 2-21 and 3-1, 3-6, 3-12, 3-18, 3-24, 3-30). Sweep: chapter 1 stages 1-4 to 1-12 at 1.5, 2, 3, 4, 5; stages 1-1 to 1-3 and chapters 2-3 at 3, 4, 5, 6.");
            doc.AppendLine();
            doc.AppendLine("## 1. Cells");
            doc.AppendLine();
            doc.AppendLine("| stage | s | enemy HP | deck | formation | avg ticks | p10 | p90 | win | 3-star | stall |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");

            var sampleIds = new HashSet<string> { "2-1", "2-5", "2-9", "2-13", "2-17", "2-21", "3-1", "3-6", "3-12", "3-18", "3-24", "3-30" };
            List<CampaignStageData> stageList = CampaignMapPresenter.GetAllStagesForTests().Where(s => s != null && s.stageId != null)
                .Where(s => { int c = SoloAIScalingSystem.ChapterOfStage(s.stageId); return c == 1 || ((c == 2 || c == 3) && sampleIds.Contains(s.stageId)); }).ToList();
            var cellMap = new Dictionary<string, (ScenarioMetrics m, double star)>();
            var picks = new List<string>();
            foreach (CampaignStageData stage in stageList)
            {
                int ch = SoloAIScalingSystem.ChapterOfStage(stage.stageId);
                var band = bands[ch];
                var empire = new PlayerEmpireData();
                empire.SetLevelsForTesting(band.level, band.castle, barracksLevel: 25);
                empire.InitializeTCGModifiers();
                int playerHp = empire.StartingAvatarHealth;
                float today = SoloAIScalingSystem.StageHpScaleOf(stage.stageId);
                SoloAIScalingSystem.SetStageHpScaleForTests(stage.stageId, 1f);
                int baseHp = new SoloAIScalingSystem().GenerateAIOpponentForStage(empire, stage.stageId).MaxAvatarHealth;
                SoloAIScalingSystem.SetStageHpScaleForTests(stage.stageId, Mathf.Approximately(today, 1f) ? (float?)null : today);
                bool early = stage.stageId == "1-1" || stage.stageId == "1-2" || stage.stageId == "1-3";
                double[] scales = ch == 1 && !early ? new[] { 1.5, 2.0, 3.0, 4.0, 5.0 } : new[] { 3.0, 4.0, 5.0, 6.0 };
                var profile = new ProfileConfig { Label = $"A{band.level}/C{band.castle}", AvatarLevel = band.level, CastleLevel = band.castle, Tier = band.tier };
                string[] ids1 = stage.stageId == "1-1" ? new string[0] : stage.stageId == "1-2" ? new[] { "vital_spark" } : stage.stageId == "1-3" ? new[] { "cinder_lash" } : null;
                foreach (double s in scales)
                {
                    int hp = (int)Math.Round(baseHp * s);
                    foreach (string deckName in new[] { "starter", "mid", "strong" })
                        foreach (int f in new[] { 1, 0 })
                        {
                            Func<List<Card>, System.Random, List<Card>> deck = deckName == "starter" ? (Func<List<Card>, System.Random, List<Card>>)((p, r) => DeckOf(p, StarterDeckIds))
                                : deckName == "mid" ? (p, r) => MixDeck(p, midCounts[ch], r) : (p, r) => MixDeck(p, strongCounts, r);
                            var setup = new MatchSetup { PlayerDeck = deck, EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = playerHp, EnemyAvatarHp = hp, PlayerFormation = f };
                            ScenarioKnobs pk, ek;
                            if (ch == 1)
                            {
                                pk = Ch1Shipped(CasterPolicy.HumanLike, new[] { "firestorm", "mend", "war_cry" }, false);
                                ek = ids1 != null ? Ch1Shipped(ids1.Length == 0 ? CasterPolicy.None : CasterPolicy.AiGated, ids1, true) : Ch1Shipped(CasterPolicy.AiGated, null, false);
                            }
                            else
                            {
                                pk = Ch1Shipped(CasterPolicy.HumanLike, null, false);
                                ek = Ch1Shipped(CasterPolicy.AiGated, null, false);
                            }

                            List<MatchRecord> rec = Records(pool, profile, pk, ek, setup, seeds);
                            ScenarioMetrics m = ScenarioMetrics.From("s", profile.Label, rec);
                            double star = rec.Count == 0 ? 0 : rec.Count(x => x.PlayerWon && x.Ticks <= 10) / (double)rec.Count;
                            cellMap[$"{stage.stageId}|{s}|{deckName}|{f}"] = (m, star);
                            doc.AppendLine($"| {stage.stageId} | {s:0.##} | {hp} | {deckName} | {(f == 1 ? "AUTO" : "empty-Back")} | {N(m.AverageTicks, "0.0")} | {N(m.P10Ticks, "0")} | {N(m.P90Ticks, "0")} | {P(m.PlayerWinRate)} | {P(star)} | {P(m.StallRate)} |");
                        }
                }

                // pick: conditions on the starter deck
                string best = null; int bestMet = -1; double bestDist = 1e9; string bestFail = ""; double bestS = -1; bool bestFull = false;
                foreach (double s in scales)
                {
                    var a = cellMap[$"{stage.stageId}|{s}|starter|1"]; var h = cellMap[$"{stage.stageId}|{s}|starter|0"];
                    var fails = new List<string>();
                    if (a.m.PlayerWinRate < 0.97) fails.Add($"AUTO win {P(a.m.PlayerWinRate)} < 97%");
                    if (a.star < 0.85) fails.Add($"AUTO 3-star {P(a.star)} < 85%");
                    if (a.m.AverageTicks < 7 || a.m.AverageTicks > 10) fails.Add($"AUTO avg {N(a.m.AverageTicks, "0.0")} outside 7-10");
                    if (h.m.PlayerWinRate < 0.85) fails.Add($"empty-Back win {P(h.m.PlayerWinRate)} < 85%");
                    int met = 4 - fails.Count;
                    double dist = Math.Abs(a.m.AverageTicks - 8.5);
                    bool full = fails.Count == 0;
                    bool better = bestFull ? (full && s > bestS) : (full || met > bestMet || (met == bestMet && dist < bestDist));
                    if (better)
                    {
                        best = $"s {s:0.##} (AUTO starter {N(a.m.AverageTicks, "0.0")} ticks, win {P(a.m.PlayerWinRate)}, 3-star {P(a.star)}; empty-Back win {P(h.m.PlayerWinRate)}; AUTO mid win {P(cellMap[$"{stage.stageId}|{s}|mid|1"].m.PlayerWinRate)}, strong win {P(cellMap[$"{stage.stageId}|{s}|strong|1"].m.PlayerWinRate)})";
                        bestMet = met; bestDist = dist; bestFail = string.Join("; ", fails); bestS = s; bestFull = full;
                    }
                }

                picks.Add($"| {stage.stageId} | {(bestFull ? "all four met" : "COMPROMISE: " + bestFail)} | {best} |");
            }

            doc.AppendLine();
            doc.AppendLine("## 2. Recommendation per stage");
            doc.AppendLine();
            doc.AppendLine("Highest s where, with the STARTER deck: AUTO win >= 97%, AUTO 3-star >= 85%, AUTO average 7-10 ticks, and empty-Back win >= 85%. When no s meets all four: the s meeting the most conditions (ties: average closest to 8.5 ticks), with the failing conditions listed.");
            doc.AppendLine();
            doc.AppendLine("| stage | status | pick |");
            doc.AppendLine("|---|---|---|");
            foreach (string p in picks) doc.AppendLine(p);

            doc.AppendLine();
            WriteDoc(P1603Doc, doc.ToString());
            Debug.Log("[BattleRedesign] wrote " + DocPath(P1603Doc));
        }

        // ------------------------------------------------------------------ P1610
        private const string P1610Doc = "BATTLE_REDESIGN_P1610_2026-11-17.md";

        [Test]
        public void V2_P1610_WritesTheReport()
        {
            List<Card> pool = LoadPool();
            const int seeds = 60;
            var doc = new StringBuilder();
            doc.AppendLine("# Battle redesign - P1610 (stage 1-4 stall under AUTO; chapters 2 and 3 at hpScale 5.0)");
            doc.AppendLine();
            doc.AppendLine("Harness, rules and decks as P1603 (shipped rules, cap 12, real `SimpleAIOpponent`, player band Avatar 7 / Castle 3 for chapter 1, Avatar 35 / Castle 7 for chapter 2, Avatar 62 / Castle 10 for chapter 3, production `AutoFormation.Deploy` for the player). hpScale s = unscaled tier HP x s. 3-star = win with TicksTaken <= 10. Stall = a run of >= 3 zero-damage ticks (no unit HP lost, no Avatar damage).");
            doc.AppendLine();

            // ---------------- 1. stage 1-4
            doc.AppendLine("## 1. Stage 1-4 under AUTO, starter deck");
            doc.AppendLine();
            var empire1 = new PlayerEmpireData();
            empire1.SetLevelsForTesting(7, 3, barracksLevel: 25);
            empire1.InitializeTCGModifiers();
            var profile1 = new ProfileConfig { Label = "A7/C3", AvatarLevel = 7, CastleLevel = 3, Tier = AIDifficultyTier.Novice };
            CampaignStageData s14 = CampaignMapPresenter.GetStageForTests("1-4");
            float today14 = SoloAIScalingSystem.StageHpScaleOf("1-4");
            SoloAIScalingSystem.SetStageHpScaleForTests("1-4", 1f);
            int base14 = new SoloAIScalingSystem().GenerateAIOpponentForStage(empire1, "1-4").MaxAvatarHealth;
            SoloAIScalingSystem.SetStageHpScaleForTests("1-4", Mathf.Approximately(today14, 1f) ? (float?)null : today14);
            List<Card> deck14 = DeckOf(pool, s14.enemyDeckCardIds);
            doc.AppendLine("Enemy stage deck: " + string.Join(", ", deck14.Select(c => $"{c.DisplayName} (R{c.Rarity}, ATK {c.Attack}, HP {c.Health}, {c.Class}, {c.Element})")) + ".");
            doc.AppendLine();
            doc.AppendLine("Starter deck: " + string.Join(", ", DeckOf(pool, StarterDeckIds).Select(c => $"{c.DisplayName} (R{c.Rarity}, ATK {c.Attack}, HP {c.Health}, cost {c.ResourceCost})")) + ".");
            doc.AppendLine();
            doc.AppendLine("| formation | s | battles | stalled | stalled battles won | avg ticks | stalled tick: both boards empty | stalled tick: one side has no units | stalled tick: both sides have units | lane pairs on stalled ticks: both empty / empty vs 0-attack / both occupied 0-attack / empty vs attacker / both occupied with attack | avg living units on a stalled tick: player / enemy |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            var samples = new List<string>();
            foreach (int f in new[] { 1, 0 })
                foreach (double s in new[] { 1.5, 3.0 })
                {
                    int hp = (int)Math.Round(base14 * s);
                    var setup = new MatchSetup { PlayerDeck = (p, r) => DeckOf(p, StarterDeckIds), EnemyDeck = (p, r) => DeckOf(p, s14.enemyDeckCardIds), PlayerAvatarHp = empire1.StartingAvatarHealth, EnemyAvatarHp = hp, PlayerFormation = f };
                    ScenarioKnobs pk = Ch1Shipped(CasterPolicy.HumanLike, new[] { "firestorm", "mend", "war_cry" }, false);
                    ScenarioKnobs ek = Ch1Shipped(CasterPolicy.AiGated, null, false);
                    int n = 0, stalled = 0, stalledWon = 0; double ticks = 0;
                    long stalledTicks = 0, bothEmpty = 0, oneNone = 0, bothHave = 0, pEE = 0, pEZ = 0, pZZ = 0, pEA = 0, pBA = 0, unitsP = 0, unitsE = 0;
                    var prev = new Dictionary<MatchRecord, int>();
                    foreach (int seed in BattleRedesignScenarioRunner.Seeds(100))
                    {
                        string firstSample = null;
                        MatchRecord rec = BattleRedesignScenarioRunner.PlayOne(pool, profile1, pk, ek, seed, NewController, Dispose, setup, (tick, c, last, r) =>
                        {
                            prev.TryGetValue(r, out int before);
                            prev[r] = r.StallTicks;
                            if (r.StallTicks <= before) return;
                            stalledTicks++;
                            int pLive = 0, eLive = 0;
                            var desc = new List<string>();
                            foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                            {
                                var pu = c.PlayerState.Lanes[lane].Cards.Where(u => u != null && u.IsAlive).ToList();
                                var eu = c.EnemyState.Lanes[lane].Cards.Where(u => u != null && u.IsAlive).ToList();
                                pLive += pu.Count; eLive += eu.Count;
                                int pa = pu.Sum(u => u.Attack), ea = eu.Sum(u => u.Attack);
                                if (pu.Count == 0 && eu.Count == 0) pEE++;
                                else if (pu.Count == 0 || eu.Count == 0) { if ((pu.Count == 0 ? ea : pa) == 0) pEZ++; else pEA++; }
                                else if (pa == 0 && ea == 0) pZZ++;
                                else pBA++;
                                desc.Add($"{lane}: P[{string.Join(",", pu.Select(u => u.Definition.DisplayName + " " + u.Attack + "/" + u.CurrentHealth))}] vs E[{string.Join(",", eu.Select(u => u.Definition.DisplayName + " " + u.Attack + "/" + u.CurrentHealth))}]");
                            }

                            unitsP += pLive; unitsE += eLive;
                            if (pLive == 0 && eLive == 0) bothEmpty++; else if (pLive == 0 || eLive == 0) oneNone++; else bothHave++;
                            if (firstSample == null && f == 1 && s == 1.5) firstSample = $"tick {tick}, player Avatar {c.PlayerState.AvatarHealth}, enemy Avatar {c.EnemyState.AvatarHealth}: " + string.Join(" ; ", desc);
                        });
                        if (rec == null) continue;
                        n++; ticks += rec.Ticks;
                        bool st = rec.LongestStall >= 3;
                        if (st) { stalled++; if (rec.PlayerWon) stalledWon++; if (firstSample != null && samples.Count < 3) samples.Add(firstSample); }
                    }

                    double d = Math.Max(1, stalledTicks);
                    doc.AppendLine($"| {(f == 1 ? "AUTO" : "empty-Back")} | {s:0.##} | {n} | {stalled} | {stalledWon} | {N(ticks / n, "0.0")} | {P(bothEmpty / d)} | {P(oneNone / d)} | {P(bothHave / d)} | {P(pEE / (3 * d))} / {P(pEZ / (3 * d))} / {P(pZZ / (3 * d))} / {P(pEA / (3 * d))} / {P(pBA / (3 * d))} | {N(unitsP / d, "0.0")} / {N(unitsE / d, "0.0")} |");
                }

            doc.AppendLine();
            doc.AppendLine("Example boards on a stalled tick (AUTO, s 1.5):");
            doc.AppendLine();
            foreach (string sm in samples) doc.AppendLine("- " + sm);

            // ---------------- 2. chapters 2 and 3 at 5.0
            doc.AppendLine();
            doc.AppendLine("## 2. Chapters 2 and 3, hpScale 5.0, AUTO, starter and mid decks, 60 seeds");
            doc.AppendLine();
            doc.AppendLine("Flags: avg < 6 ticks, avg > 10 ticks, win < 97%, 3-star < 85%.");
            doc.AppendLine();
            doc.AppendLine("| stage | deck | enemy HP | avg ticks | p10 | p90 | win | 3-star | stall | flag |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            var bands = new Dictionary<int, (int level, int castle, AIDifficultyTier tier)> { { 2, (35, 7, AIDifficultyTier.Veteran) }, { 3, (62, 10, AIDifficultyTier.Master) } };
            var midCounts = new Dictionary<int, int[]> { { 2, new[] { 0, 1, 3, 3, 3, 0, 0, 0 } }, { 3, new[] { 0, 0, 2, 4, 4, 0, 0, 0 } } };
            var flagged = new List<string>();
            int total = 0;
            foreach (CampaignStageData stage in CampaignMapPresenter.GetAllStagesForTests().Where(s => s != null && s.stageId != null && (SoloAIScalingSystem.ChapterOfStage(s.stageId) == 2 || SoloAIScalingSystem.ChapterOfStage(s.stageId) == 3)))
            {
                int ch = SoloAIScalingSystem.ChapterOfStage(stage.stageId);
                var band = bands[ch];
                var empire = new PlayerEmpireData();
                empire.SetLevelsForTesting(band.level, band.castle, barracksLevel: 25);
                empire.InitializeTCGModifiers();
                float today = SoloAIScalingSystem.StageHpScaleOf(stage.stageId);
                SoloAIScalingSystem.SetStageHpScaleForTests(stage.stageId, 1f);
                int baseHp = new SoloAIScalingSystem().GenerateAIOpponentForStage(empire, stage.stageId).MaxAvatarHealth;
                SoloAIScalingSystem.SetStageHpScaleForTests(stage.stageId, Mathf.Approximately(today, 1f) ? (float?)null : today);
                int hp = (int)Math.Round(baseHp * 5.0);
                var profile = new ProfileConfig { Label = $"A{band.level}/C{band.castle}", AvatarLevel = band.level, CastleLevel = band.castle, Tier = band.tier };
                foreach (string deckName in new[] { "starter", "mid" })
                {
                    Func<List<Card>, System.Random, List<Card>> deck = deckName == "starter" ? (Func<List<Card>, System.Random, List<Card>>)((p, r) => DeckOf(p, StarterDeckIds)) : (p, r) => MixDeck(p, midCounts[ch], r);
                    var setup = new MatchSetup { PlayerDeck = deck, EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = empire.StartingAvatarHealth, EnemyAvatarHp = hp, PlayerFormation = 1 };
                    ScenarioKnobs pk = Ch1Shipped(CasterPolicy.HumanLike, null, false);
                    ScenarioKnobs ek = Ch1Shipped(CasterPolicy.AiGated, null, false);
                    List<MatchRecord> rec = Records(pool, profile, pk, ek, setup, seeds);
                    ScenarioMetrics m = ScenarioMetrics.From("s", profile.Label, rec);
                    double star = rec.Count == 0 ? 0 : rec.Count(x => x.PlayerWon && x.Ticks <= 10) / (double)rec.Count;
                    var why = new List<string>();
                    if (m.AverageTicks < 6) why.Add("avg < 6");
                    if (m.AverageTicks > 10) why.Add("avg > 10");
                    if (m.PlayerWinRate < 0.97) why.Add("win < 97%");
                    if (star < 0.85) why.Add("3-star < 85%");
                    total++;
                    if (why.Count > 0) flagged.Add($"{stage.stageId} {deckName}: {string.Join(", ", why)} (avg {N(m.AverageTicks, "0.0")}, win {P(m.PlayerWinRate)}, 3-star {P(star)})");
                    doc.AppendLine($"| {stage.stageId} | {deckName} | {hp} | {N(m.AverageTicks, "0.0")} | {N(m.P10Ticks, "0")} | {N(m.P90Ticks, "0")} | {P(m.PlayerWinRate)} | {P(star)} | {P(m.StallRate)} | {(why.Count == 0 ? "" : string.Join(", ", why))} |");
                }
            }

            doc.AppendLine();
            doc.AppendLine($"## 3. Flagged cells ({flagged.Count} of {total})");
            doc.AppendLine();
            if (flagged.Count == 0) doc.AppendLine("None.");
            foreach (string f in flagged) doc.AppendLine("- " + f);
            doc.AppendLine();
            WriteDoc(P1610Doc, doc.ToString());
            Debug.Log("[BattleRedesign] wrote " + DocPath(P1610Doc));
        }

        // ------------------------------------------------------------------ P1623
        private const string P1623Doc = "BATTLE_REDESIGN_P1623_2026-11-17.md";

        [Test]
        public void V2_P1623_WritesTheReport()
        {
            List<Card> pool = LoadPool();
            const int seeds = 60;
            const double secPerTick = 3.0;
            var bands = new Dictionary<int, (int level, int castle, AIDifficultyTier tier)>
            {
                { 1, (7, 3, AIDifficultyTier.Novice) },
                { 2, (35, 7, AIDifficultyTier.Veteran) },
                { 3, (62, 10, AIDifficultyTier.Master) },
            };
            var midCounts = new Dictionary<int, int[]> { { 1, new[] { 0, 3, 3, 2, 2, 0, 0, 0 } }, { 2, new[] { 0, 1, 3, 3, 3, 0, 0, 0 } }, { 3, new[] { 0, 0, 2, 4, 4, 0, 0, 0 } } };
            int[] strongCounts = { 0, 0, 0, 0, 6, 4, 0, 0 };
            var doc = new StringBuilder();
            doc.AppendLine("# Battle redesign - P1623 (enemy-only HP scaled to a target battle length, cap 28)");
            doc.AppendLine();
            doc.AppendLine("Shipped rules with a simulation-only cap: hard cap tick 28, overtime x1.5 and the exposed-Avatar siege from tick 18, late overtime x2 from tick 24; spells cost Energy; player-only reinforcement after clashes 4 and 8; real `SimpleAIOpponent`; production `AutoFormation.Deploy` for the player; BS spell limits on 1-1 and 1-3, mirrored Novice AI on 1-6, shipped mirrored AI with the chapter tier loadout on chapters 2 and 3. Player band Avatar 7 / Castle 3, Avatar 35 / Castle 7, Avatar 62 / Castle 10 (HP by the live rule, NOT scaled). Decks: starter; mid (chapter 1: 3xR1 3xR2 2xR3 2xR4; chapter 2: 1xR1 3xR2 3xR3 3xR4; chapter 3: 2xR2 4xR3 4xR4); strong (6xR4 + 4xR5).");
            doc.AppendLine("Method: for each stage and deck I first MEASURE the deck's damage output: the same battle with the enemy Avatar at 100000 HP and the siege switched off, cut at tick 8; output = average damage to the enemy Avatar per clash (units, overflow and the Back-lane reach included). Enemy Avatar HP = target ticks T x output, for T = 12, 16 and 20 ('HP0'). That first guess ignores that units die and the siege/overtime shorten the real fight, so I measure the real battle length once, then correct the HP by T / measured average ticks (clamped 0.5x to 2x) and measure again ('HP1', the final cell). Both measurements are reported. " + seeds + " paired seeds per cell. Seconds = ticks x " + secPerTick + " (1x speed). 'draw' = both Avatars die together or equal HP fraction at the cap; 'cap hit' = both Avatars alive at tick 28; 'stall' = a run of >= 3 zero-damage ticks.");
            doc.AppendLine();
            doc.AppendLine("| stage | deck | target T | deck output / clash | HP0 | HP0: avg ticks | HP1 | avg ticks | seconds | p10 | p90 | win | stall | draw | cap hit | 3-star at 10 |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");

            var cells = new List<(string stage, string deck, int target, ScenarioMetrics m)>();
            string[] stageIds = { "1-1", "1-3", "1-6", "2-1", "2-11", "2-21", "3-1", "3-15", "3-30" };
            foreach (string id in stageIds)
            {
                CampaignStageData stage = CampaignMapPresenter.GetStageForTests(id);
                int ch = SoloAIScalingSystem.ChapterOfStage(id);
                var band = bands[ch];
                var empire = new PlayerEmpireData();
                empire.SetLevelsForTesting(band.level, band.castle, barracksLevel: 25);
                empire.InitializeTCGModifiers();
                int playerHp = empire.StartingAvatarHealth;
                var profile = new ProfileConfig { Label = $"A{band.level}/C{band.castle}", AvatarLevel = band.level, CastleLevel = band.castle, Tier = band.tier };
                string[] ids1 = id == "1-1" ? new string[0] : id == "1-3" ? new[] { "cinder_lash" } : null;

                ScenarioKnobs Pk(int cap, bool noSiege)
                {
                    ScenarioKnobs k = ch == 1 ? Ch1Shipped(CasterPolicy.HumanLike, new[] { "firestorm", "mend", "war_cry" }, false) : Ch1Shipped(CasterPolicy.HumanLike, null, false);
                    k.MaxTicks = cap; k.TickShift = 11; k.LateOvertimeAt = 24;
                    if (noSiege) k.SiegeFraction = 0f;
                    return k;
                }

                ScenarioKnobs Ek(int cap)
                {
                    ScenarioKnobs k = ch == 1 ? (ids1 != null ? Ch1Shipped(ids1.Length == 0 ? CasterPolicy.None : CasterPolicy.AiGated, ids1, true) : Ch1Shipped(CasterPolicy.AiGated, null, false)) : Ch1Shipped(CasterPolicy.AiGated, null, false);
                    k.MaxTicks = cap; k.TickShift = 11; k.LateOvertimeAt = 24;
                    return k;
                }

                foreach (string deckName in new[] { "starter", "mid", "strong" })
                {
                    Func<List<Card>, System.Random, List<Card>> deck = deckName == "starter" ? (Func<List<Card>, System.Random, List<Card>>)((p, r) => DeckOf(p, StarterDeckIds))
                        : deckName == "mid" ? (p, r) => MixDeck(p, midCounts[ch], r) : (p, r) => MixDeck(p, strongCounts, r);
                    MatchSetup Setup(int hp) => new MatchSetup { PlayerDeck = deck, EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = playerHp, EnemyAvatarHp = hp, PlayerFormation = 1 };

                    // 1. damage output
                    List<MatchRecord> probe = Records(pool, profile, Pk(8, true), Ek(8), Setup(100000), seeds);
                    double output = probe.Count == 0 ? 1 : probe.Average(r => (r.EnemyAvatarMax - r.EnemyAvatarEnd) / (double)Math.Max(1, r.Ticks));
                    output = Math.Max(1, output);

                    foreach (int target in new[] { 12, 16, 20 })
                    {
                        int hp0 = Math.Max(50, (int)Math.Round(target * output));
                        List<MatchRecord> r0 = Records(pool, profile, Pk(28, false), Ek(28), Setup(hp0), seeds);
                        ScenarioMetrics m0 = ScenarioMetrics.From("0", profile.Label, r0);
                        double factor = Math.Max(0.5, Math.Min(2.0, target / Math.Max(1.0, m0.AverageTicks)));
                        int hp1 = Math.Max(50, (int)Math.Round(hp0 * factor));
                        List<MatchRecord> r1 = Records(pool, profile, Pk(28, false), Ek(28), Setup(hp1), seeds);
                        ScenarioMetrics m1 = ScenarioMetrics.From("1", profile.Label, r1);
                        double star = r1.Count == 0 ? 0 : r1.Count(x => x.PlayerWon && x.Ticks <= 10) / (double)r1.Count;
                        cells.Add((id, deckName, target, m1));
                        doc.AppendLine($"| {id} | {deckName} | {target} | {N(output, "0.0")} | {hp0} | {N(m0.AverageTicks, "0.0")} | {hp1} | {N(m1.AverageTicks, "0.0")} | {N(m1.AverageTicks * secPerTick, "0")} | {N(m1.P10Ticks, "0")} | {N(m1.P90Ticks, "0")} | {P(m1.PlayerWinRate)} | {P(m1.StallRate)} | {P(m1.TrueDrawRate)} | {P(m1.CapRate)} | {P(star)} |");
                    }
                }
            }

            doc.AppendLine();
            doc.AppendLine("## Summary per deck and target (mean over the 9 stages; worst case in brackets)");
            doc.AppendLine();
            doc.AppendLine("| deck | target T | avg ticks | seconds | avg p10 | avg p90 | win (worst) | stall (worst) | draw (worst) | cap hit (worst) | stages with stall >= 5% | stages with win < 97% |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (string deckName in new[] { "starter", "mid", "strong" })
                foreach (int target in new[] { 12, 16, 20 })
                {
                    var c = cells.Where(x => x.deck == deckName && x.target == target).ToList();
                    doc.AppendLine($"| {deckName} | {target} | {N(c.Average(x => x.m.AverageTicks), "0.0")} | {N(c.Average(x => x.m.AverageTicks) * secPerTick, "0")} | {N(c.Average(x => x.m.P10Ticks), "0.0")} | {N(c.Average(x => x.m.P90Ticks), "0.0")} | {P(c.Average(x => x.m.PlayerWinRate))} ({P(c.Min(x => x.m.PlayerWinRate))}) | {P(c.Average(x => x.m.StallRate))} ({P(c.Max(x => x.m.StallRate))}) | {P(c.Average(x => x.m.TrueDrawRate))} ({P(c.Max(x => x.m.TrueDrawRate))}) | {P(c.Average(x => x.m.CapRate))} ({P(c.Max(x => x.m.CapRate))}) | {c.Count(x => x.m.StallRate >= 0.05)} of {c.Count} | {c.Count(x => x.m.PlayerWinRate < 0.97)} of {c.Count} |");
                }

            doc.AppendLine();
            WriteDoc(P1623Doc, doc.ToString());
            Debug.Log("[BattleRedesign] wrote " + DocPath(P1623Doc));
        }

        // ------------------------------------------------------------------ P1631
        private static readonly string[] P1631Decks = { "starter", "mid", "strong", "owner39", "swarm", "r3only", "r4only", "heavy", "glass" };
        private static readonly string[] P1631Stages = { "1-1", "1-3", "1-6", "2-1", "2-11", "2-21", "3-1", "3-15", "3-30" };

        private static Func<List<Card>, System.Random, List<Card>> P1631Deck(string name, int ch)
        {
            int[] mid = ch == 1 ? new[] { 0, 3, 3, 2, 2, 0, 0, 0 } : ch == 2 ? new[] { 0, 1, 3, 3, 3, 0, 0, 0 } : new[] { 0, 0, 2, 4, 4, 0, 0, 0 };
            switch (name)
            {
                case "starter": return (p, r) => DeckOf(p, StarterDeckIds);
                case "mid": return (p, r) => MixDeck(p, mid, r);
                case "strong": return (p, r) => MixDeck(p, new[] { 0, 0, 0, 0, 6, 4, 0, 0 }, r);
                case "owner39": return (p, r) => MixDeck(p, new[] { 0, 0, 0, 1, 4, 4, 1, 0 }, r);
                case "swarm": return (p, r) => MixDeck(p, new[] { 0, 5, 5, 0, 0, 0, 0, 0 }, r);
                case "r3only": return (p, r) => MixDeck(p, new[] { 0, 0, 0, 10, 0, 0, 0, 0 }, r);
                case "r4only": return (p, r) => MixDeck(p, new[] { 0, 0, 0, 0, 10, 0, 0, 0 }, r);
                case "heavy": return (p, r) => MixDeck(p, new[] { 0, 0, 0, 0, 0, 5, 3, 2 }, r);
                default: return (p, r) => p.Where(c => !c.Retired && c.Rarity >= 3 && c.Rarity <= 5).OrderByDescending(c => c.Attack / (double)Math.Max(1, c.Health)).ThenBy(c => c.Id).Take(10).ToList();
            }
        }

        private static ProfileConfig P1631Profile(string deck, int ch)
        {
            if (deck == "owner39") return new ProfileConfig { Label = "A39/C15", AvatarLevel = 39, CastleLevel = 15, Tier = AIDifficultyTier.Veteran };
            return ch == 1 ? new ProfileConfig { Label = "A7/C3", AvatarLevel = 7, CastleLevel = 3, Tier = AIDifficultyTier.Novice }
                : ch == 2 ? new ProfileConfig { Label = "A35/C7", AvatarLevel = 35, CastleLevel = 7, Tier = AIDifficultyTier.Veteran }
                : new ProfileConfig { Label = "A62/C10", AvatarLevel = 62, CastleLevel = 10, Tier = AIDifficultyTier.Master };
        }

        private static (ScenarioKnobs p, ScenarioKnobs e) P1631Knobs(string id, int ch, int cap, bool noSiege)
        {
            string[] ids1 = id == "1-1" ? new string[0] : id == "1-3" ? new[] { "cinder_lash" } : null;
            ScenarioKnobs pk = ch == 1 ? Ch1Shipped(CasterPolicy.HumanLike, new[] { "firestorm", "mend", "war_cry" }, false) : Ch1Shipped(CasterPolicy.HumanLike, null, false);
            ScenarioKnobs ek = ch == 1 ? (ids1 != null ? Ch1Shipped(ids1.Length == 0 ? CasterPolicy.None : CasterPolicy.AiGated, ids1, true) : Ch1Shipped(CasterPolicy.AiGated, null, false)) : Ch1Shipped(CasterPolicy.AiGated, null, false);
            foreach (ScenarioKnobs k in new[] { pk, ek }) { k.MaxTicks = cap; k.TickShift = 11; k.LateOvertimeAt = 24; }
            if (noSiege) pk.SiegeFraction = 0f;
            return (pk, ek);
        }

        [Test]
        public void V2_P1631a_CollectsTheData()
        {
            List<Card> pool = LoadPool();
            var csv = new StringBuilder();
            csv.AppendLine("stage,deck,seed,output," + string.Join(",", BattleRedesignScenarioRunner.FeatNames));
            foreach (string id in P1631Stages)
            {
                CampaignStageData stage = CampaignMapPresenter.GetStageForTests(id);
                int ch = SoloAIScalingSystem.ChapterOfStage(id);
                foreach (string deckName in P1631Decks)
                {
                    ProfileConfig profile = P1631Profile(deckName, ch);
                    var empire = new PlayerEmpireData();
                    empire.SetLevelsForTesting(profile.AvatarLevel, profile.CastleLevel, barracksLevel: 25);
                    empire.InitializeTCGModifiers();
                    var setup = new MatchSetup { PlayerDeck = P1631Deck(deckName, ch), EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = empire.StartingAvatarHealth, EnemyAvatarHp = 100000, PlayerFormation = 1 };
                    var (pk, ek) = P1631Knobs(id, ch, 8, true);
                    foreach (MatchRecord r in Records(LoadPool(), profile, pk, ek, setup, 60))
                    {
                        double output = (r.EnemyAvatarMax - r.EnemyAvatarEnd) / (double)Math.Max(1, r.Ticks);
                        csv.AppendLine($"{id},{deckName},{r.Seed},{output.ToString("0.###", CultureInfo.InvariantCulture)}," + string.Join(",", r.Feat.Select(v => v.ToString("0.###", CultureInfo.InvariantCulture))));
                    }
                }
            }

            WriteDoc("BATTLE_REDESIGN_P1631_DATA.csv", csv.ToString());
            Debug.Log("[BattleRedesign] wrote " + DocPath("BATTLE_REDESIGN_P1631_DATA.csv"));
        }

        // ------------------------------------------------------------------ P1631b
        private const string P1631Doc = "BATTLE_REDESIGN_P1631_2026-11-17.md";

        // closed form fitted on BATTLE_REDESIGN_P1631_DATA.csv:  est = 0.528 S + 3.235 O + 0.605 H
        public static double P1631Estimate(double[] f)
        {
            double s = 0, o = 0;
            for (int i = 0; i < 3; i++)
            {
                double a = f[3 * i], ph = f[3 * i + 1];
                double ea = f[9 + 3 * i], eh = f[9 + 3 * i + 1], en = f[9 + 3 * i + 2];
                bool clear1 = a >= eh || en == 0;
                bool surv = ph > ea || ea == 0;
                if (clear1 && surv) s += a;
                o += Math.Max(0, a - eh);
            }

            return 0.528 * s + 3.235 * o + 0.605 * f[18];
        }

        [Test]
        public void V2_P1631b_ValidatesTheFormula()
        {
            List<Card> pool = LoadPool();
            const int seeds = 60;
            var doc = new StringBuilder();
            doc.AppendLine("# Battle redesign - P1631 (closed-form damage-output estimator and the battle-length spread it gives)");
            doc.AppendLine();
            doc.AppendLine("Estimator (computed from the board at lock-in, no simulation): `est = 0.528 S + 3.235 O + 0.605 H`, where per lane L: a = the lane's total ATK, h = the lane's total HP, ea / eh / en = the enemy lane's total ATK, total HP and unit count; `clears` = (a >= eh) or the enemy lane is empty; `survives` = (h > ea) or ea = 0; S = sum of a over lanes that clear and survive; O = sum over lanes of max(0, a - eh); H = total ATK of the cards left in hand that the leftover Resource can pay for (reinforcement at clash 4 / 8). Fitted by least squares on 4,860 battles (9 stages x 9 decks x 60 seeds; the data file is `docs/BATTLE_REDESIGN_P1631_DATA.csv`). 'Output' = average damage to the enemy Avatar per clash over the first 8 clashes with the enemy Avatar at 100000 HP and the siege off (the same measurement as P1623).");
            doc.AppendLine();
            doc.AppendLine("Validation: for every seed I read the lock-in board (a probe battle), compute `est`, set enemy Avatar HP = T x est, and fight the real battle on the P1623 rules (cap 28, overtime and siege from tick 18, late overtime from 24, AUTO formation, shipped rules). 'oracle' = the same but HP = T x the output measured for that very seed (a perfect estimator), to separate estimator error from the battle's own variation. 60 seeds per cell; seconds at 3 s per clash. Decks: starter, mid, strong, owner39 (level-39 profile, 1xR3 4xR4 4xR5 1xR6), swarm (5xR1 5xR2), r3only, r4only, heavy (5xR5 3xR6 2xR7), glass (the 10 highest ATK/HP-ratio cards of R3-R5).");
            doc.AppendLine();
            doc.AppendLine("| stage | deck | est vs measured: mean abs error | worst | T | est: avg ticks | est: p10 / p90 | est: sd of ticks | oracle: avg ticks | oracle: sd | est: win | est: stall | est: cap hit |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            var agg = new List<(string deck, int t, double avg, double sd, double oavg, double osd, double win, double stall, double cap, double mae, double worst)>();
            foreach (string id in P1631Stages)
            {
                CampaignStageData stage = CampaignMapPresenter.GetStageForTests(id);
                int ch = SoloAIScalingSystem.ChapterOfStage(id);
                foreach (string deckName in P1631Decks)
                {
                    ProfileConfig profile = P1631Profile(deckName, ch);
                    var empire = new PlayerEmpireData();
                    empire.SetLevelsForTesting(profile.AvatarLevel, profile.CastleLevel, barracksLevel: 25);
                    empire.InitializeTCGModifiers();
                    var probeSetup = new MatchSetup { PlayerDeck = P1631Deck(deckName, ch), EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = empire.StartingAvatarHealth, EnemyAvatarHp = 100000, PlayerFormation = 1 };
                    var (ppk, pek) = P1631Knobs(id, ch, 8, true);
                    var (rpk, rek) = P1631Knobs(id, ch, 28, false);
                    var est = new List<double>(); var outp = new List<double>(); var seedList = new List<int>();
                    foreach (int seed in BattleRedesignScenarioRunner.Seeds(seeds))
                    {
                        MatchRecord pr = BattleRedesignScenarioRunner.PlayOne(pool, profile, ppk, pek, seed, NewController, Dispose, probeSetup);
                        if (pr == null) continue;
                        seedList.Add(seed);
                        est.Add(P1631Estimate(pr.Feat));
                        outp.Add((pr.EnemyAvatarMax - pr.EnemyAvatarEnd) / (double)Math.Max(1, pr.Ticks));
                    }

                    double mae = 0, worst = 0;
                    for (int i = 0; i < est.Count; i++) { double e = Math.Abs(est[i] - outp[i]) / Math.Max(1, outp[i]); mae += e; worst = Math.Max(worst, e); }
                    mae /= Math.Max(1, est.Count);
                    foreach (int target in new[] { 12, 16, 20 })
                    {
                        var ticksEst = new List<double>(); var ticksOr = new List<double>(); int wins = 0, stalled = 0, capHit = 0, n = 0;
                        for (int i = 0; i < seedList.Count; i++)
                        {
                            var se = new MatchSetup { PlayerDeck = probeSetup.PlayerDeck, EnemyDeck = probeSetup.EnemyDeck, PlayerAvatarHp = probeSetup.PlayerAvatarHp, EnemyAvatarHp = Math.Max(50, (int)Math.Round(target * est[i])), PlayerFormation = 1 };
                            MatchRecord re = BattleRedesignScenarioRunner.PlayOne(pool, profile, rpk, rek, seedList[i], NewController, Dispose, se);
                            var so = new MatchSetup { PlayerDeck = probeSetup.PlayerDeck, EnemyDeck = probeSetup.EnemyDeck, PlayerAvatarHp = probeSetup.PlayerAvatarHp, EnemyAvatarHp = Math.Max(50, (int)Math.Round(target * Math.Max(1, outp[i]))), PlayerFormation = 1 };
                            MatchRecord ro = BattleRedesignScenarioRunner.PlayOne(pool, profile, rpk, rek, seedList[i], NewController, Dispose, so);
                            if (re == null || ro == null) continue;
                            n++; ticksEst.Add(re.Ticks); ticksOr.Add(ro.Ticks);
                            if (re.PlayerWon) wins++;
                            if (re.LongestStall >= 3) stalled++;
                            if (re.End == EndKind.CapHealthWin || re.End == EndKind.CapDraw) capHit++;
                        }

                        double Avg(List<double> l) => l.Count == 0 ? 0 : l.Average();
                        double Sd(List<double> l) { if (l.Count < 2) return 0; double m = l.Average(); return Math.Sqrt(l.Sum(x => (x - m) * (x - m)) / (l.Count - 1)); }
                        double Pct(List<double> l, double p) { var s2 = l.OrderBy(x => x).ToList(); return s2.Count == 0 ? 0 : s2[(int)Math.Floor((s2.Count - 1) * p)]; }
                        agg.Add((deckName, target, Avg(ticksEst), Sd(ticksEst), Avg(ticksOr), Sd(ticksOr), wins / (double)Math.Max(1, n), stalled / (double)Math.Max(1, n), capHit / (double)Math.Max(1, n), mae, worst));
                        doc.AppendLine($"| {id} | {deckName} | {P(mae)} | {P(worst)} | {target} | {N(Avg(ticksEst), "0.0")} | {N(Pct(ticksEst, 0.1), "0")} / {N(Pct(ticksEst, 0.9), "0")} | {N(Sd(ticksEst), "0.0")} | {N(Avg(ticksOr), "0.0")} | {N(Sd(ticksOr), "0.0")} | {P(wins / (double)Math.Max(1, n))} | {P(stalled / (double)Math.Max(1, n))} | {P(capHit / (double)Math.Max(1, n))} |");
                    }
                }
            }

            doc.AppendLine();
            doc.AppendLine("## Summary per deck and target (mean over the 9 stages)");
            doc.AppendLine();
            doc.AppendLine("| deck | T | est: avg ticks | seconds | est: sd of ticks | oracle: avg ticks | oracle: sd | est win | est stall | est cap hit | est mean abs error vs measured output | worst single battle |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (string deckName in P1631Decks)
                foreach (int t in new[] { 12, 16, 20 })
                {
                    var c = agg.Where(x => x.deck == deckName && x.t == t).ToList();
                    doc.AppendLine($"| {deckName} | {t} | {N(c.Average(x => x.avg), "0.0")} | {N(c.Average(x => x.avg) * 3, "0")} | {N(c.Average(x => x.sd), "0.0")} | {N(c.Average(x => x.oavg), "0.0")} | {N(c.Average(x => x.osd), "0.0")} | {P(c.Average(x => x.win))} | {P(c.Average(x => x.stall))} | {P(c.Average(x => x.cap))} | {P(c.Average(x => x.mae))} | {P(c.Max(x => x.worst))} |");
                }

            doc.AppendLine();
            doc.AppendLine("## Over all decks and stages");
            doc.AppendLine();
            doc.AppendLine("| T | est: avg ticks | min cell avg | max cell avg | avg sd within a cell | oracle: avg sd | win | stall | cap hit | mean abs estimator error | worst single battle |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (int t in new[] { 12, 16, 20 })
            {
                var c = agg.Where(x => x.t == t).ToList();
                doc.AppendLine($"| {t} | {N(c.Average(x => x.avg), "0.0")} | {N(c.Min(x => x.avg), "0.0")} | {N(c.Max(x => x.avg), "0.0")} | {N(c.Average(x => x.sd), "0.0")} | {N(c.Average(x => x.osd), "0.0")} | {P(c.Average(x => x.win))} | {P(c.Average(x => x.stall))} | {P(c.Average(x => x.cap))} | {P(c.Average(x => x.mae))} | {P(c.Max(x => x.worst))} |");
            }

            doc.AppendLine();
            WriteDoc(P1631Doc, doc.ToString());
            Debug.Log("[BattleRedesign] wrote " + DocPath(P1631Doc));
        }

        // ------------------------------------------------------------------ P1642
        private const string P1642Doc = "BATTLE_REDESIGN_P1642_VALIDATION_2026-11-17.md";

        private sealed class AdaptiveResult
        {
            public int Hp; public bool Fallback; public string Reason = ""; public double Output; public int Hp0; public double DryTicks; public double Factor = 1; public int Iterations;
        }

        // The algorithm of docs/ADAPTIVE_ENEMY_HP_SPEC_2026-11-17.md, written against the harness (the same real BattleController and LaneBattleResolver CR will drive).
        private AdaptiveResult AdaptiveHp(List<Card> pool, ProfileConfig profile, string stageId, int ch, MatchSetup template, int seed, int target, int baselineHp, int floorHp = 0, int ceilHp = 0, CasterPolicy dryPolicy = CasterPolicy.HumanLike, int maxCorrections = 1)
        {
            var res = new AdaptiveResult { Hp = baselineHp };
            try
            {
                var (ppk, pek) = P1631Knobs(stageId, ch, 8, true);
                ppk.Policy = dryPolicy;
                var probeSetup = new MatchSetup { PlayerDeck = template.PlayerDeck, EnemyDeck = template.EnemyDeck, PlayerAvatarHp = template.PlayerAvatarHp, EnemyAvatarHp = 100000, PlayerFormation = template.PlayerFormation };
                MatchRecord probe = BattleRedesignScenarioRunner.PlayOne(pool, profile, ppk, pek, seed, NewController, Dispose, probeSetup);
                if (probe == null) { res.Fallback = true; res.Reason = "probe battle did not start"; return res; }
                if (probe.PlayerDeployed + probe.EnemyDeployed == 0) { res.Fallback = true; res.Reason = "no units deployed"; return res; }
                double output = (probe.EnemyAvatarMax - probe.EnemyAvatarEnd) / (double)Math.Max(1, probe.Ticks);
                res.Output = output;
                if (output <= 0 || probe.Ticks < 3) { res.Fallback = true; res.Reason = output <= 0 ? "zero damage output" : "player wiped before clash 3"; return res; }
                int floor = floorHp > 0 ? floorHp : baselineHp, ceil = ceilHp > 0 ? ceilHp : baselineHp * 16;
                int hp0 = Math.Max(floor, Math.Min(ceil, (int)Math.Round(target * output)));
                res.Hp0 = hp0;
                var (rpk, rek) = P1631Knobs(stageId, ch, 28, false);
                rpk.Policy = dryPolicy;
                int hp = hp0;
                for (int iteration = 1; iteration <= maxCorrections; iteration++)
                {
                    var dry = new MatchSetup { PlayerDeck = template.PlayerDeck, EnemyDeck = template.EnemyDeck, PlayerAvatarHp = template.PlayerAvatarHp, EnemyAvatarHp = hp, PlayerFormation = template.PlayerFormation };
                    MatchRecord run = BattleRedesignScenarioRunner.PlayOne(pool, profile, rpk, rek, seed, NewController, Dispose, dry);
                    if (run == null) { res.Fallback = true; res.Reason = "dry battle did not start"; return res; }
                    if (!run.PlayerWon) { res.Fallback = true; res.Reason = "player lost the dry battle"; return res; }
                    if (iteration == 1) res.DryTicks = run.Ticks;
                    res.Iterations = iteration;
                    res.Factor = Math.Max(0.5, Math.Min(2.0, target / (double)Math.Max(1, run.Ticks)));
                    hp = Math.Max(floor, Math.Min(ceil, (int)Math.Round(hp * res.Factor)));
                    res.Hp = hp;
                }

                return res;
            }
            catch (Exception e)
            {
                res.Fallback = true; res.Reason = "exception: " + e.GetType().Name; res.Hp = baselineHp;
                return res;
            }
        }

        [Test]
        public void V2_P1642_ValidatesTheSpec()
        {
            List<Card> pool = LoadPool();
            var doc = new StringBuilder();
            doc.AppendLine("# P1642 - validation data for the adaptive enemy HP spec");
            doc.AppendLine();
            doc.AppendLine("Written by `V2_P1642_ValidatesTheSpec` in `Assets/Tests/Editor/BattleRedesignV2Tests.cs`. Rules as P1623/P1631: cap 28, overtime x1.5 and siege from tick 18, late overtime from tick 24, AUTO formation, shipped spells and reinforcement, real `BattleController` and `LaneBattleResolver`.");
            doc.AppendLine();

            // ---------------- A. stall diagnosis
            doc.AppendLine("## A. The stall cells (1-6 mid, 1-6 swarm, 3-1 swarm)");
            doc.AppendLine();
            doc.AppendLine("Enemy HP = 16 x the measured output of the same board (the P1623 method). 'empty board' = neither side has a living unit; 'first empty tick' = the first clash after which both boards are empty. 'ramp' = the mitigation tested here: when both boards are empty the resolver is given the overtime start tick, so the exposed-Avatar siege starts that clash instead of waiting for tick 18.");
            doc.AppendLine();
            doc.AppendLine("| stage | deck | mode | battles | stalled | avg first empty tick (stalled battles) | stalled ticks with a card in hand the player can afford | stalled ticks on clash 4 or 8 | avg ticks | win | stall |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (var (id, deckName) in new[] { ("1-6", "mid"), ("1-6", "swarm"), ("3-1", "swarm"), ("1-6", "starter") })
            {
                CampaignStageData stage = CampaignMapPresenter.GetStageForTests(id);
                int ch = SoloAIScalingSystem.ChapterOfStage(id);
                ProfileConfig profile = P1631Profile(deckName, ch);
                var empire = new PlayerEmpireData();
                empire.SetLevelsForTesting(profile.AvatarLevel, profile.CastleLevel, barracksLevel: 25);
                empire.InitializeTCGModifiers();
                var template = new MatchSetup { PlayerDeck = P1631Deck(deckName, ch), EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = empire.StartingAvatarHealth, EnemyAvatarHp = 100000, PlayerFormation = 1 };
                foreach (bool ramp in new[] { false, true })
                {
                    int n = 0, stalled = 0, wins = 0, stalledTicks = 0, affordable = 0, onWindow = 0; double ticks = 0, firstEmpty = 0; int firstEmptyN = 0;
                    foreach (int seed in BattleRedesignScenarioRunner.Seeds(60))
                    {
                        var (ppk, pek) = P1631Knobs(id, ch, 8, true);
                        MatchRecord probe = BattleRedesignScenarioRunner.PlayOne(pool, profile, ppk, pek, seed, NewController, Dispose, template);
                        if (probe == null) continue;
                        double output = Math.Max(1, (probe.EnemyAvatarMax - probe.EnemyAvatarEnd) / (double)Math.Max(1, probe.Ticks));
                        var setup = new MatchSetup { PlayerDeck = template.PlayerDeck, EnemyDeck = template.EnemyDeck, PlayerAvatarHp = template.PlayerAvatarHp, EnemyAvatarHp = (int)Math.Round(16 * output), PlayerFormation = 1 };
                        var (rpk, rek) = P1631Knobs(id, ch, 28, false);
                        rpk.EmptyBoardRamp = ramp;
                        int firstEmptyTick = 0; var prev = new Dictionary<MatchRecord, int>();
                        MatchRecord rec = BattleRedesignScenarioRunner.PlayOne(pool, profile, rpk, rek, seed, NewController, Dispose, setup, (tick, c, last, r) =>
                        {
                            int living = c.PlayerState.Lanes.Values.Sum(l => l.Cards.Count(u => u != null && u.IsAlive)) + c.EnemyState.Lanes.Values.Sum(l => l.Cards.Count(u => u != null && u.IsAlive));
                            if (living == 0 && firstEmptyTick == 0) firstEmptyTick = tick;
                            prev.TryGetValue(r, out int before); prev[r] = r.StallTicks;
                            if (r.StallTicks > before)
                            {
                                stalledTicks++;
                                if (c.PlayerState.Hand.Any(h => h.ResourceCost <= c.PlayerState.Resource)) affordable++;
                                if (tick == 4 || tick == 8) onWindow++;
                            }
                        });
                        if (rec == null) continue;
                        n++; ticks += rec.Ticks; if (rec.PlayerWon) wins++;
                        if (rec.LongestStall >= 3) { stalled++; if (firstEmptyTick > 0) { firstEmpty += firstEmptyTick; firstEmptyN++; } }
                    }

                    doc.AppendLine($"| {id} | {deckName} | {(ramp ? "ramp" : "shipped")} | {n} | {stalled} | {(firstEmptyN == 0 ? "-" : N(firstEmpty / firstEmptyN, "0.0"))} | {affordable} of {stalledTicks} | {onWindow} of {stalledTicks} | {N(ticks / Math.Max(1, n), "0.0")} | {P(wins / (double)Math.Max(1, n))} | {P(stalled / (double)Math.Max(1, n))} |");
                }
            }

            // ---------------- B. algorithm
            doc.AppendLine();
            doc.AppendLine("## B. The algorithm against the targets");
            doc.AppendLine();
            doc.AppendLine("Targets: stage 1-3 = 9; other chapter 1 = 11; chapter 2 = 15; chapter 3 = 19; the last stage of each chapter (1-12, 2-21, 3-30) is treated as a boss = 22 (the campaign data has no boss flag). Stars: 3 at target+1 ticks or fewer, 2 at target+3 or fewer, else 1 (all on a win). 'self' = the real battle is played with the same policies as the dry run (human-like player); 'other policy' = the real battle's player is the AI-gated caster instead, to test how far a differently-playing player drifts. Fallback HP = tier HP x a chapter scale (chapter 1 = 3.0, chapters 2 and 3 = 5.0); clamp floor = the tier HP (hpScale 1.0), ceiling = 30 x the tier HP. 30 seeds per cell.");
            doc.AppendLine();
            doc.AppendLine("| stage | deck | target | fallbacks | avg HP | dry run avg ticks | self: avg ticks | self: sd | self: share within +-2 of target | self: 3-star / 2-star / 1-star | self: win | self: stall | other policy: avg ticks | other policy: win | other policy: 3-star | dry-run ms per battle |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            int determinismChecks = 0, determinismFails = 0;
            var sums = new List<(string deck, double mean, double sd, double within, double win)>();
            foreach (string id in P1631Stages)
            {
                CampaignStageData stage = CampaignMapPresenter.GetStageForTests(id);
                int ch = SoloAIScalingSystem.ChapterOfStage(id);
                bool boss = id == "1-12" || id == "2-21" || id == "3-30";
                int target = boss ? 22 : id == "1-3" ? 9 : ch == 1 ? 11 : ch == 2 ? 15 : 19;
                foreach (string deckName in new[] { "starter", "mid", "strong", "owner39", "swarm" })
                {
                    ProfileConfig profile = P1631Profile(deckName, ch);
                    var empire = new PlayerEmpireData();
                    empire.SetLevelsForTesting(profile.AvatarLevel, profile.CastleLevel, barracksLevel: 25);
                    empire.InitializeTCGModifiers();
                    float today = SoloAIScalingSystem.StageHpScaleOf(id);
                    SoloAIScalingSystem.SetStageHpScaleForTests(id, 1f);
                    int tierHp = new SoloAIScalingSystem().GenerateAIOpponentForStage(empire, id).MaxAvatarHealth;
                    SoloAIScalingSystem.SetStageHpScaleForTests(id, Mathf.Approximately(today, 1f) ? (float?)null : today);
                    int baseline = (int)Math.Round(tierHp * (ch == 1 ? 3.0 : 5.0));
                    var template = new MatchSetup { PlayerDeck = P1631Deck(deckName, ch), EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = empire.StartingAvatarHealth, EnemyAvatarHp = 100000, PlayerFormation = 1 };
                    var (rpk, rek) = P1631Knobs(id, ch, 28, false);
                    var other = P1631Knobs(id, ch, 28, false); other.p.Policy = CasterPolicy.AiGated;
                    var tSelf = new List<double>(); var tOther = new List<double>(); int fb = 0, winS = 0, winO = 0, stS = 0, s3 = 0, s2 = 0, s1 = 0, s3o = 0, n = 0; double hpSum = 0, drySum = 0; int dryN = 0; long ms = 0; int msN = 0;
                    foreach (int seed in BattleRedesignScenarioRunner.Seeds(30))
                    {
                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        AdaptiveResult a = AdaptiveHp(pool, profile, id, ch, template, seed, target, baseline, tierHp, tierHp * 30);
                        sw.Stop(); ms += sw.ElapsedMilliseconds; msN++;
                        if (determinismChecks < 6)
                        {
                            AdaptiveResult b = AdaptiveHp(pool, profile, id, ch, template, seed, target, baseline, tierHp, tierHp * 30);
                            determinismChecks++; if (b.Hp != a.Hp) determinismFails++;
                        }

                        if (a.Fallback) fb++;
                        hpSum += a.Hp; if (a.DryTicks > 0) { drySum += a.DryTicks; dryN++; }
                        var setup = new MatchSetup { PlayerDeck = template.PlayerDeck, EnemyDeck = template.EnemyDeck, PlayerAvatarHp = template.PlayerAvatarHp, EnemyAvatarHp = a.Hp, PlayerFormation = 1 };
                        MatchRecord rs = BattleRedesignScenarioRunner.PlayOne(pool, profile, rpk, rek, seed, NewController, Dispose, setup);
                        MatchRecord ro = BattleRedesignScenarioRunner.PlayOne(pool, profile, other.p, other.e, seed, NewController, Dispose, setup);
                        if (rs == null || ro == null) continue;
                        n++; tSelf.Add(rs.Ticks); tOther.Add(ro.Ticks);
                        if (rs.PlayerWon) { winS++; if (rs.Ticks <= target + 1) s3++; else if (rs.Ticks <= target + 3) s2++; else s1++; }
                        if (ro.PlayerWon) { winO++; if (ro.Ticks <= target + 1) s3o++; }
                        if (rs.LongestStall >= 3) stS++;
                    }

                    double mean = tSelf.Count == 0 ? 0 : tSelf.Average();
                    double sd = tSelf.Count < 2 ? 0 : Math.Sqrt(tSelf.Sum(x => (x - mean) * (x - mean)) / (tSelf.Count - 1));
                    double within = tSelf.Count == 0 ? 0 : tSelf.Count(x => Math.Abs(x - target) <= 2) / (double)tSelf.Count;
                    sums.Add((deckName, mean, sd, within, winS / (double)Math.Max(1, n)));
                    doc.AppendLine($"| {id} | {deckName} | {target}{(boss ? " (boss)" : "")} | {fb} of {msN} | {N(hpSum / Math.Max(1, msN), "0")} | {N(dryN == 0 ? 0 : drySum / dryN, "0.0")} | {N(mean, "0.0")} | {N(sd, "0.0")} | {P(within)} | {P(s3 / (double)Math.Max(1, n))} / {P(s2 / (double)Math.Max(1, n))} / {P(s1 / (double)Math.Max(1, n))} | {P(winS / (double)Math.Max(1, n))} | {P(stS / (double)Math.Max(1, n))} | {N(tOther.Count == 0 ? 0 : tOther.Average(), "0.0")} | {P(winO / (double)Math.Max(1, n))} | {P(s3o / (double)Math.Max(1, n))} | {N(ms / (double)Math.Max(1, msN), "0")} |");
                }
            }

            doc.AppendLine();
            doc.AppendLine($"Determinism: the algorithm was run twice on the same snapshot for {determinismChecks} cells; the enemy HP differed in {determinismFails}.");
            doc.AppendLine();
            doc.AppendLine("## C. Fallback paths");
            doc.AppendLine();
            doc.AppendLine("| case | result |");
            doc.AppendLine("|---|---|");
            {
                CampaignStageData stage = CampaignMapPresenter.GetStageForTests("1-3");
                ProfileConfig profile = P1631Profile("starter", 1);
                var empty = new MatchSetup { PlayerDeck = (p, r) => new List<Card>(), EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = 200, EnemyAvatarHp = 100000, PlayerFormation = 1 };
                AdaptiveResult e1 = AdaptiveHp(pool, profile, "1-3", 1, empty, 1000, 9, 561);
                doc.AppendLine($"| empty player deck | fallback={e1.Fallback}, reason='{e1.Reason}', HP={e1.Hp} (baseline 561) |");
                var noEnemy = new MatchSetup { PlayerDeck = (p, r) => DeckOf(p, StarterDeckIds), EnemyDeck = (p, r) => new List<Card>(), PlayerAvatarHp = 200, EnemyAvatarHp = 100000, PlayerFormation = 1 };
                AdaptiveResult e2 = AdaptiveHp(pool, profile, "1-3", 1, noEnemy, 1000, 9, 561);
                doc.AppendLine($"| empty enemy deck | fallback={e2.Fallback}, reason='{e2.Reason}', HP={e2.Hp} |");
            }

            doc.AppendLine();
            WriteDoc(P1642Doc, doc.ToString());
            Debug.Log("[BattleRedesign] wrote " + DocPath(P1642Doc));
        }

        // ------------------------------------------------------------------ P1652
        private const string P1652Doc = "BATTLE_REDESIGN_P1652_2026-11-17.md";

        [Test]
        public void V2_P1652_EmptyBoardRampOnChapterOne()
        {
            List<Card> pool = LoadPool();
            const int seeds = 100;
            var doc = new StringBuilder();
            doc.AppendLine("# P1652 - the empty-board siege rule on stages 1-1 to 1-8");
            doc.AppendLine();
            doc.AppendLine("Rule under test (`ScenarioKnobs.EmptyBoardRamp`): when neither side has a living unit before a clash, the resolver is given at least the overtime start tick, so overtime x1.5 and the exposed-Avatar siege apply to that clash instead of waiting for the normal start. Everything else is the shipped ruleset: cap 12, overtime and siege from clash 7, spells cost Energy, player-only reinforcement after clashes 4 and 8, AUTO formation (`AutoFormation.Deploy`), real `SimpleAIOpponent`, BS spell limits on 1-1 to 1-3 and the mirrored Novice AI on 1-4 to 1-8, human-like player with Firestorm + Mend + War Cry. Player = Avatar 7 / Castle 3 band (HP by the live rule). Enemy HP = what `GenerateAIOpponentForStage` gives today (the shipped hpScale: 1-1 = 2.3, the others 1.0); the extra rows for 1-4 use hpScale 2.0 and 3.0 on the unscaled tier HP, where P1610 found the 54% stall. " + seeds + " seeds per cell. Stall = a run of >= 3 zero-damage clashes. 'changed' = battles whose length differs between the two modes (same seed).");
            doc.AppendLine();
            doc.AppendLine("| stage | enemy HP | deck | stall before | stall after | avg ticks before | avg ticks after | p10 / p90 after | win before | win after | battles whose length changed |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            var empire = new PlayerEmpireData();
            empire.SetLevelsForTesting(7, 3, barracksLevel: 25);
            empire.InitializeTCGModifiers();
            var profile = new ProfileConfig { Label = "A7/C3", AvatarLevel = 7, CastleLevel = 3, Tier = AIDifficultyTier.Novice };
            int[] midCounts = { 0, 3, 3, 2, 2, 0, 0, 0 };
            var cases = new List<(string id, double? scale)>();
            for (int i = 1; i <= 8; i++) cases.Add(($"1-{i}", null));
            cases.Add(("1-4", 2.0)); cases.Add(("1-4", 3.0));
            foreach (var (id, scale) in cases)
            {
                CampaignStageData stage = CampaignMapPresenter.GetStageForTests(id);
                float today = SoloAIScalingSystem.StageHpScaleOf(id);
                int hp;
                if (scale == null) hp = new SoloAIScalingSystem().GenerateAIOpponentForStage(empire, id).MaxAvatarHealth;
                else
                {
                    SoloAIScalingSystem.SetStageHpScaleForTests(id, 1f);
                    int baseHp = new SoloAIScalingSystem().GenerateAIOpponentForStage(empire, id).MaxAvatarHealth;
                    SoloAIScalingSystem.SetStageHpScaleForTests(id, Mathf.Approximately(today, 1f) ? (float?)null : today);
                    hp = (int)Math.Round(baseHp * scale.Value);
                }

                string[] ids1 = id == "1-1" ? new string[0] : id == "1-2" ? new[] { "vital_spark" } : id == "1-3" ? new[] { "cinder_lash" } : null;
                foreach (string deckName in new[] { "starter", "mid" })
                {
                    Func<List<Card>, System.Random, List<Card>> deck = deckName == "starter" ? (Func<List<Card>, System.Random, List<Card>>)((p, r) => DeckOf(p, StarterDeckIds)) : (p, r) => MixDeck(p, midCounts, r);
                    var setup = new MatchSetup { PlayerDeck = deck, EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = empire.StartingAvatarHealth, EnemyAvatarHp = hp, PlayerFormation = 1 };
                    var results = new Dictionary<bool, List<MatchRecord>>();
                    foreach (bool ramp in new[] { false, true })
                    {
                        ScenarioKnobs pk = Ch1Shipped(CasterPolicy.HumanLike, new[] { "firestorm", "mend", "war_cry" }, false);
                        ScenarioKnobs ek = ids1 != null ? Ch1Shipped(ids1.Length == 0 ? CasterPolicy.None : CasterPolicy.AiGated, ids1, true) : Ch1Shipped(CasterPolicy.AiGated, null, false);
                        pk.EmptyBoardRamp = ramp;
                        results[ramp] = Records(pool, profile, pk, ek, setup, seeds);
                    }

                    ScenarioMetrics b = ScenarioMetrics.From("b", profile.Label, results[false]);
                    ScenarioMetrics a = ScenarioMetrics.From("a", profile.Label, results[true]);
                    int changed = 0;
                    foreach (MatchRecord rb in results[false])
                    {
                        MatchRecord ra = results[true].FirstOrDefault(x => x.Seed == rb.Seed);
                        if (ra != null && ra.Ticks != rb.Ticks) changed++;
                    }

                    doc.AppendLine($"| {id}{(scale == null ? "" : $" (hpScale {scale:0.0})")} | {hp} | {deckName} | {P(b.StallRate)} | {P(a.StallRate)} | {N(b.AverageTicks, "0.0")} | {N(a.AverageTicks, "0.0")} | {N(a.P10Ticks, "0")} / {N(a.P90Ticks, "0")} | {P(b.PlayerWinRate)} | {P(a.PlayerWinRate)} | {changed} of {results[false].Count} |");
                }
            }

            doc.AppendLine();
            WriteDoc(P1652Doc, doc.ToString());
            Debug.Log("[BattleRedesign] wrote " + DocPath(P1652Doc));
        }

        // ------------------------------------------------------------------ P1662
        private const string P1662Doc = "BATTLE_REDESIGN_P1662_2026-11-17.md";

        private sealed class P1662Row { public string Stage, Deck, Dry, Real; public int Target, Ticks; public bool Win, Stall; }

        [Test]
        public void V2_P1662_HumanPolicyRobustness()
        {
            List<Card> pool = LoadPool();
            const int seeds = 30;
            var doc = new StringBuilder();
            doc.AppendLine("# P1662 - the adaptive enemy HP spec against players who do not play like the dry run");
            doc.AppendLine();
            doc.AppendLine("Spec method (single correction pass, clamp floor = tier HP, ceiling 30 x tier HP, fallback = chapter scale x tier HP) on the P1642 cells: 9 stages (1-1, 1-3, 1-6, 2-1, 2-11, 2-21, 3-1, 3-15, 3-30) x 5 decks (starter, mid, strong, owner39, swarm) x " + seeds + " seeds = 45 cells. Rules: cap 28, overtime and siege from clash 18, late overtime from 24, shipped spells and reinforcement. Targets: 1-3 = 9, other chapter 1 = 11, chapter 2 = 15, chapter 3 = 19, boss (1-12, 2-21, 3-30) = 22.");
            doc.AppendLine("**Real players** (the fight that is actually played; the same lock-in hand and enemy for every policy of one seed): **auto** = AUTO formation + best ready spell every clash (the dry-run policy in the spec); **casual** = a random valid formation (random affordable card into a random lane with room until nothing fits) + the best ready spell on a random half of the clashes; **careful** = the best of three formations (AUTO, front-first, back-first-then-front) judged by a dry measurement of damage output, + best ready spell every clash; **bad** = front-first stacked lanes (Back lane left empty with these budgets) + never casts. **Dry-run assumptions** (what the HP is calibrated against): **D-auto** = the spec; **D-casual** = the casual policy; **D-bad** = the bad policy. Reinforcement at clashes 4 and 8 is the same greedy routine for everyone. 'error' = battle clashes minus target; stars: 3 at target+1 or fewer, 2 at target+3 or fewer, on a win.");
            doc.AppendLine();

            var rows = new List<P1662Row>();
            (CasterPolicy caster, int formation) Real(string name) => name == "auto" ? (CasterPolicy.HumanLike, 1) : name == "casual" ? (CasterPolicy.HumanHalf, 3) : name == "bad" ? (CasterPolicy.None, 0) : (CasterPolicy.HumanLike, 1);
            string[] reals = { "auto", "casual", "careful", "bad" };
            string[] drys = { "D-auto", "D-casual", "D-bad" };
            foreach (string id in P1631Stages)
            {
                CampaignStageData stage = CampaignMapPresenter.GetStageForTests(id);
                int ch = SoloAIScalingSystem.ChapterOfStage(id);
                bool boss = id == "1-12" || id == "2-21" || id == "3-30";
                int target = boss ? 22 : id == "1-3" ? 9 : ch == 1 ? 11 : ch == 2 ? 15 : 19;
                foreach (string deckName in new[] { "starter", "mid", "strong", "owner39", "swarm" })
                {
                    ProfileConfig profile = P1631Profile(deckName, ch);
                    var empire = new PlayerEmpireData();
                    empire.SetLevelsForTesting(profile.AvatarLevel, profile.CastleLevel, barracksLevel: 25);
                    empire.InitializeTCGModifiers();
                    float today = SoloAIScalingSystem.StageHpScaleOf(id);
                    SoloAIScalingSystem.SetStageHpScaleForTests(id, 1f);
                    int tierHp = new SoloAIScalingSystem().GenerateAIOpponentForStage(empire, id).MaxAvatarHealth;
                    SoloAIScalingSystem.SetStageHpScaleForTests(id, Mathf.Approximately(today, 1f) ? (float?)null : today);
                    int baseline = (int)Math.Round(tierHp * (ch == 1 ? 3.0 : 5.0));
                    var (rpk0, rek) = P1631Knobs(id, ch, 28, false);
                    foreach (int seed in BattleRedesignScenarioRunner.Seeds(seeds))
                    {
                        MatchSetup Template(int formation) => new MatchSetup { PlayerDeck = P1631Deck(deckName, ch), EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = empire.StartingAvatarHealth, EnemyAvatarHp = 100000, PlayerFormation = formation };

                        // careful: best of three formations by measured output
                        int bestFormation = 1; double bestOutput = -1;
                        foreach (int f in new[] { 1, 0, 2 })
                        {
                            var (ppk, pek) = P1631Knobs(id, ch, 8, true);
                            MatchRecord pr = BattleRedesignScenarioRunner.PlayOne(pool, profile, ppk, pek, seed, NewController, Dispose, Template(f));
                            if (pr == null) continue;
                            double o = (pr.EnemyAvatarMax - pr.EnemyAvatarEnd) / (double)Math.Max(1, pr.Ticks);
                            if (o > bestOutput) { bestOutput = o; bestFormation = f; }
                        }

                        var hps = new Dictionary<string, int>();
                        foreach (string d in drys)
                        {
                            CasterPolicy dp = d == "D-auto" ? CasterPolicy.HumanLike : d == "D-casual" ? CasterPolicy.HumanHalf : CasterPolicy.None;
                            int df = d == "D-auto" ? 1 : d == "D-casual" ? 3 : 0;
                            AdaptiveResult a = AdaptiveHp(pool, profile, id, ch, Template(df), seed, target, baseline, tierHp, tierHp * 30, dp, 1);
                            hps[d] = a.Hp;
                        }

                        foreach (string d in drys)
                            foreach (string r in reals)
                            {
                                var (rc, rf) = Real(r);
                                if (r == "careful") rf = bestFormation;
                                var (rpk, rek2) = P1631Knobs(id, ch, 28, false);
                                rpk.Policy = rc;
                                var setup = Template(rf); setup.EnemyAvatarHp = hps[d];
                                MatchRecord rec = BattleRedesignScenarioRunner.PlayOne(pool, profile, rpk, rek2, seed, NewController, Dispose, setup);
                                if (rec == null) continue;
                                rows.Add(new P1662Row { Stage = id, Deck = deckName, Dry = d, Real = r, Target = target, Ticks = rec.Ticks, Win = rec.PlayerWon, Stall = rec.LongestStall >= 3 });
                            }
                    }
                }
            }

            string Fmt(IEnumerable<P1662Row> q, int a3, int a2)
            {
                var l = q.ToList(); if (l.Count == 0) return "-";
                double meanErr = l.Average(x => x.Ticks - x.Target), abs = l.Average(x => Math.Abs(x.Ticks - x.Target));
                double within = l.Count(x => Math.Abs(x.Ticks - x.Target) <= 2) / (double)l.Count;
                double s3 = l.Count(x => x.Win && x.Ticks <= x.Target + a3) / (double)l.Count, s2 = l.Count(x => x.Win && x.Ticks > x.Target + a3 && x.Ticks <= x.Target + a2) / (double)l.Count;
                return $"{l.Count} | {N(meanErr, "0.0")} | {N(abs, "0.0")} | {P(within)} | {P(s3)} | {P(s2)} | {P(l.Count(x => x.Win) / (double)l.Count)} | {P(l.Count(x => x.Stall) / (double)l.Count)}";
            }

            doc.AppendLine("## 1. Spec as written (D-auto calibration) against each real player");
            doc.AppendLine();
            doc.AppendLine("| real player | battles | mean error (clashes) | mean abs error | within +-2 of target | 3-star | 2-star | win | stall |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|");
            foreach (string r in reals) doc.AppendLine($"| {r} | {Fmt(rows.Where(x => x.Dry == "D-auto" && x.Real == r), 1, 3)} |");
            doc.AppendLine();
            doc.AppendLine("## 2. Does a weaker dry-run assumption help? (rows = dry-run assumption, columns = real player)");
            doc.AppendLine();
            doc.AppendLine("| dry-run assumes | real player | battles | mean error | mean abs error | within +-2 | 3-star | 2-star | win | stall |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            foreach (string d in drys) foreach (string r in reals) doc.AppendLine($"| {d} | {r} | {Fmt(rows.Where(x => x.Dry == d && x.Real == r), 1, 3)} |");
            doc.AppendLine();
            doc.AppendLine("## 3. Star thresholds: share of battles earning 3 stars if the 3-star line were target + k (D-auto calibration)");
            doc.AppendLine();
            doc.AppendLine("| real player | k=1 (spec) | k=2 | k=3 | k=4 | k=5 | k=6 | share of wins still over target+6 |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (string r in reals)
            {
                var l = rows.Where(x => x.Dry == "D-auto" && x.Real == r).ToList();
                var ks = new List<string>();
                for (int k = 1; k <= 6; k++) ks.Add(P(l.Count(x => x.Win && x.Ticks <= x.Target + k) / (double)l.Count));
                doc.AppendLine($"| {r} | {string.Join(" | ", ks)} | {P(l.Count(x => x.Win && x.Ticks > x.Target + 6) / (double)Math.Max(1, l.Count(x => x.Win)))} |");
            }

            doc.AppendLine();
            doc.AppendLine("## 4. By deck (D-auto calibration): mean error / 3-star");
            doc.AppendLine();
            doc.AppendLine("| deck | auto | casual | careful | bad |");
            doc.AppendLine("|---|---|---|---|---|");
            foreach (string deckName in new[] { "starter", "mid", "strong", "owner39", "swarm" })
            {
                var cols = reals.Select(r => { var l = rows.Where(x => x.Dry == "D-auto" && x.Real == r && x.Deck == deckName).ToList(); return $"{N(l.Average(x => x.Ticks - x.Target), "0.0")} / {P(l.Count(x => x.Win && x.Ticks <= x.Target + 1) / (double)l.Count)}"; });
                doc.AppendLine($"| {deckName} | {string.Join(" | ", cols)} |");
            }

            doc.AppendLine();
            doc.AppendLine("## 5. By stage group (D-auto calibration): mean error / 3-star");
            doc.AppendLine();
            doc.AppendLine("| group | auto | casual | careful | bad |");
            doc.AppendLine("|---|---|---|---|---|");
            foreach (var (name, ids) in new[] { ("chapter 1 (1-1, 1-3, 1-6)", new[] { "1-1", "1-3", "1-6" }), ("chapter 2 (2-1, 2-11, 2-21)", new[] { "2-1", "2-11", "2-21" }), ("chapter 3 (3-1, 3-15, 3-30)", new[] { "3-1", "3-15", "3-30" }) })
            {
                var cols = reals.Select(r => { var l = rows.Where(x => x.Dry == "D-auto" && x.Real == r && ids.Contains(x.Stage)).ToList(); return $"{N(l.Average(x => x.Ticks - x.Target), "0.0")} / {P(l.Count(x => x.Win && x.Ticks <= x.Target + 1) / (double)l.Count)}"; });
                doc.AppendLine($"| {name} | {string.Join(" | ", cols)} |");
            }

            doc.AppendLine();
            WriteDoc(P1662Doc, doc.ToString());
            Debug.Log("[BattleRedesign] wrote " + DocPath(P1662Doc));
        }

        // ------------------------------------------------------------------ P1776
        private static readonly string[] SkillArchetypes = { "HexSparkDamage", "ShieldDiscipline", "BattleMend", "StrategistDraw", "PerfectBackDraw", "AshRebirth" };

        private sealed class SkillCell
        {
            public string Arch, Kind, Stage, Policy; public int Level; public int Wins, N; public double Ticks; public int MaxHand; public double HandAfter; public int HandN;
            public double Win => N == 0 ? 0 : (double)Wins / N;
        }

        [Test]
        public void P1776_WritesTheCardSkillReport()
        {
            List<Card> pool = LoadPool();
            const int seeds = 20;
            var kinds = new (string name, int lo, int hi)[] { ("starter kind (R1-R3)", 1, 3), ("mid kind (R2-R4)", 2, 4), ("strong kind (R4-R5)", 4, 5) };
            var stages = new (string id, int ch, bool boss)[] { ("1-1", 1, false), ("1-6", 1, false), ("2-10", 2, false), ("3-1", 3, false), ("3-30", 3, true) };
            var cells = new List<SkillCell>();
            var offCells = new List<SkillCell>();
            var adapt = new List<(string arch, int level, int target, int ticks, bool fallback, bool won)>();
            var noX = new List<(string arch, string kind, string stage, double winNoX, double winAvg)>();
            bool? prevSkills = null;
            try
            {
                BattleRules.SetAdaptiveLength(true);
                foreach (var kind in kinds)
                    foreach (var st in stages)
                    {
                        ProfileConfig profile = P1631Profile("starter", st.ch);
                        var empire = new PlayerEmpireData();
                        empire.SetLevelsForTesting(profile.AvatarLevel, profile.CastleLevel, barracksLevel: 25);
                        empire.InitializeTCGModifiers();
                        CampaignStageData stage = CampaignMapPresenter.GetStageForTests(st.id);
                        Func<List<Card>, System.Random, List<Card>> enemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds);
                        List<Card> range = pool.Where(c => !c.Retired && c.Rarity >= kind.lo && c.Rarity <= kind.hi).ToList();

                        foreach (string arch in SkillArchetypes)
                        {
                            List<Card> archCards = range.Where(c => CardSkillCatalog.ArchetypeOf(c.Id) == arch).ToList();
                            if (archCards.Count < 3) archCards = pool.Where(c => !c.Retired && CardSkillCatalog.ArchetypeOf(c.Id) == arch).OrderBy(c => Math.Abs(c.Rarity - (kind.lo + kind.hi) / 2.0)).Take(Math.Max(3, archCards.Count)).ToList();
                            Func<List<Card>, System.Random, List<Card>> archDeck = (p, r) =>
                            {
                                var chosen = archCards.OrderBy(_ => r.Next()).Take(10).ToList();
                                chosen.AddRange(range.Where(c => !archCards.Contains(c) && !chosen.Contains(c)).OrderBy(_ => r.Next()).Take(10 - chosen.Count));
                                return chosen;
                            };
                            Func<string, int, Func<string, (int, int)>> Levels = (a, k) => id => (100, CardSkillCatalog.ArchetypeOf(id) == a ? k : 1);
                            MatchSetup Setup(Func<List<Card>, System.Random, List<Card>> deck, Func<string, (int, int)> lv, int hp, int formation, bool capture) => new MatchSetup
                            {
                                PlayerDeck = deck, EnemyDeck = enemyDeck, PlayerAvatarHp = empire.StartingAvatarHealth, EnemyAvatarHp = hp, PlayerFormation = formation,
                                PlayerCardLevels = lv, EnemySkillLevel = st.ch, CaptureSnapshot = capture, StageId = st.id, IsBoss = st.boss,
                            };
                            ScenarioKnobs[] FullKnobs()
                            {
                                var (pk, ek) = P1631Knobs(st.id, st.ch, 28, false); pk.EmptyBoardRamp = true;
                                return new[] { pk, ek };
                            }

                            // reference enemy HP from the REAL AdaptiveEnemyHp at skill 1 (flag on), mean over the seeds
                            prevSkills = true; ReleaseFlags.SetCardSkillsForTests(true);
                            var hpList = new List<int>(); var bestFormation = new Dictionary<int, int>();
                            foreach (int seed in BattleRedesignScenarioRunner.Seeds(seeds))
                            {
                                var (ppk, pek) = P1631Knobs(st.id, st.ch, 1, false);
                                MatchRecord cap = BattleRedesignScenarioRunner.PlayOne(pool, profile, ppk, pek, seed, NewController, Dispose, Setup(archDeck, Levels(arch, 1), 100000, 1, true));
                                if (cap?.Snapshot != null) hpList.Add(AdaptiveEnemyHp.Compute(cap.Snapshot).EnemyMaxHp);
                                int bf = 1; double bo = -1;
                                foreach (int f in new[] { 1, 0, 2 })
                                {
                                    var (qpk, qek) = P1631Knobs(st.id, st.ch, 8, true);
                                    MatchRecord pr = BattleRedesignScenarioRunner.PlayOne(pool, profile, qpk, qek, seed, NewController, Dispose, Setup(archDeck, Levels(arch, 1), 100000, f, false));
                                    if (pr == null) continue;
                                    double o = (pr.EnemyAvatarMax - pr.EnemyAvatarEnd) / (double)Math.Max(1, pr.Ticks);
                                    if (o > bo) { bo = o; bf = f; }
                                }

                                bestFormation[seed] = bf;
                            }

                            int hpRef = hpList.Count == 0 ? 1000 : (int)hpList.Average();

                            foreach (string policy in new[] { "AUTO", "careful" })
                            {
                                // flag off baseline
                                ReleaseFlags.SetCardSkillsForTests(false);
                                var off = new SkillCell { Arch = arch, Kind = kind.name, Stage = st.id, Policy = policy, Level = 0 };
                                foreach (int seed in BattleRedesignScenarioRunner.Seeds(seeds))
                                {
                                    ScenarioKnobs[] kk = FullKnobs();
                                    MatchRecord r = BattleRedesignScenarioRunner.PlayOne(pool, profile, kk[0], kk[1], seed, NewController, Dispose, Setup(archDeck, Levels(arch, 1), hpRef, policy == "AUTO" ? 1 : bestFormation[seed], false));
                                    if (r == null) continue;
                                    off.N++; off.Ticks += r.Ticks; if (r.PlayerWon) off.Wins++;
                                }

                                offCells.Add(off);
                                ReleaseFlags.SetCardSkillsForTests(true);
                                for (int k = 1; k <= 5; k++)
                                {
                                    var cell = new SkillCell { Arch = arch, Kind = kind.name, Stage = st.id, Policy = policy, Level = k };
                                    foreach (int seed in BattleRedesignScenarioRunner.Seeds(seeds))
                                    {
                                        ScenarioKnobs[] kk = FullKnobs();
                                        MatchRecord r = BattleRedesignScenarioRunner.PlayOne(pool, profile, kk[0], kk[1], seed, NewController, Dispose, Setup(archDeck, Levels(arch, k), hpRef, policy == "AUTO" ? 1 : bestFormation[seed], false));
                                        if (r == null) continue;
                                        cell.N++; cell.Ticks += r.Ticks; if (r.PlayerWon) cell.Wins++;
                                        cell.MaxHand = Math.Max(cell.MaxHand, r.MaxPlayerHand); cell.HandAfter += r.HandAfterFormation; cell.HandN++;
                                    }

                                    cells.Add(cell);
                                }
                            }

                            // adaptive property with skills on (real AdaptiveEnemyHp), skill 1 and 5, AUTO
                            foreach (int k in new[] { 1, 5 })
                                foreach (int seed in BattleRedesignScenarioRunner.Seeds(seeds))
                                {
                                    var (ppk, pek) = P1631Knobs(st.id, st.ch, 1, false);
                                    MatchRecord cap = BattleRedesignScenarioRunner.PlayOne(pool, profile, ppk, pek, seed, NewController, Dispose, Setup(archDeck, Levels(arch, k), 100000, 1, true));
                                    if (cap?.Snapshot == null) continue;
                                    AdaptiveEnemyHp.Result res = AdaptiveEnemyHp.Compute(cap.Snapshot);
                                    ScenarioKnobs[] kk = FullKnobs();
                                    MatchRecord r = BattleRedesignScenarioRunner.PlayOne(pool, profile, kk[0], kk[1], seed, NewController, Dispose, Setup(archDeck, Levels(arch, k), res.EnemyMaxHp, 1, false));
                                    if (r != null) adapt.Add((arch, k, cap.Snapshot.TargetTicks, r.Ticks, res.UsedFallback, r.PlayerWon));
                                }

                            // mandatory test: all cards at skill 5; a deck without the archetype vs an average deck of the same kind
                            int wNo = 0, wAvg = 0, nNo = 0, nAvg = 0;
                            Func<List<Card>, System.Random, List<Card>> noDeck = (p, r) => range.Where(c => !archCards.Contains(c)).OrderBy(_ => r.Next()).Take(10).ToList();
                            Func<List<Card>, System.Random, List<Card>> avgDeck = (p, r) => range.OrderBy(_ => r.Next()).Take(10).ToList();
                            Func<string, (int, int)> allFive = id => (100, 5);
                            foreach (int seed in BattleRedesignScenarioRunner.Seeds(seeds))
                            {
                                ScenarioKnobs[] kk = FullKnobs();
                                MatchRecord rn = BattleRedesignScenarioRunner.PlayOne(pool, profile, kk[0], kk[1], seed, NewController, Dispose, Setup(noDeck, allFive, hpRef, 1, false));
                                if (rn != null) { nNo++; if (rn.PlayerWon) wNo++; }
                                kk = FullKnobs();
                                MatchRecord ra = BattleRedesignScenarioRunner.PlayOne(pool, profile, kk[0], kk[1], seed, NewController, Dispose, Setup(avgDeck, allFive, hpRef, 1, false));
                                if (ra != null) { nAvg++; if (ra.PlayerWon) wAvg++; }
                            }

                            noX.Add((arch, kind.name, st.id, nNo == 0 ? 0 : (double)wNo / nNo, nAvg == 0 ? 0 : (double)wAvg / nAvg));
                        }
                    }
            }
            finally { ReleaseFlags.SetCardSkillsForTests(prevSkills == null ? (bool?)null : null); BattleRules.SetAdaptiveLength(false); }

            // ---------------- report
            var doc = new StringBuilder();
            doc.AppendLine("# P1776 - card skills validated in the real engine (card_skills flag ON)");
            doc.AppendLine();
            doc.AppendLine("Generated by `BattleRedesignV2Tests.P1776_WritesTheCardSkillReport` (test code only, branch `vs/battle-sim-v2` merged with integration b800f5a87). Real `BattleController`, `LaneBattleResolver`, `CardSkillCatalog` (data in `Config/card_skills.json`) and the real `AdaptiveEnemyHp.Compute` from the game code, `ReleaseFlags.SetCardSkillsForTests(true)`, `BattleRules.SetAdaptiveLength(true)` (cap 28, overtime 18, empty-board ramp via the harness). Decks of 10 cards: **the deck is built to carry as many cards of the tested archetype as the rarity kind has (up to 10)**, the rest fillers of other archetypes; on every card of the tested archetype the skill level is the tested level 1..5 (card level 100, so the card level does not cap the skill), every other card is at skill level 1. Kinds: starter = R1-R3, mid = R2-R4, strong = R4-R5. Stages 1-1, 1-6, 2-10, 3-1, 3-30 against their real enemy decks (enemy skill level = its chapter 1-3, the real `EnemySkillLevel`). Enemy HP for the win-rate cells = the mean of the real `AdaptiveEnemyHp` result over the seeds at skill level 1 (flag on) for that deck, kind and stage, held FIXED while the skill level rises, so a change in win rate or length is the skill's effect. Policies: AUTO (production AutoFormation + best ready spell) and careful (best of three formations by measured damage output + the same spells). " + seeds + " seeds per cell; pooled rows add the cells, so their sample is " + seeds + " x the number of cells.");
            doc.AppendLine();
            string P(double v) => (100.0 * v).ToString("0.0", CultureInfo.InvariantCulture) + "%";
            double Pool(Func<SkillCell, bool> f) { var q = cells.Where(f).ToList(); int n = q.Sum(x => x.N); return n == 0 ? 0 : q.Sum(x => x.Wins) / (double)n; }
            double PoolOff(Func<SkillCell, bool> f) { var q = offCells.Where(f).ToList(); int n = q.Sum(x => x.N); return n == 0 ? 0 : q.Sum(x => x.Wins) / (double)n; }
            int PoolN(Func<SkillCell, bool> f) => cells.Where(f).Sum(x => x.N);
            double Len(Func<SkillCell, bool> f) { var q = cells.Where(f).ToList(); int n = q.Sum(x => x.N); return n == 0 ? 0 : q.Sum(x => x.Ticks) / n; }
            double Ci(double p1, int n1, double p2, int n2) => 1.96 * Math.Sqrt(p1 * (1 - p1) / Math.Max(1, n1) + p2 * (1 - p2) / Math.Max(1, n2));

            doc.AppendLine("## 1. Win rate by archetype and skill level (pooled over 3 kinds, 5 stages, 2 policies)");
            doc.AppendLine();
            doc.AppendLine("| archetype | cards of it per deck (starter / mid / strong kind) | flag off | skill 1 | skill 2 | skill 3 | skill 4 | skill 5 | delta skill 5 - skill 1 (95% CI) | avg clashes skill 1 / skill 5 | pass (<= 15 points) |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            var verdictA = new Dictionary<string, bool>();
            foreach (string arch in SkillArchetypes)
            {
                var counts = kinds.Select(kd => pool.Count(c => !c.Retired && c.Rarity >= kd.lo && c.Rarity <= kd.hi && CardSkillCatalog.ArchetypeOf(c.Id) == arch)).Select(x => Math.Min(10, x)).ToArray();
                double[] w = new double[6]; for (int k = 1; k <= 5; k++) w[k] = Pool(c => c.Arch == arch && c.Level == k);
                int n1 = PoolN(c => c.Arch == arch && c.Level == 1), n5 = PoolN(c => c.Arch == arch && c.Level == 5);
                double d = w[5] - w[1], ci = Ci(w[1], n1, w[5], n5);
                bool pass = d <= 0.15; verdictA[arch] = pass;
                doc.AppendLine($"| {arch} | {counts[0]} / {counts[1]} / {counts[2]} | {P(PoolOff(c => c.Arch == arch))} | {P(w[1])} | {P(w[2])} | {P(w[3])} | {P(w[4])} | {P(w[5])} | {(100 * d):+0.0;-0.0}  points (+-{100 * ci:0.0}) | {Len(c => c.Arch == arch && c.Level == 1):0.0} / {Len(c => c.Arch == arch && c.Level == 5):0.0} | {(pass ? "PASS" : "FAIL")} |");
            }

            doc.AppendLine();
            doc.AppendLine("## 2. The same by deck kind, stage and policy (win-rate delta of skill 5 against skill 1, in points; n per side shown in the cell total)");
            doc.AppendLine();
            doc.AppendLine("| archetype | by kind: starter / mid / strong | by stage: 1-1 / 1-6 / 2-10 / 3-1 / 3-30 | by policy: AUTO / careful |");
            doc.AppendLine("|---|---|---|---|");
            foreach (string arch in SkillArchetypes)
            {
                string Dl(Func<SkillCell, bool> f) => (100 * (Pool(c => c.Arch == arch && c.Level == 5 && f(c)) - Pool(c => c.Arch == arch && c.Level == 1 && f(c)))).ToString("+0.0;-0.0", CultureInfo.InvariantCulture);
                doc.AppendLine($"| {arch} | {string.Join(" / ", kinds.Select(kd => Dl(c => c.Kind == kd.name)))} | {string.Join(" / ", stages.Select(sg => Dl(c => c.Stage == sg.id)))} | {Dl(c => c.Policy == "AUTO")} / {Dl(c => c.Policy == "careful")} |");
            }

            doc.AppendLine();
            doc.AppendLine("### Cells with the largest single-cell delta (skill 5 - skill 1)");
            doc.AppendLine();
            doc.AppendLine("| archetype | kind | stage | policy | win skill 1 | win skill 5 | delta (points) | clashes skill 1 / 5 |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|");
            var pairs = cells.Where(c => c.Level == 1).Select(c1 => (c1, c5: cells.First(c => c.Arch == c1.Arch && c.Kind == c1.Kind && c.Stage == c1.Stage && c.Policy == c1.Policy && c.Level == 5))).OrderByDescending(x => x.c5.Win - x.c1.Win).Take(10);
            foreach (var pr in pairs) doc.AppendLine($"| {pr.c1.Arch} | {pr.c1.Kind} | {pr.c1.Stage} | {pr.c1.Policy} | {P(pr.c1.Win)} | {P(pr.c5.Win)} | {100 * (pr.c5.Win - pr.c1.Win):+0.0;-0.0} | {pr.c1.Ticks / Math.Max(1, pr.c1.N):0.0} / {pr.c5.Ticks / Math.Max(1, pr.c5.N):0.0} |");

            doc.AppendLine();
            doc.AppendLine("## 3. Is any archetype mandatory? (all cards at skill 5; a deck WITHOUT the archetype against an average deck of the same kind, AUTO)");
            doc.AppendLine();
            doc.AppendLine("| archetype | win rate, deck without it | win rate, average deck | ratio | pass (>= 90%) |");
            doc.AppendLine("|---|---|---|---|---|");
            var verdictB = new Dictionary<string, bool>();
            foreach (string arch in SkillArchetypes)
            {
                var q = noX.Where(x => x.arch == arch).ToList(); double a = q.Average(x => x.winNoX), b = q.Average(x => x.winAvg);
                double ratio = b <= 0 ? 1 : a / b; bool pass = ratio >= 0.9; verdictB[arch] = pass;
                doc.AppendLine($"| {arch} | {P(a)} | {P(b)} | {ratio:0.00} | {(pass ? "PASS" : "FAIL")} |");
            }

            doc.AppendLine();
            doc.AppendLine("## 4. Hand size with the draw skills (cards in the hand after the formation is placed; battle maximum)");
            doc.AppendLine();
            doc.AppendLine("The code has no hand cap (`PlayerBattleState.DrawCard` only stops when the draw pile is empty; the deck is 10 cards, the board holds 9 units). So the question is whether a draw skill can pull more cards than the deck holds or leave the hand larger than 10.");
            doc.AppendLine();
            doc.AppendLine("| archetype | skill level | avg hand after formation | largest hand in any battle | deck size |");
            doc.AppendLine("|---|---|---|---|---|");
            foreach (string arch in new[] { "StrategistDraw", "PerfectBackDraw", "HexSparkDamage" })
                foreach (int k in new[] { 1, 3, 5 })
                {
                    var q = cells.Where(c => c.Arch == arch && c.Level == k).ToList();
                    doc.AppendLine($"| {arch} | {k} | {q.Sum(x => x.HandAfter) / Math.Max(1, q.Sum(x => x.HandN)):0.00} | {q.Max(x => x.MaxHand)} | 10 |");
                }

            doc.AppendLine();
            doc.AppendLine("## 5. Does the real adaptive HP method still land near its target with skills on?");
            doc.AppendLine();
            doc.AppendLine("Per battle: the real `AdaptiveEnemyHp.Compute` on a snapshot with the skill levels in it, then the real battle with that HP (AUTO). Targets per `AdaptiveEnemyHp.TargetTicks` (1-1 and 1-6 = 11, 2-10 = 15, 3-1 = 19, 3-30 boss = 22).");
            doc.AppendLine();
            doc.AppendLine("| archetype | skill level | battles | mean abs error (clashes) | mean signed error | within +-2 of target | fallbacks | win |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (string arch in SkillArchetypes)
                foreach (int k in new[] { 1, 5 })
                {
                    var q = adapt.Where(a => a.arch == arch && a.level == k).ToList();
                    if (q.Count == 0) continue;
                    doc.AppendLine($"| {arch} | {k} | {q.Count} | {q.Average(a => Math.Abs(a.ticks - a.target)):0.0} | {q.Average(a => a.ticks - a.target):+0.0;-0.0} | {P(q.Count(a => Math.Abs(a.ticks - a.target) <= 2) / (double)q.Count)} | {q.Count(a => a.fallback)} | {P(q.Count(a => a.won) / (double)q.Count)} |");
                }

            var ad1 = adapt.Where(a => a.level == 1).ToList(); var ad5 = adapt.Where(a => a.level == 5).ToList();
            doc.AppendLine();
            doc.AppendLine($"All archetypes pooled: skill 1 mean abs error {ad1.Average(a => Math.Abs(a.ticks - a.target)):0.0}, within +-2 {P(ad1.Count(a => Math.Abs(a.ticks - a.target) <= 2) / (double)ad1.Count)}; skill 5 mean abs error {ad5.Average(a => Math.Abs(a.ticks - a.target)):0.0}, within +-2 {P(ad5.Count(a => Math.Abs(a.ticks - a.target) <= 2) / (double)ad5.Count)}.");

            // ---- 7. mirror power test and the direct draw check
            var mirror = new List<(string arch, string kind, int level, int wins, int n, double ticks)>();
            try
            {
                ReleaseFlags.SetCardSkillsForTests(true);
                ProfileConfig mp = P1631Profile("starter", 2);
                var mEmpire = new PlayerEmpireData(); mEmpire.SetLevelsForTesting(mp.AvatarLevel, mp.CastleLevel, barracksLevel: 25); mEmpire.InitializeTCGModifiers();
                foreach (var kind in kinds)
                {
                    List<Card> range = pool.Where(c => !c.Retired && c.Rarity >= kind.lo && c.Rarity <= kind.hi).ToList();
                    foreach (string arch in SkillArchetypes)
                    {
                        List<Card> archCards = range.Where(c => CardSkillCatalog.ArchetypeOf(c.Id) == arch).ToList();
                        if (archCards.Count < 3) archCards = pool.Where(c => !c.Retired && CardSkillCatalog.ArchetypeOf(c.Id) == arch).OrderBy(c => Math.Abs(c.Rarity - (kind.lo + kind.hi) / 2.0)).Take(Math.Max(3, archCards.Count)).ToList();
                        for (int k = 1; k <= 5; k++)
                        {
                            int wins = 0, n = 0; double ticks = 0; int level = k;
                            foreach (int seed in BattleRedesignScenarioRunner.Seeds(40))
                            {
                                var setup = new MatchSetup
                                {
                                    PlayerDeck = (p, r) => { var ch = archCards.OrderBy(_ => r.Next()).Take(10).ToList(); ch.AddRange(range.Where(c => !archCards.Contains(c) && !ch.Contains(c)).OrderBy(_ => r.Next()).Take(10 - ch.Count)); return ch; },
                                    EnemyDeck = (p, r) => range.OrderBy(_ => r.Next()).Take(10).ToList(),
                                    PlayerAvatarHp = mEmpire.StartingAvatarHealth, EnemyAvatarHp = mEmpire.StartingAvatarHealth, SymmetricDeploy = true, PlayerFormation = 0,
                                    PlayerCardLevels = id => (100, CardSkillCatalog.ArchetypeOf(id) == arch ? level : 1), EnemySkillLevel = 1,
                                };
                                var (pk, ek) = P1631Knobs("2-10", 2, 28, false); pk.EmptyBoardRamp = true;
                                MatchRecord r2 = BattleRedesignScenarioRunner.PlayOne(pool, mp, pk, ek, seed, NewController, Dispose, setup);
                                if (r2 == null) continue;
                                n++; ticks += r2.Ticks; if (r2.PlayerWon) wins++;
                            }

                            mirror.Add((arch, kind.name, k, wins, n, ticks));
                        }
                    }
                }
            }
            finally { ReleaseFlags.SetCardSkillsForTests(null); }

            doc.AppendLine();
            doc.AppendLine("## 7. Mirror power test (the win-rate criterion where it can actually move)");
            doc.AppendLine();
            doc.AppendLine("Sections 1-3 hold the enemy to its adaptive length, so a player who is only a little stronger still wins 100% and the win rate cannot show a skill's power. This section is the real test of the 15-point condition: the tested deck (archetype-heavy, tested skill level on every card of that archetype, card level 100) against a RANDOM deck of the same rarity kind with every skill at level 1, equal Avatar HP, equal economy, both decks deployed by the same routine, chapter-2 band (Avatar 35 / Castle 7), 40 seeds per cell and kind. A 50% baseline means equal power.");
            doc.AppendLine();
            doc.AppendLine("| archetype | skill 1 | skill 2 | skill 3 | skill 4 | skill 5 | delta 5 - 1 (95% CI) | avg clashes skill 1 / 5 | pass (<= 15 points) |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|");
            var verdictM = new Dictionary<string, bool>();
            foreach (string arch in SkillArchetypes)
            {
                double W(int k) { var q = mirror.Where(x => x.arch == arch && x.level == k); int n = q.Sum(x => x.n); return n == 0 ? 0 : q.Sum(x => x.wins) / (double)n; }
                int NN(int k) => mirror.Where(x => x.arch == arch && x.level == k).Sum(x => x.n);
                double T(int k) { var q = mirror.Where(x => x.arch == arch && x.level == k); int n = q.Sum(x => x.n); return n == 0 ? 0 : q.Sum(x => x.ticks) / n; }
                double d = W(5) - W(1), ci = Ci(W(1), NN(1), W(5), NN(5)); bool pass = d <= 0.15; verdictM[arch] = pass;
                doc.AppendLine($"| {arch} | {P(W(1))} | {P(W(2))} | {P(W(3))} | {P(W(4))} | {P(W(5))} | {(100 * d):+0.0;-0.0} points (+-{100 * ci:0.0}) | {T(1):0.0} / {T(5):0.0} | {(pass ? "PASS" : "FAIL")} |");
            }

            doc.AppendLine();
            doc.AppendLine("Delta by kind (skill 5 - skill 1, points; starter / mid / strong kind): " + string.Join("; ", SkillArchetypes.Select(arch => arch + " " + string.Join(" / ", kinds.Select(kd => { var a1 = mirror.Where(x => x.arch == arch && x.kind == kd.name && x.level == 1); var a5 = mirror.Where(x => x.arch == arch && x.kind == kd.name && x.level == 5); double w1 = a1.Sum(x => x.wins) / (double)Math.Max(1, a1.Sum(x => x.n)), w5 = a5.Sum(x => x.wins) / (double)Math.Max(1, a5.Sum(x => x.n)); return (100 * (w5 - w1)).ToString("+0;-0"); })))));

            doc.AppendLine();
            doc.AppendLine("### Direct check of the draw hook (one skilled card of the archetype played at the formation; cards drawn)");
            doc.AppendLine();
            doc.AppendLine("| archetype | skill 1 | skill 2 | skill 3 | skill 4 | skill 5 |");
            doc.AppendLine("|---|---|---|---|---|---|");
            try
            {
                ReleaseFlags.SetCardSkillsForTests(true);
                foreach (var spec in new[] { ("StrategistDraw", CardClass.Strategist, Lane.Front), ("PerfectBackDraw", CardClass.Perfect, Lane.Back) })
                {
                    List<Card> cs = pool.Where(c => !c.Retired && c.Class == spec.Item2 && CardSkillCatalog.ArchetypeOf(c.Id) == spec.Item1).Take(10).ToList();
                    var deltas = new List<string>();
                    for (int k = 1; k <= 5; k++)
                    {
                        int level = k; BattleController c = NewController();
                        try
                        {
                            var eco = new BattleController.MatchEconomy(10, 6, 200);
                            var filler = pool.Where(x => !x.Retired).Take(20).ToList();
                            List<Card> deck = cs.Count >= 5 ? cs.Take(5).Concat(filler.Take(5)).ToList() : cs.Concat(filler.Take(10 - cs.Count)).ToList();
                            c.StartMatch(deck, filler.Take(10).ToList(), eco, eco, 1, null, null, null, 1, 1);
                            c.PlayerCardLevels = id => (100, level);
                            c.DealFormationHand(c.PlayerState);
                            c.PlayerState.Resource = 999;
                            Card played = c.PlayerState.Hand.FirstOrDefault(x => x.Class == spec.Item2 && CardSkillCatalog.ArchetypeOf(x.Id) == spec.Item1);
                            if (played == null) { deltas.Add("no such card in the opening hand"); continue; }
                            int before = c.PlayerState.Hand.Count; c.TryPlayCard(c.PlayerState, played, spec.Item3);
                            deltas.Add((c.PlayerState.Hand.Count - before + 1) + " drawn");
                        }
                        finally { Dispose(c); }
                    }

                    doc.AppendLine($"| {spec.Item1} | {string.Join(" | ", deltas)} |");
                }
            }
            finally { ReleaseFlags.SetCardSkillsForTests(null); }

            doc.AppendLine();
            doc.AppendLine("## 6. Verdicts");
            doc.AppendLine();
            doc.AppendLine("1. No archetype raises the win rate by more than 15 points from skill 1 to skill 5: " + string.Join("; ", SkillArchetypes.Select(a => a + " " + (verdictA[a] ? "PASS" : "FAIL"))));
            doc.AppendLine("1b. Mirror power test (section 7, the criterion that can move): " + string.Join("; ", SkillArchetypes.Select(a => a + " " + (verdictM[a] ? "PASS" : "FAIL"))));
            doc.AppendLine("2. No archetype mandatory (>= 90% of the average deck): " + string.Join("; ", SkillArchetypes.Select(a => a + " " + (verdictB[a] ? "PASS" : "FAIL"))));
            File.WriteAllText(Path.Combine(Application.dataPath, "..", "docs", "CARD_SKILL_SIMULATION_P1776_2026-11-18.md"), doc.ToString(), new UTF8Encoding(false));
        }

        [Test]
        public void P1776_DiagnoseSkillPlumbing()
        {
            List<Card> pool = LoadPool();
            var sb = new StringBuilder();
            ReleaseFlags.SetCardSkillsForTests(true);
            try
            {
                foreach (string arch in SkillArchetypes)
                {
                    List<Card> cs = pool.Where(c => !c.Retired && CardSkillCatalog.ArchetypeOf(c.Id) == arch).Take(10).ToList();
                    for (int k = 1; k <= 5; k++)
                    {
                        int level = k; BattleController c = NewController();
                        try
                        {
                            var eco = new BattleController.MatchEconomy(10, 6, 200);
                            var filler = pool.Where(x => !x.Retired).Take(20).ToList();
                            List<Card> deck = cs.Concat(filler).Take(10).ToList();
                            c.StartMatch(deck, filler.Take(10).ToList(), eco, eco, 1, null, null, null, 1, 1);
                            c.PlayerCardLevels = id => (100, level);
                            c.DealFormationHand(c.PlayerState);
                            c.PlayerState.Resource = 999;
                            Card played = c.PlayerState.Hand.FirstOrDefault(x => CardSkillCatalog.ArchetypeOf(x.Id) == arch);
                            if (played == null) { sb.AppendLine($"{arch} k{k}: none in hand"); continue; }
                            int before = c.PlayerState.Hand.Count; bool ok = c.TryPlayCard(c.PlayerState, played, Lane.Back);
                            BattleCardInstance u = c.PlayerState.Lanes[Lane.Back].Cards.LastOrDefault();
                            sb.AppendLine($"{arch} k{k}: card {played.Id} class {played.Class} ok={ok} unit ability={u?.Ability} magnitude={u?.AbilityMagnitude} handDelta={c.PlayerState.Hand.Count - before} lookup={CardSkillCatalog.Lookup(played.Id, 100, k, true)} catalogEnabled={CardSkillCatalog.Enabled}");
                        }
                        finally { Dispose(c); }
                    }
                }
            }
            finally { ReleaseFlags.SetCardSkillsForTests(null); }

            File.WriteAllText(Path.Combine(Application.dataPath, "..", "docs", "CARD_SKILL_DIAG_P1776.txt"), sb.ToString(), new UTF8Encoding(false));
        }

        [Test]
        public void P1776_DiagnoseBattleEffect()
        {
            List<Card> pool = LoadPool();
            var sb = new StringBuilder();
            ReleaseFlags.SetCardSkillsForTests(true);
            try
            {
                foreach (string arch in new[] { "HexSparkDamage", "BattleMend", "ShieldDiscipline" })
                    for (int k = 1; k <= 5; k += 4)
                    {
                        int level = k; BattleController c = NewController();
                        try
                        {
                            var eco = new BattleController.MatchEconomy(10, 6, 200);
                            List<Card> mine = pool.Where(x => !x.Retired && CardSkillCatalog.ArchetypeOf(x.Id) == arch).Take(10).ToList();
                            List<Card> foes = pool.Where(x => !x.Retired && CardSkillCatalog.ArchetypeOf(x.Id) != arch && x.Rarity <= 3).Take(10).ToList();
                            c.StartMatch(mine, foes, eco, eco, 1, null, null, null, 1, 1);
                            c.PlayerCardLevels = id => (100, level);
                            c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);
                            c.PlayerState.Resource = 999; c.EnemyState.Resource = 999;
                            Card a = c.PlayerState.Hand.First(); Card b = c.EnemyState.Hand.First();
                            c.TryPlayCard(c.PlayerState, a, Lane.Front); c.TryPlayCard(c.EnemyState, b, Lane.Front);
                            c.ConfirmFormation();
                            BattleCardInstance pu = c.PlayerState.Lanes[Lane.Front].Cards[0], eu = c.EnemyState.Lanes[Lane.Front].Cards[0];
                            int pBefore = pu.CurrentHealth, eBefore = eu.CurrentHealth;
                            c.ResolveTurnAndAdvance(1);
                            sb.AppendLine($"{arch} k{k}: mine {a.Id} ATK {pu.Attack} abil {pu.Ability} mag {pu.AbilityMagnitude}; foe {b.Id} ATK {eu.Attack}; my hp {pBefore}->{pu.CurrentHealth}; foe hp {eBefore}->{eu.CurrentHealth}; my used trigger {pu.HasUsedTrigger}");
                        }
                        finally { Dispose(c); }
                    }
            }
            finally { ReleaseFlags.SetCardSkillsForTests(null); }

            File.WriteAllText(Path.Combine(Application.dataPath, "..", "docs", "CARD_SKILL_DIAG2_P1776.txt"), sb.ToString(), new UTF8Encoding(false));
        }

        // ------------------------------------------------------------------ P1489
        private const string P1489Doc = "BATTLE_REDESIGN_P1489_2026-11-17.md";

        [Test]
        public void V2_P1489_WritesTheReport()
        {
            List<Card> pool = LoadPool();
            var doc = new StringBuilder();
            doc.AppendLine("# Battle redesign - P1489 (20-tick wave, ramp from 16, three chained waves)");
            doc.AppendLine();
            doc.AppendLine("Same BS33 v2 harness as the grid (variant A cooldowns, spells free, reinforcement windows every 4 ticks, warm-up = no cast before 3 completed clashes, human-like and AI policies, both sides). **Cap-20 rule**: hard resolution at tick 20 on Avatar HP fraction; ramp from tick 16 = the resolver is given `tick - 9`, so overtime x1.5 starts at tick 16, late overtime x2 at tick 19 and the exposed-Avatar siege at tick 16 (siege strength unchanged). **Cap-28 rule** (for comparison) = the P1467 rule: resolver given `tick - 11`, overtime from 18, cap 28. The ramp is the existing overtime multiplier shifted, not a new stronger ramp. 150 paired seeds per row; seconds = ticks x 2.9; 'stalled' = a run of >= 3 zero-damage ticks; 'cap hit' = both Avatars alive at the cap.");
            doc.AppendLine();

            // ---- 1
            doc.AppendLine("## 1. Cap 20 / ramp 16 against cap 28 / ramp 18");
            doc.AppendLine();
            doc.AppendLine("| Avatar HP | unit HP | rule | profile | policy | avg ticks | seconds | p90 | stalled battles | cap hit | true draw | KO |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (double av in new[] { 2.5, 3.0 })
                foreach (double hp in new[] { 1.25, 1.5 })
                    foreach (ProfileConfig profile in BattleRedesignScenarioRunner.DefaultProfiles)
                        foreach (CasterPolicy policy in new[] { CasterPolicy.AiGated, CasterPolicy.HumanLike })
                            foreach ((string rule, int shift, int cap) in new[] { ("cap 20 / ramp 16", 9, 20), ("cap 28 / ramp 18", 11, 28) })
                            {
                                ScenarioKnobs k = GridCell(profile, policy, av, hp, true, shift, cap);
                                ScenarioMetrics m = ScenarioMetrics.From(rule, profile.Label, Records(pool, profile, k, k, new MatchSetup { SymmetricDeploy = true }, GridBattles));
                                doc.AppendLine($"| x{av:0.0#} | +v2 x{hp:0.00} | {rule} | {profile.Label} | {(policy == CasterPolicy.AiGated ? "AI" : "human-like")} | {N(m.AverageTicks, "0.0")} | {N(m.AverageTicks * ClashSeconds, "0")} | {N(m.P90Ticks, "0")} | {P(m.StallRate)} | {P(m.CapRate)} | {P(m.TrueDrawRate)} | {P(m.KoRate)} |");
                            }

            doc.AppendLine();

            // ---- 2
            doc.AppendLine("## 2. Chapter 1 under the cap-20 rule");
            doc.AppendLine();
            doc.AppendLine("Player: 10 starter cards, Firestorm + Mend + War Cry, human-like, Avatar HP 320 x A; enemy = the stage deck, Avatar HP 626 x A. BS limits: 1-1 no spells; 1-2 Vital Spark only; 1-3 Cinder Lash only (lane damage 2), no enemy cast before clash 4, at most 1 cast per battle. Win = KO or higher Avatar HP at the cap. 150 paired seeds.");
            doc.AppendLine();
            doc.AppendLine("| Avatar HP | unit HP | stage | player win | clear tick avg | clear seconds | p90 ticks | cap hit | enemy casts avg |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|");
            ProfileConfig ch1 = new ProfileConfig { Label = "Avatar1/Castle1", AvatarLevel = 1, CastleLevel = 1, Tier = AIDifficultyTier.Novice };
            foreach (double av in new[] { 2.0, 2.5, 3.0 })
                foreach (double hp in new[] { 1.0, 1.5 })
                    foreach ((string stageId, string[] enemyIds) in new[] { ("1-1", new string[0]), ("1-2", new[] { "vital_spark" }), ("1-3", new[] { "cinder_lash" }) })
                    {
                        CampaignStageData stage = CampaignMapPresenter.GetStageForTests(stageId);
                        if (stage == null || stage.enemyDeckCardIds == null) continue;
                        var setup = new MatchSetup { PlayerDeck = (p, r) => DeckOf(p, StarterDeckIds), EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = 320, EnemyAvatarHp = 626 };
                        ScenarioKnobs pk = GridCell(ch1, CasterPolicy.HumanLike, av, hp, true, 9, 20);
                        pk.LoadoutIds = new[] { "firestorm", "mend", "war_cry" }; pk.SlotCount = 0; pk.MaxCastsPerBattle = int.MaxValue;
                        ScenarioKnobs ek = GridCell(ch1, enemyIds.Length == 0 ? CasterPolicy.None : CasterPolicy.AiGated, av, hp, true, 9, 20);
                        ek.LoadoutIds = enemyIds; ek.SlotCount = 0; ek.MaxCastsPerBattle = 1;
                        ScenarioMetrics m = ScenarioMetrics.From("c", ch1.Label, Records(pool, ch1, pk, ek, setup, GridBattles));
                        doc.AppendLine($"| x{av:0.0#} | +v2{(hp > 1 ? " x1.50" : "")} | {stageId} | {P(m.PlayerWinRate)} | {N(m.AverageVictoryTick, "0.0")} | {N(m.AverageVictoryTick * ClashSeconds, "0")} | {N(m.P90Ticks, "0")} | {P(m.CapRate)} | {N(m.EnemyCastsPerBattle)} |");
                    }

            doc.AppendLine();

            // ---- 3
            doc.AppendLine("## 3. Three chained waves, Avatar x3, units +v2 x1.5");
            doc.AppendLine();
            doc.AppendLine("What is chained: each wave is a fresh controller match under the cap-20 rule with the SAME two decks, a NEW shuffle (units re-dealt), all lanes empty, full unit HP, fresh Energy, fresh spell cooldowns and cast caps, and each Avatar's **current HP carried in from the previous wave** (max HP stays the original, so the cap tie-break fraction and the siege use the original max). A KO in any wave ends the chain. A wave that reaches its tick 20 cap does not decide anything; the chain continues, and after wave 3 an undecided chain is settled on carried Avatar HP fraction. NOT modelled: any per-wave story/rest/heal between waves, a deck re-pick, carrying unit damage, carrying Energy or cooldowns, a total-tick cap across waves. 100 paired seeds.");
            doc.AppendLine();
            doc.AppendLine("| profile | policy | avg total ticks | total seconds | p90 total ticks | ended in wave 1 / 2 / 3 | undecided after wave 3 | true draw | avg ticks per wave played | chains with a stalled wave |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            foreach (ProfileConfig profile in BattleRedesignScenarioRunner.DefaultProfiles)
                foreach (CasterPolicy policy in new[] { CasterPolicy.AiGated, CasterPolicy.HumanLike })
                {
                    ScenarioKnobs k = GridCell(profile, policy, 3.0, 1.5, true, 9, 20);
                    var totals = new List<int>();
                    int[] endedIn = new int[4];
                    int undecided = 0, draws = 0, wavesPlayed = 0, stalled = 0;
                    foreach (int seed in BattleRedesignScenarioRunner.Seeds(100))
                    {
                        int? pc = null, ec = null;
                        int total = 0; bool ended = false, anyStall = false; MatchRecord last = null;
                        for (int w = 0; w < 3 && !ended; w++)
                        {
                            var setup = new MatchSetup { SymmetricDeploy = true, PlayerCarryHp = pc, EnemyCarryHp = ec, ShuffleSeed = seed + 7919 * w };
                            MatchRecord rec = BattleRedesignScenarioRunner.PlayOne(pool, profile, k, k, seed, NewController, Dispose, setup);
                            if (rec == null) break;
                            last = rec; wavesPlayed++;
                            total += rec.Ticks;
                            anyStall |= rec.LongestStall >= 3;
                            pc = rec.PlayerAvatarEnd; ec = rec.EnemyAvatarEnd;
                            if (rec.End == EndKind.Ko || rec.End == EndKind.BothKo) { ended = true; endedIn[w + 1]++; if (rec.End == EndKind.BothKo) draws++; }
                        }

                        if (last == null) continue;
                        if (!ended)
                        {
                            undecided++;
                            double pf = last.PlayerAvatarMax > 0 ? (double)pc.Value / last.PlayerAvatarMax : 0, ef = last.EnemyAvatarMax > 0 ? (double)ec.Value / last.EnemyAvatarMax : 0;
                            if (Math.Abs(pf - ef) < 1e-9) draws++;
                        }

                        if (anyStall) stalled++;
                        totals.Add(total);
                    }

                    List<int> sorted = totals.OrderBy(x => x).ToList();
                    double avg = sorted.Count == 0 ? 0 : sorted.Average();
                    doc.AppendLine($"| {profile.Label} | {(policy == CasterPolicy.AiGated ? "AI" : "human-like")} | {N(avg, "0.0")} | {N(avg * ClashSeconds, "0")} | {(sorted.Count == 0 ? 0 : sorted[(int)Math.Floor((sorted.Count - 1) * 0.9)])} | {endedIn[1]} / {endedIn[2]} / {endedIn[3]} | {undecided} of {totals.Count} | {draws} of {totals.Count} | {N(wavesPlayed == 0 ? 0 : totals.Sum() / (double)wavesPlayed, "0.0")} | {stalled} of {totals.Count} |");
                }

            doc.AppendLine();
            WriteDoc(P1489Doc, doc.ToString());
            Debug.Log("[BattleRedesign] wrote " + DocPath(P1489Doc));
        }

        // ------------------------------------------------------------------ probes
        private static readonly string[] StarterDeckIds =
        {
            "warrior", "novice_knight", "goblin_caster", "cleric", "archer_elf", "fox", "bunny", "forest", "tribal_warrior", "undead_soldier",
        };

        private static List<Card> DeckOf(List<Card> pool, IEnumerable<string> ids)
        {
            var deck = new List<Card>();
            foreach (string id in ids)
            {
                Card c = pool.FirstOrDefault(x => x.Id == id);
                if (c != null) deck.Add(c);
            }

            return deck;
        }

        private void Stage1Fairness(List<Card> pool, StringBuilder doc)
        {
            doc.AppendLine("## F. Stage-1 fairness check (Chapter 1 AI spell constraints)");
            doc.AppendLine();
            doc.AppendLine("Player: the 10 starter cards, Avatar HP 320, human-like policy, Avatar 1 / Castle 1. Enemy: the stage's real `enemyDeckCardIds`, Avatar HP 626 (stage scaling not applied). Enemy AI per the BS closure: **1-1** no commander spell; **1-2** one support-only slot (Vital Spark); **1-3** one slot (Cinder Lash, lane damage 2), no cast before tick 4. Two player loadouts (3 slots below Avatar 20): without a strike (Firestorm, Mend, War Cry) and with Divine Bolt instead of War Cry. 'today' = today's rules (12 ticks, spells cost Energy) with the same constrained enemy loadouts; 'v2' = BS33 rules at 24 ticks, variant A. A win is a KO or the higher Avatar HP at the cap.");
            doc.AppendLine();
            doc.AppendLine("| stage | rules | player loadout | battles | P win | E win | true draw | KO | avg ticks | player casts avg | enemy casts avg | tick of first unit death avg |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
            ProfileConfig profile = new ProfileConfig { Label = "Avatar1/Castle1", AvatarLevel = 1, CastleLevel = 1, Tier = AIDifficultyTier.Novice };
            var stages = new[]
            {
                ("1-1", new string[0], 0),
                ("1-2", new[] { "vital_spark" }, 0),
                ("1-3", new[] { "cinder_lash" }, 3),
            };
            foreach ((string stageId, string[] enemyIds, int earliest) in stages)
            {
                CampaignStageData stage = CampaignMapPresenter.GetStageForTests(stageId);
                if (stage == null || stage.enemyDeckCardIds == null) { doc.AppendLine($"| {stageId} | stage data unavailable | | | | | | | | | | |"); continue; }
                var setup = new MatchSetup
                {
                    PlayerDeck = (p, r) => DeckOf(p, StarterDeckIds),
                    EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds),
                    PlayerAvatarHp = 320,
                    EnemyAvatarHp = 626,
                };
                foreach (bool v2 in new[] { false, true })
                {
                    foreach (string[] loadout in new[] { new[] { "firestorm", "mend", "war_cry" }, new[] { "firestorm", "mend", "divine_bolt" } })
                    {
                        ScenarioKnobs pk = v2 ? V2("p", profile, false, CasterPolicy.HumanLike, false) : Base("p", CasterPolicy.HumanLike);
                        pk.LoadoutIds = loadout; pk.SlotCount = 0; pk.MaxCastsPerBattle = int.MaxValue;
                        CasterPolicy ep = enemyIds.Length == 0 ? CasterPolicy.None : CasterPolicy.AiGated;
                        ScenarioKnobs ek = v2 ? V2("e", profile, false, ep, false) : Base("e", ep);
                        ek.LoadoutIds = enemyIds; ek.SlotCount = 0; ek.EarliestCastCompleted = earliest;
                        List<MatchRecord> r = Records(pool, profile, pk, ek, setup);
                        ScenarioMetrics m = ScenarioMetrics.From("f", profile.Label, r);
                        doc.AppendLine($"| {stageId} | {(v2 ? "v2 24t A" : "today 12t")} | {string.Join("+", loadout)} | {m.Battles} | {BattleRedesignScenarioRunner.Pct(m.PlayerWinRate)} | {BattleRedesignScenarioRunner.Pct(m.EnemyWinRate)} | {BattleRedesignScenarioRunner.Pct(m.TrueDrawRate)} | {BattleRedesignScenarioRunner.Pct(m.KoRate)} | {BattleRedesignScenarioRunner.F(m.AverageTicks)} | {BattleRedesignScenarioRunner.F(m.PlayerCastsPerBattle)} | {BattleRedesignScenarioRunner.F(m.EnemyCastsPerBattle)} | {BattleRedesignScenarioRunner.F(m.AverageClashesBeforeFirstUnitDeath)} |");
                    }
                }
            }

            doc.AppendLine();
        }

        private void ProbeA(List<Card> pool, StringBuilder doc)
        {
            doc.AppendLine("### (a) One Avatar-strike spell alone: Celestial Verdict (150, 12-tick cooldown in BS's closure table), 24-tick fight");
            doc.AppendLine();
            doc.AppendLine("Player: the 10 starter cards, Avatar HP 320 (BS33 `commanderHp`), loadout = Celestial Verdict only, human-like policy, BS33 rules (HP bonus, resistance, order, 24 ticks). Enemy: the stage's real `enemyDeckCardIds`, Avatar HP 626 (BS33 `commanderHp`; a campaign stage's own scaling is not applied). Enemy spells: none, or the Novice-tier loadout (3 slots, AI policy). AvatarStrike cap 2 per side as in BS33, and uncapped for comparison. Earliest strike: after 3 completed clashes.");
            doc.AppendLine();
            doc.AppendLine("| stage | enemy spells | strike cap | battles | P win | E win | true draw | KO | avg ticks | player strikes cast avg | victory tick (P KO wins) | enemy Avatar HP at end avg |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
            ProfileConfig profile = new ProfileConfig { Label = "Avatar1/Castle1", AvatarLevel = 1, CastleLevel = 1, Tier = AIDifficultyTier.Novice };
            foreach (string stageId in new[] { "1-1", "1-10" })
            {
                CampaignStageData stage = CampaignMapPresenter.GetStageForTests(stageId);
                if (stage == null || stage.enemyDeckCardIds == null) { doc.AppendLine($"| {stageId} | stage data unavailable in this build | | | | | | | | | | |"); continue; }
                var setup = new MatchSetup
                {
                    PlayerDeck = (p, r) => DeckOf(p, StarterDeckIds),
                    EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds),
                    PlayerAvatarHp = 320,
                    EnemyAvatarHp = 626,
                };
                foreach (bool enemySpells in new[] { false, true })
                {
                    foreach (int cap in new[] { 2, int.MaxValue })
                    {
                        ScenarioKnobs pk = V2("strike alone", profile, false, CasterPolicy.HumanLike);
                        pk.LoadoutIds = new[] { "celestial_verdict" };
                        pk.SlotCount = 0;
                        pk.AvatarStrikeCapPerSide = cap;
                        pk.MaxCastsPerBattle = int.MaxValue;
                        ScenarioKnobs ek = V2("enemy", profile, false, enemySpells ? CasterPolicy.AiGated : CasterPolicy.None);
                        if (!enemySpells) ek.LoadoutIds = new string[0];
                        List<MatchRecord> r = Records(pool, profile, pk, ek, setup);
                        ScenarioMetrics m = ScenarioMetrics.From("a", profile.Label, r);
                        doc.AppendLine($"| {stageId} | {(enemySpells ? "AI Novice loadout" : "none")} | {(cap == int.MaxValue ? "none" : cap.ToString())} | {m.Battles} | {BattleRedesignScenarioRunner.Pct(m.PlayerWinRate)} | {BattleRedesignScenarioRunner.Pct(m.EnemyWinRate)} | {BattleRedesignScenarioRunner.Pct(m.TrueDrawRate)} | {BattleRedesignScenarioRunner.Pct(m.KoRate)} | {BattleRedesignScenarioRunner.F(m.AverageTicks)} | {BattleRedesignScenarioRunner.F(r.Average(x => (double)x.PlayerStrikes))} | {BattleRedesignScenarioRunner.F(m.AverageVictoryTick)} | {BattleRedesignScenarioRunner.F(r.Average(x => (double)x.EnemyAvatarEnd), "0")} |");
                    }
                }
            }

            doc.AppendLine();
        }

        private void ProbeB(List<Card> pool, StringBuilder doc)
        {
            doc.AppendLine("### (b) Rarity-1 deck vs a spell-casting enemy: units killed by the enemy's first two casts");
            doc.AppendLine();
            doc.AppendLine("Player: 10 random rarity-1 cards (seeded), no spells. Enemy: casts with the human-like policy (best ready spell each tick, BS33 order so it can cast before the first clash) and the AI policy, Novice-tier loadout cut to 3 slots; enemy deck = random full pool, or the same R1 pool. 'Kills' = player units that were alive before the cast and dead right after it (not later clash deaths). Averages are over battles in which the enemy made at least two casts.");
            doc.AppendLine();
            doc.AppendLine("| rules | enemy policy | enemy deck | battles | battles with >=1 / >=2 enemy casts | player units on board at first cast avg | kills by cast 1 avg | kills by cast 1+2 avg | share of battles where cast 1+2 killed >=1 | cast 1+2 killed >=2 |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            List<Card> r1 = pool.Where(c => c.Rarity == 1 && !c.Retired).ToList();
            ProfileConfig profile = BattleRedesignScenarioRunner.DefaultProfiles[0];
            if (r1.Count < 4) { doc.AppendLine($"| rarity-1 pool has only {r1.Count} cards: probe not meaningful | | | | | | | | | |"); doc.AppendLine(); return; }

            foreach (bool v2 in new[] { false, true })
            {
                foreach (CasterPolicy policy in new[] { CasterPolicy.HumanLike, CasterPolicy.AiGated })
                {
                    foreach (bool enemyR1 in new[] { false, true })
                    {
                        ScenarioKnobs pk = v2 ? V2("p", profile, false, CasterPolicy.None) : Base("p", CasterPolicy.None);
                        pk.LoadoutIds = new string[0];
                        ScenarioKnobs ek = v2 ? V2("e", profile, false, policy) : Base("e", policy);
                        ek.MaxCastsPerBattle = int.MaxValue;
                        var setup = new MatchSetup
                        {
                            PlayerDeck = (p, r) => r1.OrderBy(_ => r.Next()).Take(10).ToList(),
                            EnemyDeck = enemyR1 ? (Func<List<Card>, System.Random, List<Card>>)((p, r) => r1.OrderBy(_ => r.Next()).Take(10).ToList()) : null,
                        };
                        List<MatchRecord> rec = Records(pool, profile, pk, ek, setup);
                        List<MatchRecord> two = rec.Where(x => x.Casts.Count(c => !c.Player) >= 2).ToList();
                        List<MatchRecord> one = rec.Where(x => x.Casts.Any(c => !c.Player)).ToList();
                        double firstKills = two.Count == 0 ? 0 : two.Average(x => (double)x.Casts.Where(c => !c.Player).First().UnitsKilled);
                        double bothKills = two.Count == 0 ? 0 : two.Average(x => (double)x.Casts.Where(c => !c.Player).Take(2).Sum(c => c.UnitsKilled));
                        double any = two.Count == 0 ? 0 : two.Count(x => x.Casts.Where(c => !c.Player).Take(2).Sum(c => c.UnitsKilled) >= 1) / (double)two.Count;
                        double twoPlus = two.Count == 0 ? 0 : two.Count(x => x.Casts.Where(c => !c.Player).Take(2).Sum(c => c.UnitsKilled) >= 2) / (double)two.Count;
                        doc.AppendLine($"| {(v2 ? "BS33 v2 (HP +, resistance)" : "today's HP, no resistance")} | {(policy == CasterPolicy.HumanLike ? "human-like" : "AI policy")} | {(enemyR1 ? "R1 pool" : "full pool")} | {rec.Count} | {one.Count} / {two.Count} | n/a | {BattleRedesignScenarioRunner.F(firstKills)} | {BattleRedesignScenarioRunner.F(bothKills)} | {BattleRedesignScenarioRunner.Pct(any)} | {BattleRedesignScenarioRunner.Pct(twoPlus)} |");
                    }
                }
            }

            doc.AppendLine();
        }

        // ------------------------------------------------------------------ trace formatting and docs
        private static string DescribeTick(int tick, BattleController c, TurnResolutionResult res)
        {
            string Side(PlayerBattleState s) => string.Join(" ", new[] { Lane.Front, Lane.Middle, Lane.Back }.Select(l =>
                l.ToString()[0] + ":[" + string.Join(",", s.Lanes[l].Cards.Where(u => u.IsAlive).Select(u => $"{u.Definition.Id} {u.Attack}/{u.CurrentHealth}")) + "]"));
            string lanes = res.LaneResults == null ? "" : string.Join("; ", res.LaneResults.Select(r =>
                $"{r.Lane}: P-lane cleared {r.SideACleared}, E-lane cleared {r.SideBCleared}, overflow to P {r.OverflowToA}, to E {r.OverflowToB}"));
            return $"tick {tick}: P {Side(c.PlayerState)} | E {Side(c.EnemyState)} || {lanes} || Avatar HP P {c.PlayerState.AvatarHealth} E {c.EnemyState.AvatarHealth} (damage this tick: to P {res.DamageDealtToSideA}, to E {res.DamageDealtToSideB}, siege to P {res.SiegeDamageToSideA}, to E {res.SiegeDamageToSideB})";
        }

        private static string DocPath(string file) => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", file));

        private static void WriteDoc(string file, string text)
        {
            string path = DocPath(file);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }
    }
}

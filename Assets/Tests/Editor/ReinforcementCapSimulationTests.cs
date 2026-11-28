using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.AI;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-47 analysis fixture: reinforcement cap = unlimited (production) vs 1 deployment per window.
    /// Drives the REAL BattleController (mirrored PvE AI spells on, player casts through the same side-agnostic
    /// AISpellCaster the SimMatrix uses). The cap lives ONLY in this fixture's player policy: it simply stops calling
    /// TryDeployReinforcement after one success in a window. No production seam, no game-logic change.
    /// Paired design: option A and option B replay the same seed list (decks and match RNG), so the only difference is the cap.
    /// Stages are modelled by the progression profile that drives them (avatar level / castle level -> AI tier and Resource),
    /// with random decks from the card pool - authored per-stage enemy decks are not used.
    /// Run filtered: Cr47_ReinforcementCap_UnlimitedVsOne. Writes handover/CR47_REINFORCEMENT_SIM_2026-10-12.md (raw tables).
    /// </summary>
    public class ReinforcementCapSimulationTests
    {
        private const int MatchesPerCell = 200;
        private const int SeedBase = 20261012;

        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            LaneBattleResolver.ResetRulesToDefault();
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        private enum FormationPolicy { SpendAll, HoldBack }

        private struct Stage { public string Label; public int Avatar, Castle; }

        private sealed class Cell
        {
            public string Stage; public FormationPolicy Policy; public bool Cap1;
            public int Matches, Wins, WinTicks, Knockouts, WindowTwoPlus, HeldSecond, BehindAt4, Comebacks;
            public long ResourceLeft;
            public readonly List<int> Seeds = new List<int>();
            public double WinRate => Matches == 0 ? 0 : (double)Wins / Matches;
            public double AvgWinClash => Wins == 0 ? 0 : (double)WinTicks / Wins;
            public double TwoPlusShare => Matches == 0 ? 0 : (double)WindowTwoPlus / Matches;
            public double HeldSecondShare => Matches == 0 ? 0 : (double)HeldSecond / Matches;
            public double MeanResourceLeft => Matches == 0 ? 0 : (double)ResourceLeft / Matches;
            public double KnockoutRate => Matches == 0 ? 0 : (double)Knockouts / Matches;
            public double ComebackRate => BehindAt4 == 0 ? 0 : (double)Comebacks / BehindAt4;
        }

        private static readonly Stage[] Stages =
        {
            new Stage { Label = "Ch1 early (avatar 1 / castle 1)", Avatar = 1, Castle = 1 },
            new Stage { Label = "Ch1 mid (avatar 5 / castle 3)", Avatar = 5, Castle = 3 },
            new Stage { Label = "Ch1 late (avatar 10 / castle 6)", Avatar = 10, Castle = 6 },
            new Stage { Label = "Mid campaign (avatar 25 / castle 15)", Avatar = 25, Castle = 15 },
        };

        [Test]
        public void Cr47_ReinforcementCap_UnlimitedVsOne()
        {
            var dbGo = new GameObject("Cr47CardDatabase"); _spawned.Add(dbGo);
            dbGo.AddComponent<CardDatabase>().Initialize();
            List<Card> pool = CardDatabase.Instance.AllCards.ToList();
            Assert.Greater(pool.Count, 20, "card pool failed to load");

            string head = RunGit("rev-parse --short HEAD");
            var cells = new List<Cell>();
            for (int s = 0; s < Stages.Length; s++)
                foreach (FormationPolicy policy in new[] { FormationPolicy.HoldBack, FormationPolicy.SpendAll })
                    foreach (bool cap1 in new[] { false, true })
                        cells.Add(RunCell(pool, s, policy, cap1));

            WriteReport(cells, head);

            // Relationships, not magnitudes.
            foreach (Cell c in cells) Assert.GreaterOrEqual(c.Matches, MatchesPerCell * 0.9, "too many skipped matches: " + c.Stage);
            foreach (Cell c in cells.Where(x => x.Cap1))
                Assert.AreEqual(0, c.WindowTwoPlus, "option B must never deploy 2+ cards in one window: " + c.Stage);
            foreach (Cell a in cells.Where(x => !x.Cap1))
            {
                Cell b = cells.First(x => x.Cap1 && x.Stage == a.Stage && x.Policy == a.Policy);
                Assert.GreaterOrEqual(b.MeanResourceLeft, a.MeanResourceLeft - 0.5,
                    "capping deployments should not leave LESS Resource unspent: " + a.Stage + " / " + a.Policy);
            }
        }

        private Cell RunCell(List<Card> pool, int stageIndex, FormationPolicy policy, bool cap1)
        {
            Stage stage = Stages[stageIndex];
            var cell = new Cell { Stage = stage.Label, Policy = policy, Cap1 = cap1 };
            var empire = new PlayerEmpireData();
            empire.SetLevelsForTesting(stage.Avatar, stage.Castle, barracksLevel: 25);
            empire.InitializeTCGModifiers();
            AIBattleProfile ai = new SoloAIScalingSystem().GenerateAIOpponent(empire);
            var pEco = new BattleController.MatchEconomy(empire.ResourceCap, empire.Turn1Resource, empire.StartingAvatarHealth);
            var eEco = new BattleController.MatchEconomy(empire.ResourceCap, empire.Turn1Resource, ai.MaxAvatarHealth);
            List<string> playerSpells = AIEnemySpellbookResolver.ResolveSpellbook(ai.DifficultyTier).Select(x => x.Id).ToList();
            const int reserve = 4; // HoldBack: max cards placed in formation

            for (int i = 0; i < MatchesPerCell; i++)
            {
                int seed = SeedBase + stageIndex * 100000 + i;
                UnityEngine.Random.InitState(seed);
                var go = new GameObject("Cr47Controller"); _spawned.Add(go);
                BattleController c = go.AddComponent<BattleController>();
                List<Card> pd = pool.OrderBy(_ => UnityEngine.Random.value).Take(empire.DeckSlotCount).ToList();
                List<Card> ed = pool.OrderBy(_ => UnityEngine.Random.value).Take(empire.DeckSlotCount).ToList();
                c.StartMatch(pd, ed, pEco, eEco, stage.Avatar, null, playerSpells, ai.DifficultyTier, seed);
                c.EnableMirroredEnemySpellsForPvE();
                c.DealFormationHand(c.PlayerState);
                c.DealFormationHand(c.EnemyState);
                Formation(c, policy, reserve);
                SimpleAIOpponent.TakeTurn(c, AIArchetype.Balanced);
                if (!c.ConfirmFormation()) { UnityEngine.Object.DestroyImmediate(go); continue; }

                bool? won = null;
                c.OnMatchEnded += w => won = w;
                bool anyTwoPlus = false, heldSecond = false, behindAt4 = false;
                int handledTick = -1;
                while (c.Phase == BattlePhase.Combat)
                {
                    c.AdvanceCombatTick();
                    if (c.Phase != BattlePhase.Combat) break;
                    if (AISpellCaster.TrySelectCast(c.Spellbook, c.Energy, c.TickCount, c.PlayerState, c.EnemyState,
                            out int si, out Lane tl, out RepositionTarget rt))
                        c.TryCastSpell(si, tl, out _, rt);
                    if (c.IsReinforcementWindowOpen && handledTick != c.TickCount)
                    {
                        handledTick = c.TickCount;
                        if (c.TickCount == 4)
                            behindAt4 = c.PlayerState.AvatarHealth / (float)c.PlayerState.MaxAvatarHealth
                                      < c.EnemyState.AvatarHealth / (float)c.EnemyState.MaxAvatarHealth;
                        int deployed = Reinforce(c, cap1);
                        if (deployed >= 2) anyTwoPlus = true;
                        if (cap1 && deployed >= 1 && AnyAffordableDeployable(c)) heldSecond = true;
                    }
                }

                bool win = won ?? c.EnemyState.IsDefeated;
                cell.Seeds.Add(seed);
                cell.Matches++;
                if (win) { cell.Wins++; cell.WinTicks += c.TickCount; }
                if (c.PlayerState.IsDefeated || c.EnemyState.IsDefeated) cell.Knockouts++;
                if (anyTwoPlus) cell.WindowTwoPlus++;
                if (heldSecond) cell.HeldSecond++;
                cell.ResourceLeft += c.PlayerState.Resource;
                if (behindAt4) { cell.BehindAt4++; if (win) cell.Comebacks++; }
                UnityEngine.Object.DestroyImmediate(go);
            }
            Debug.Log($"[CR47] {cell.Stage} {cell.Policy} cap1={cap1} n={cell.Matches} win={cell.WinRate:P1} avgWinClash={cell.AvgWinClash:F2}");
            return cell;
        }

        private static void Formation(BattleController c, FormationPolicy policy, int maxCards)
        {
            PlayerBattleState side = c.PlayerState;
            int placedCount = 0;
            bool placed = true;
            while (placed)
            {
                placed = false;
                foreach (Card card in side.Hand.OrderByDescending(x => x.Attack + x.Health).ToList())
                {
                    if (card.ResourceCost > side.Resource) continue;
                    if (policy == FormationPolicy.HoldBack && placedCount >= maxCards) continue;
                    foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                    {
                        if (!side.Lanes[lane].HasRoomFor(card)) continue;
                        if (c.TryPlayCard(side, card, lane)) { placed = true; placedCount++; break; }
                    }
                    if (placed) break;
                }
            }
        }

        /// <summary>Player policy at an open window: best (ATK+HP) affordable card into the emptiest lane that has room.
        /// cap1 stops after the first success (the fixture-only cap).</summary>
        private static int Reinforce(BattleController c, bool cap1)
        {
            int deployed = 0;
            bool progress = true;
            while (progress && (!cap1 || deployed < 1))
            {
                progress = false;
                foreach (Card card in c.PlayerState.Hand.OrderByDescending(x => x.Attack + x.Health).ToList())
                {
                    foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back }.OrderBy(l => c.PlayerState.Lanes[l].Cards.Count))
                    {
                        if (c.TryDeployReinforcement(card, lane)) { deployed++; progress = true; break; }
                    }
                    if (progress) break;
                }
            }
            return deployed;
        }

        private static bool AnyAffordableDeployable(BattleController c) =>
            c.PlayerState.Hand.Any(card => card.ResourceCost <= c.PlayerState.Resource
                && new[] { Lane.Front, Lane.Middle, Lane.Back }.Any(l => c.PlayerState.Lanes[l].HasRoomFor(card)));

        private static string RunGit(string args)
        {
            try
            {
                var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("git", args)
                { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetFullPath(Path.Combine(Application.dataPath, "..")) });
                string o = p.StandardOutput.ReadToEnd().Trim(); p.WaitForExit(); return o;
            }
            catch (Exception) { return "unknown"; }
        }

        private static void WriteReport(List<Cell> cells, string headBefore)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# CR-47 reinforcement cap simulation (raw output)");
            sb.AppendLine();
            sb.AppendLine($"HEAD at run: {headBefore}. Matches per cell: {MatchesPerCell}. Seeds: {SeedBase} + stageIndex*100000 + i, i = 0..{MatchesPerCell - 1} (A and B replay identical seeds).");
            sb.AppendLine("A = production (any number of deployments per window). B = fixture-only cap of 1 per window. Mirrored PvE AI spells on; player casts via AISpellCaster.");
            sb.AppendLine("Policies: HoldBack = formation deploys at most 4 cards (best ATK+HP first) and keeps the rest of the hand and Resource for reinforcement windows; SpendAll = formation spends greedily (little left to reinforce).");
            sb.AppendLine();
            sb.AppendLine("| Stage | Policy | Opt | n | Win % | Avg win clash | 2+ in window % (A) | Holds affordable 2nd % (B) | Mean Resource left | KO % | Behind@4 | Comeback % |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (Cell c in cells)
                sb.AppendLine($"| {c.Stage} | {c.Policy} | {(c.Cap1 ? "B" : "A")} | {c.Matches} | {c.WinRate:P1} | {c.AvgWinClash:F2} | {(c.Cap1 ? "-" : c.TwoPlusShare.ToString("P1"))} | {(c.Cap1 ? c.HeldSecondShare.ToString("P1") : "-")} | {c.MeanResourceLeft:F2} | {c.KnockoutRate:P1} | {c.BehindAt4} | {c.ComebackRate:P1} |");
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "handover", "CR47_REINFORCEMENT_SIM_2026-10-12.md"));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, sb.ToString());
        }
    }
}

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
    /// P2550 (CC14 carry-over): (1) sponge cap sweep x4 / x6 / x8 / x10 / x12 on REAL player formations (spender, minimum saver; ch1 also the 3-card stress), frozen band otherwise (the cap is changed on BattleV2Config.Active.SpongeCapMultiple, test code only);
    /// (2) the per-fight star signals (Avatar HP share, clashes lost, cards lost counted exactly as GameBootstrap.ShowClashEffects does) for the V2 star thresholds. Integration 060880a90, no hooks. Real controller, real dry run.
    /// </summary>
    public partial class BattleRedesignV2Tests
    {
        private sealed class R50
        {
            public string Cap, Stage, Band, Style; public int Ch, Clashes, Both, Contact, EmptySiege, Hp, TierHp, MaxEnemy, ClashesLost, CardsLost; public double HpShare; public bool Won, Draw, InWin, FinalSiege, Bound;
        }

        private static string T50(string cap, int ch) => D99("p2550_rows/" + cap + "_ch" + ch + ".tsv");

        private static (bool won, int clashes, BattleMetrics m, bool finalSiege, double hpShare, int clashesLost, int cardsLost) Live50(AdaptiveEnemyHp.Snapshot s, int enemyHp)
        {
            int? pinned = PlayerBattleState.ShuffleSeedOverride;
            var go = new GameObject("P2550Fight") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                PlayerBattleState.ShuffleSeedOverride = s.PinnedShuffleSeed;
                BattleController c = go.AddComponent<BattleController>();
                bool ended = false, won = false; c.OnMatchEnded += w => { ended = true; won = w; };
                var enemyEconomy = new BattleController.MatchEconomy(s.EnemyEconomy.ResourceCap, s.EnemyEconomy.Turn1Resource, enemyHp);
                c.StartMatch(s.PlayerDeck.ToList(), s.EnemyDeck.ToList(), s.PlayerEconomy, enemyEconomy, s.AvatarLevel, s.UnlockedStageIds, s.EquippedSpellIds, s.EnemyTier, s.MatchRngSeed, s.ShuffleSeed);
                c.EnableMirroredEnemySpellsForPvE(); c.SetTrickleSchedule(EnemyTrickle.ForStage(s.TrickleStageId));
                if (BattleController.IsUnscaledFirestormStage(s.StageId)) c.UseUnscaledEnemyFirestorm();
                c.PlayerCardLevels = s.PlayerCardLevels; c.EnemySkillLevel = s.EnemySkillLevel;
                c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);
                foreach (BattleController.Placement p in s.PlayerPlacements)
                {
                    Card card = c.PlayerState.Hand.FirstOrDefault(h => h.Id == p.CardId);
                    if (card == null || !c.TryPlayCard(c.PlayerState, card, p.Lane)) return (false, 0, null, false, 0, 0, 0);
                }
                SimpleAIOpponent.TakeTurn(c, s.Archetype);
                if (!c.ConfirmFormation()) return (false, 0, null, false, 0, 0, 0);
                int strikes = 0, lostClashes = 0, lostCards = 0;
                while (!ended && c.Phase == BattlePhase.Combat && c.TickCount < BattleRules.HardCap + 2)
                {
                    TurnResolutionResult res = c.AdvanceCombatTick();
                    if (res.LaneResults != null)
                        foreach (LaneClashResult sl in res.LaneResults)      // exactly GameBootstrap.ShowClashEffects (CR-251): the player is side A
                        {
                            int dA = sl.DefeatedCardNamesA?.Count ?? 0, dB = sl.DefeatedCardNamesB?.Count ?? 0;
                            lostCards += dA;
                            if (dA * 1000 + sl.OverflowToA > dB * 1000 + sl.OverflowToB) lostClashes++;
                        }
                    if (ended || c.Phase != BattlePhase.Combat) break;
                    AdaptiveEnemyHp.ApplyPlayerPolicy(c, ref strikes);
                }
                PlayerBattleState ps = c.PlayerState; double share = ps.MaxAvatarHealth > 0 ? Math.Max(0, ps.AvatarHealth) / (double)ps.MaxAvatarHealth : 0;
                return (won, c.TickCount, c.Metrics, c.EndedByFinalSiege, share, lostClashes, lostCards);
            }
            finally { PlayerBattleState.ShuffleSeedOverride = pinned; UnityEngine.Object.DestroyImmediate(go); }
        }

        private List<R50> Cell50(List<Card> pool, Dictionary<string, Card> byId, int ch, string id, int formationMode, int seeds, int capOverride)
        {
            var rows = new List<R50>();
            AIDifficultyTier tier = SoloAIScalingSystem.TierForChapter(ch);
            ProfileConfig profile = ch == 1 ? new ProfileConfig { Label = "A1/C1", AvatarLevel = 1, CastleLevel = 1, Tier = tier } : P1631Profile("starter", ch);
            profile.Tier = tier;
            int playerHp;
            if (ch == 1) { var np = new PlayerProfile { LoadStatus = SaveLoadStatus.NewGame }; GameBootstrap.SeedIfNewProfileForTests(np); np.ApplyDataToEmpire(); playerHp = np.Empire.StartingAvatarHealth; }
            else { var emp = new PlayerEmpireData(); emp.SetLevelsForTesting(profile.AvatarLevel, profile.CastleLevel, barracksLevel: 25); emp.InitializeTCGModifiers(); playerHp = emp.StartingAvatarHealth; }
            CampaignStageData stage = CampaignMapPresenter.GetStageForTests(id); bool boss = stage.isBoss;
            int enemyLevel = BetaStageData.EnemySkillLevelFor(id);
            string[] book = SpellLoadoutAutoEquip.AutoEquip(profile.AvatarLevel, null).Take(4).Select(sp => sp.Id).ToArray();
            var (blo, bhi) = P1829Band(ch > 1 ? ch : 1);
            List<Card> band = pool.Where(c => !c.Retired && c.Rarity >= blo && c.Rarity <= bhi).OrderBy(c => c.Id).ToList();
            Func<string, (int, int)> repLevels = P1829Levels(ch > 1 ? ch : 1, byId);
            BattleRedesignScenarioRunner.MinSaverN = ch >= 3 ? 7 : 5;
            foreach (int seed in BattleRedesignScenarioRunner.Seeds(seeds))
            {
                var template = new MatchSetup
                {
                    PlayerDeck = ch == 1 ? (Func<List<Card>, System.Random, List<Card>>)((p, r) => DeckOf(p, P2044Starter)) : (p, r) => band.OrderBy(_ => r.Next()).Take(10).ToList(),
                    EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = playerHp, PlayerFormation = formationMode, EnemySkillLevel = enemyLevel,
                    PlayerCardLevels = ch == 1 ? (Func<string, (int, int)>)(cid => (1, 5)) : cid => (repLevels(cid).Item1, 5), TrickleStageId = id, UseGameHooks = true,
                };
                Neutral99(); BattleV2Config.ApplyForMatch(id);
                if (BattleV2Config.Active == null) Assert.Fail("no band applied for " + id);
                MatchSetup cap = template.Clone(); cap.EnemyAvatarHp = 100000; cap.CaptureSnapshot = true; cap.StageId = id; cap.IsBoss = boss;
                var (cpk, cek) = P1631Knobs(id, ch, 1, false); cpk.LoadoutIds = book;
                AdaptiveEnemyHp.Snapshot snap = BattleRedesignScenarioRunner.PlayOne(pool, profile, cpk, cek, seed, NewController, Dispose, cap)?.Snapshot; if (snap == null) continue;
                BattleV2Config.ApplyForMatch(id); if (capOverride > 0) BattleV2Config.Active.SpongeCapMultiple = capOverride;      // test only: the sponge cap of the sweep
                AdaptiveEnemyHp.Result res = AdaptiveEnemyHp.Compute(snap); int hp = res.EnemyMaxHp, tierHp = res.TierHp; int capNow = BattleV2Config.Active.SpongeCapMultiple;
                BattleV2Config.ApplyForMatch(id);
                var fight = Live50(snap, hp);
                if (fight.m == null) continue;
                BattleMetrics m = fight.m; var win = AdaptiveEnemyHp.V2Window(id, boss);
                var r = new R50
                {
                    Cap = capOverride > 0 ? "cap" + capOverride : "frozen", Stage = id, Ch = ch, Band = B99(ch, boss), Style = formationMode == 5 ? "save3" : formationMode == 6 ? "minsave" : "spend", Won = fight.won, Draw = m.Result == BattleMetrics.Outcome.Draw, Clashes = fight.clashes,
                    InWin = AdaptiveEnemyHp.InWindow(fight.won, fight.clashes, win.Min, win.Max), Hp = hp, TierHp = tierHp, MaxEnemy = 0, FinalSiege = fight.finalSiege, Bound = hp >= capNow * tierHp - 1, HpShare = fight.hpShare, ClashesLost = fight.clashesLost, CardsLost = fight.cardsLost,
                };
                foreach (BattleMetrics.ClashRecord k in m.Clashes)
                {
                    bool contact = k.DamageToEnemyByLane.Sum() + k.DamageToPlayerByLane.Sum() > 0;
                    if (k.BothSidesHadUnits) r.Both++; if (contact) r.Contact++; if (k.EmptyBoardSiege) r.EmptySiege++;
                }
                rows.Add(r);
            }
            return rows;
        }

        private void Run50(int ch, int[] modes, int[] caps)
        {
            List<Card> pool = LoadPool(); var byId = pool.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
            ReleaseFlags.SetCardSkillsForTests(true); BattleRules.SetAdaptiveLength(false); BattleRules.SetV2(true); BattleRedesignScenarioRunner.SeedStride = 17;
            Application.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
            try
            {
                foreach (int capO in caps)
                {
                    var rows = new List<R50>();
                    foreach (string sid in S99(ch)) foreach (int mode in modes) rows.AddRange(Cell50(pool, byId, ch, sid, mode, 100, capO));
                    string tag = capO > 0 ? "cap" + capO : "frozen";
                    Directory.CreateDirectory(Path.GetDirectoryName(T50(tag, ch)));
                    File.WriteAllLines(T50(tag, ch), rows.Select(r => string.Join("\t", new[] { r.Cap, r.Stage, r.Band, r.Style, r.Won ? "1" : "0", r.Draw ? "1" : "0", r.InWin ? "1" : "0", r.Clashes.ToString(), r.Both.ToString(), r.Contact.ToString(), r.EmptySiege.ToString(), r.Hp.ToString(), r.TierHp.ToString(), r.FinalSiege ? "1" : "0", r.Bound ? "1" : "0", F99(r.HpShare, "0.000"), r.ClashesLost.ToString(), r.CardsLost.ToString() })), new UTF8Encoding(false));
                    Assert.Greater(rows.Count, 0);
                }
            }
            finally { Neutral99(); BattleRedesignScenarioRunner.SeedStride = 1; BattleRules.SetV2(false); ReleaseFlags.SetCardSkillsForTests(null); BattleRedesignScenarioRunner.MinSaverN = 5; }
        }

        private static readonly int[] Caps50 = { 0, 4, 6, 8, 10, 12 };
        [Test, Explicit("P2550"), Timeout(3500000)] public void P2550_Ch1() { Run50(1, new[] { 1, 5 }, Caps50); }
        [Test, Explicit("P2550"), Timeout(3500000)] public void P2550_Ch2() { Run50(2, new[] { 1, 6 }, Caps50); }
        [Test, Explicit("P2550"), Timeout(3500000)] public void P2550_Ch3() { Run50(3, new[] { 1, 6 }, Caps50); }
        [Test, Explicit("P2550"), Timeout(3500000)] public void P2550_Ch4() { Run50(4, new[] { 1, 6 }, Caps50); }

        // ---------------- report ----------------
        private static List<R50> L50(string tag, int ch)
        {
            var rows = new List<R50>(); string p = T50(tag, ch); if (!File.Exists(p)) return rows;
            foreach (string line in File.ReadAllLines(p))
            {
                string[] f = line.Split('\t');
                rows.Add(new R50 { Cap = f[0], Stage = f[1], Ch = ch, Band = f[2], Style = f[3], Won = f[4] == "1", Draw = f[5] == "1", InWin = f[6] == "1", Clashes = int.Parse(f[7]), Both = int.Parse(f[8]), Contact = int.Parse(f[9]), EmptySiege = int.Parse(f[10]), Hp = int.Parse(f[11]), TierHp = int.Parse(f[12]), FinalSiege = f[13] == "1", Bound = f[14] == "1", HpShare = double.Parse(f[15], CultureInfo.InvariantCulture), ClashesLost = int.Parse(f[16]), CardsLost = int.Parse(f[17]) });
            }
            return rows;
        }

        private static int Stars50(R50 r, double h3, int c3, int k3, double h2, int c2) => !r.Won ? 0 : (r.HpShare >= h3 && r.ClashesLost <= c3 && r.CardsLost <= k3) ? 3 : (r.HpShare >= h2 && r.ClashesLost <= c2) ? 2 : 1;
        private static int StarsOld50(R50 r) => !r.Won ? 0 : (r.HpShare >= 0.75 && r.ClashesLost <= 2 && r.CardsLost <= 2 && r.Clashes <= 10) ? 3 : (r.HpShare >= 0.5 && r.ClashesLost <= 4) ? 2 : 1;
        private static double Sh50(List<R50> g, Func<R50, bool> f) => g.Count == 0 ? double.NaN : 100.0 * g.Count(f) / g.Count;

        [Test, Explicit("P2550"), Timeout(600000)]
        public void P2550_Report()
        {
            var sb = new StringBuilder("# P2550 - sponge cap sweep on real formations and V2 star thresholds" + Environment.NewLine + Environment.NewLine);
            sb.AppendLine("Integration 060880a90 (BattleV2Config + the real frozen JSON), no hooks; the sponge cap is changed in test code on BattleV2Config.Active.SpongeCapMultiple for the dry run only. Real controller, real dry run, 100 seeds per stage and formation; spend = production AutoFormation; minsave = top 5 (ch2) / 7 (ch3, ch4); ch1 also the 3-card stress (ch1 minimum saver = standard). Frozen caps: x8 normal, x10 boss." + Environment.NewLine);
            var all = new Dictionary<string, List<R50>>();
            foreach (string tag in new[] { "frozen", "cap4", "cap6", "cap8", "cap10", "cap12" }) { var l = new List<R50>(); foreach (int ch in new[] { 1, 2, 3, 4 }) l.AddRange(L50(tag, ch)); all[tag] = l; }
            sb.AppendLine("## 1. Sponge cap sweep (per band and formation; chapter 1 includes boss 1-12 in 'ch1 boss'; chapters 2-4 are pooled per band)").AppendLine();
            sb.AppendLine("| band | formation | cap | fights | win | inside 36-40 | clashes mean | final-siege share | cap binding | draws |").AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            foreach (string band in new[] { "ch1 normal", "ch1 boss", "ch2-3 normal", "ch2-3 boss" })
                foreach (string style in new[] { "spend", "minsave", "save3" })
                    foreach (string tag in new[] { "cap4", "cap6", "cap8", "cap10", "cap12" })
                    {
                        var g = all[tag].Where(r => r.Band == band && r.Style == style).ToList(); if (g.Count == 0) continue;
                        sb.AppendLine($"| {band} | {style} | x{tag.Substring(3)}{((band.EndsWith("normal") && tag == "cap8") || (band.EndsWith("boss") && tag == "cap10") ? " (frozen)" : "")} | {g.Count} | {F99(Sh50(g, r => r.Won), "0.0")}% | {F99(Sh50(g, r => r.InWin), "0.0")}% | {F99(g.Average(r => r.Clashes))} | {F99(Sh50(g, r => r.FinalSiege), "0.0")}% | {F99(Sh50(g, r => r.Bound), "0.0")}% | {g.Count(r => r.Draw)} |");
                    }
            sb.AppendLine();
            // stars at the frozen configuration
            var fr = all["frozen"].Where(r => r.Style == "spend" || r.Style == "minsave" || r.Style == "save3").ToList();
            sb.AppendLine("## 2. Star signals at the frozen configuration (mean per formation)").AppendLine().AppendLine("| band | formation | fights | win | Avatar HP share at end (mean, median of wins) | clashes lost (mean, median) | cards lost (mean, median) | clashes (mean) |").AppendLine("|---|---|---|---|---|---|---|---|");
            double med(IEnumerable<double> v) { var a = v.OrderBy(x => x).ToList(); return a.Count == 0 ? double.NaN : a[a.Count / 2]; }
            foreach (string band in new[] { "ch1 normal", "ch1 boss", "ch2-3 normal", "ch2-3 boss" }) foreach (string style in new[] { "spend", "minsave", "save3" })
            {
                var g = fr.Where(r => r.Band == band && r.Style == style).ToList(); var w = g.Where(r => r.Won).ToList(); if (w.Count == 0) continue;
                sb.AppendLine($"| {band} | {style} | {g.Count} | {F99(Sh50(g, r => r.Won), "0.0")}% | {F99(w.Average(r => r.HpShare), "0.00")}, {F99(med(w.Select(r => r.HpShare)), "0.00")} | {F99(w.Average(r => r.ClashesLost))}, {med(w.Select(r => (double)r.ClashesLost))} | {F99(w.Average(r => r.CardsLost))}, {med(w.Select(r => (double)r.CardsLost))} | {F99(w.Average(r => r.Clashes))} |");
            }
            sb.AppendLine();
            // existing rule
            sb.AppendLine("## 3. The classic star rule applied to V2 fights (TicksTaken = clashes) - for reference").AppendLine().AppendLine("| group | 1-star | 2-star | 3-star |").AppendLine("|---|---|---|---|");
            foreach (string grp in new[] { "normal standard", "normal weak", "boss standard", "boss weak" })
            {
                bool boss = grp.StartsWith("boss"), std = grp.EndsWith("standard");
                var g = fr.Where(r => r.Band.EndsWith("boss") == boss && (std ? r.Style == "spend" : (r.Style == "minsave" || r.Style == "save3"))).ToList(); if (g.Count == 0) continue;
                sb.AppendLine($"| {grp} ({g.Count}) | {F99(Sh50(g, r => StarsOld50(r) == 1), "0.0")}% | {F99(Sh50(g, r => StarsOld50(r) == 2), "0.0")}% | {F99(Sh50(g, r => StarsOld50(r) == 3), "0.0")}% |");
            }
            sb.AppendLine();
            // threshold search per group: normal and boss
            sb.AppendLine("## 4. Proposed V2 star thresholds (search over HP share, clashes lost, cards lost; targets: standard 3-star 10-30%, weak formation 3-star < 5%, standard exactly-2-star 40-70%)").AppendLine();
            foreach (bool boss in new[] { false, true })
            {
                var std = fr.Where(r => r.Band.EndsWith("boss") == boss && r.Style == "spend").ToList(); var weak = fr.Where(r => r.Band.EndsWith("boss") == boss && (r.Style == "minsave" || (r.Style == "save3" && !boss))).ToList();
                if (boss) weak = fr.Where(r => r.Band.EndsWith("boss") && (r.Style == "minsave" || r.Style == "save3")).ToList();
                string label = boss ? "BOSS" : "NORMAL";
                if (std.Count == 0 || weak.Count == 0) { sb.AppendLine($"**{label}:** no rows.").AppendLine(); continue; }
                (double score, double h3, int c3, int k3, double s3, double w3) best3 = (double.MaxValue, 0, 0, 0, 0, 0);
                foreach (double h3 in new[] { 0.55, 0.6, 0.65, 0.7, 0.75, 0.8, 0.85, 0.9, 0.95 }) foreach (int c3 in Enumerable.Range(0, 14)) foreach (int k3 in Enumerable.Range(0, 10))
                {
                    double s3 = Sh50(std, r => r.Won && r.HpShare >= h3 && r.ClashesLost <= c3 && r.CardsLost <= k3), w3 = Sh50(weak, r => r.Won && r.HpShare >= h3 && r.ClashesLost <= c3 && r.CardsLost <= k3);
                    if (s3 < 10 || s3 > 30 || w3 >= 5) continue; double score = Math.Abs(s3 - 20) + w3; if (score < best3.score) best3 = (score, h3, c3, k3, s3, w3);
                }
                if (best3.score == double.MaxValue) { sb.AppendLine($"**{label} 3-star:** no (HP share, clashes lost, cards lost) rule hits standard 10-30% with weak < 5% on this grid.").AppendLine(); }
                else
                {
                    sb.AppendLine($"**{label} 3-star:** win, Avatar HP >= {best3.h3 * 100:0}%, clashes lost <= {best3.c3}, cards lost <= {best3.k3} -> standard {F99(best3.s3, "0.0")}%, weak formation {F99(best3.w3, "0.0")}%.");
                    (double score, double h2, int c2, double s2, double w2) best2 = (double.MaxValue, 0, 0, 0, 0);
                    foreach (double h2 in new[] { 0.2, 0.3, 0.35, 0.4, 0.45, 0.5, 0.55, 0.6, 0.65, 0.7 }) foreach (int c2 in Enumerable.Range(1, 30))
                    {
                        double s2 = Sh50(std, r => Stars50(r, best3.h3, best3.c3, best3.k3, h2, c2) == 2); if (s2 < 40 || s2 > 70) continue;
                        double w2 = Sh50(weak, r => Stars50(r, best3.h3, best3.c3, best3.k3, h2, c2) >= 2); double score = Math.Abs(s2 - 55) + 0.1 * Math.Abs(h2 - 0.5) * 100; if (score < best2.score) best2 = (score, h2, c2, s2, w2);
                    }
                    if (best2.score == double.MaxValue) sb.AppendLine($"**{label} 2-star:** no (HP share, clashes lost) rule puts exactly-2-star at 40-70% for standard play on this grid.");
                    else
                    {
                        sb.AppendLine($"**{label} 2-star:** win, Avatar HP >= {best2.h2 * 100:0}%, clashes lost <= {best2.c2} -> standard exactly-2-star {F99(best2.s2, "0.0")}%, weak formation 2-star or better {F99(best2.w2, "0.0")}%.").AppendLine();
                        sb.AppendLine($"| {label} rule | group | 1-star | 2-star | 3-star | not won |").AppendLine("|---|---|---|---|---|---|");
                        foreach (var (name, grp) in new[] { ("standard", std), ("weak (minsave / stress)", weak) })
                            sb.AppendLine($"| {label} | {name} ({grp.Count}) | {F99(Sh50(grp, r => Stars50(r, best3.h3, best3.c3, best3.k3, best2.h2, best2.c2) == 1), "0.0")}% | {F99(Sh50(grp, r => Stars50(r, best3.h3, best3.c3, best3.k3, best2.h2, best2.c2) == 2), "0.0")}% | {F99(Sh50(grp, r => Stars50(r, best3.h3, best3.c3, best3.k3, best2.h2, best2.c2) == 3), "0.0")}% | {F99(Sh50(grp, r => !r.Won), "0.0")}% |");
                        sb.AppendLine().AppendLine($"Per chapter ({label}, standard formation, 1 / 2 / 3 star):").AppendLine().AppendLine("| band | 1-star | 2-star | 3-star |").AppendLine("|---|---|---|---|");
                        foreach (string band in std.Select(r => r.Band).Distinct().OrderBy(x => x)) { var g = std.Where(r => r.Band == band).ToList(); sb.AppendLine($"| {band} ({g.Count}) | {F99(Sh50(g, r => Stars50(r, best3.h3, best3.c3, best3.k3, best2.h2, best2.c2) == 1), "0.0")}% | {F99(Sh50(g, r => Stars50(r, best3.h3, best3.c3, best3.k3, best2.h2, best2.c2) == 2), "0.0")}% | {F99(Sh50(g, r => Stars50(r, best3.h3, best3.c3, best3.k3, best2.h2, best2.c2) == 3), "0.0")}% |"); }
                        foreach (int ch in std.Select(r => r.Ch).Distinct().OrderBy(x => x)) { var g = std.Where(r => r.Ch == ch).ToList(); sb.AppendLine($"| chapter {ch} {(boss ? "boss" : "normal")} ({g.Count}) | {F99(Sh50(g, r => Stars50(r, best3.h3, best3.c3, best3.k3, best2.h2, best2.c2) == 1), "0.0")}% | {F99(Sh50(g, r => Stars50(r, best3.h3, best3.c3, best3.k3, best2.h2, best2.c2) == 2), "0.0")}% | {F99(Sh50(g, r => Stars50(r, best3.h3, best3.c3, best3.k3, best2.h2, best2.c2) == 3), "0.0")}% |"); }
                    }
                }
                sb.AppendLine();
            }
            File.WriteAllText(D99("P2550_CAP_AND_STARS_2026-11-26.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}

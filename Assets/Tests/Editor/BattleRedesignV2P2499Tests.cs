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
    /// P2499: the FROZEN cell through the REAL configuration path (BattleV2Config.ApplyForMatch(stageId) exactly as GameBootstrap calls it, the real EnemyTrickle.ForStage / BattleV2Config.TransformSchedule, the real AdaptiveEnemyHp.Compute with the data-file target and sponge cap).
    /// Integration d22885d55 WITHOUT any VS hook. The real controller plays each fight (AdvanceCombatTick); the player policy is AdaptiveEnemyHp.ApplyPlayerPolicy. Test code only.
    /// </summary>
    public partial class BattleRedesignV2Tests
    {
        private sealed class R99
        {
            public double MeanEnemy; public string Tag, Stage, Band, Style; public int Ch, Seed, Clashes, Both, Contact, BothNoContact, EmptySiege, Hp, TierHp, MaxEnemy, StartUnits; public bool Won, Draw, Cap, InWin, FinalSiege, Bound, FlagOut;
        }

        private static string F99(double v, string f = "0.0") => v.ToString(f, CultureInfo.InvariantCulture);
        private static string P99(double n, double d) => d <= 0 ? "-" : F99(100.0 * n / d, "0") + "%";
        private static string D99(string name) { string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs")); return Path.Combine(dir, name); }
        private static string T99(string tag, int ch) => D99("p2499_rows/" + tag + "_ch" + ch + ".tsv");
        // the hook-based rows of VS measured in the sibling worktree (P2488 / P2492 / P2493)
        private static string H99(string tag, int ch) => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "MoD_vs_battle_sim", "docs", "p2445_rows", tag + "_ch" + ch + ".tsv"));

        private static List<string> S99(int chapter) => chapter >= 4 ? Enumerable.Range(1, 60).Select(n => chapter + "-" + n).Where(sid => CampaignMapPresenter.GetStageForTests(sid) != null).ToList()
            : BetaStageData.Current.stages.Where(s => s != null && !string.IsNullOrEmpty(s.stageId)).Select(s => s.stageId)
                .Where(sid => { int ch = int.Parse(sid.Substring(0, sid.IndexOf('-'))); int n = int.Parse(sid.Substring(sid.IndexOf('-') + 1)); return ch == chapter && !(ch == 1 && n < 4) && CampaignMapPresenter.GetStageForTests(sid) != null; })
                .OrderBy(sid => int.Parse(sid.Substring(sid.IndexOf('-') + 1))).ToList();

        private static string B99(int ch, bool boss) => ch == 1 ? (boss ? "ch1 boss" : "ch1 normal") : (boss ? "ch2-3 boss" : "ch2-3 normal");

        private static List<(int clash, int player, int enemy)> Live99Counts = new List<(int, int, int)>();
        private static (bool ended, bool won, int clashes, BattleMetrics m, int maxEnemy, bool finalSiege) Live99(AdaptiveEnemyHp.Snapshot s, int enemyHp)
        {
            Live99Counts.Clear();
            int? pinned = PlayerBattleState.ShuffleSeedOverride;
            var go = new GameObject("P2499Fight") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                PlayerBattleState.ShuffleSeedOverride = s.PinnedShuffleSeed;
                BattleController c = go.AddComponent<BattleController>();
                bool ended = false, won = false; c.OnMatchEnded += w => { ended = true; won = w; };
                var enemyEconomy = new BattleController.MatchEconomy(s.EnemyEconomy.ResourceCap, s.EnemyEconomy.Turn1Resource, enemyHp);
                c.StartMatch(s.PlayerDeck.ToList(), s.EnemyDeck.ToList(), s.PlayerEconomy, enemyEconomy, s.AvatarLevel, s.UnlockedStageIds, s.EquippedSpellIds, s.EnemyTier, s.MatchRngSeed, s.ShuffleSeed);
                c.EnableMirroredEnemySpellsForPvE(); c.SetTrickleSchedule(EnemyTrickle.ForStage(s.TrickleStageId));      // the real schedule: BattleV2Config.TransformSchedule(shipped) when a band was applied
                if (BattleController.IsUnscaledFirestormStage(s.StageId)) c.UseUnscaledEnemyFirestorm();
                c.PlayerCardLevels = s.PlayerCardLevels; c.EnemySkillLevel = s.EnemySkillLevel;
                c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);
                foreach (BattleController.Placement p in s.PlayerPlacements)
                {
                    Card card = c.PlayerState.Hand.FirstOrDefault(h => h.Id == p.CardId);
                    if (card == null || !c.TryPlayCard(c.PlayerState, card, p.Lane)) return (false, false, 0, null, 0, false);
                }
                SimpleAIOpponent.TakeTurn(c, s.Archetype);      // the real opening-board cap (SimpleAIOpponent.StartUnitsCap) applies here
                if (!c.ConfirmFormation()) return (false, false, 0, null, 0, false);
                int strikes = 0, maxEnemy = c.EnemyState.Lanes.Values.Sum(l => l.Cards.Count(u => u != null && u.IsAlive));
                while (!ended && c.Phase == BattlePhase.Combat && c.TickCount < BattleRules.HardCap + 2)
                {
                    c.AdvanceCombatTick();
                    int en = c.EnemyState.Lanes.Values.Sum(l => l.Cards.Count(u => u != null && u.IsAlive)); maxEnemy = Math.Max(maxEnemy, en);
                    Live99Counts.Add((c.TickCount, c.PlayerState.Lanes.Values.Sum(l => l.Cards.Count(u => u != null && u.IsAlive)), en));
                    if (ended || c.Phase != BattlePhase.Combat) break;
                    AdaptiveEnemyHp.ApplyPlayerPolicy(c, ref strikes);
                }
                return (ended || c.Phase == BattlePhase.Resolved, won, c.TickCount, c.Metrics, maxEnemy, c.EndedByFinalSiege);
            }
            finally { PlayerBattleState.ShuffleSeedOverride = pinned; UnityEngine.Object.DestroyImmediate(go); }
        }

        private static void Neutral99() { BattleRules.ResetV2ProfileStatics(); BattleV2Config.Reset(); EnemyTrickle.ResetCacheForTests(); }

        private List<R99> Cell99(List<Card> pool, Dictionary<string, Card> byId, int ch, string id, int formationMode, int seeds, List<string> notes)
        {
            var rows = new List<R99>();
            AIDifficultyTier tier = SoloAIScalingSystem.TierForChapter(ch);      // the campaign book of the chapter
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
                // GameBootstrap order: SetV2 -> BattleV2Config.ApplyForMatch(stageId) -> build the enemy / dry run (the dry run and the live fight share the statics)
                Neutral99(); BattleV2Config.ApplyForMatch(id);
                if (BattleV2Config.Active == null) Assert.Fail("no band applied for " + id);
                MatchSetup cap = template.Clone(); cap.EnemyAvatarHp = 100000; cap.CaptureSnapshot = true; cap.StageId = id; cap.IsBoss = boss;
                var (cpk, cek) = P1631Knobs(id, ch, 1, false); cpk.LoadoutIds = book;
                AdaptiveEnemyHp.Snapshot snap = BattleRedesignScenarioRunner.PlayOne(pool, profile, cpk, cek, seed, NewController, Dispose, cap)?.Snapshot; if (snap == null) continue;
                BattleV2Config.ApplyForMatch(id);
                AdaptiveEnemyHp.Result res = AdaptiveEnemyHp.Compute(snap); int hp = res.EnemyMaxHp, tierHp = res.TierHp;
                BattleV2Config.ApplyForMatch(id);
                var fight = Live99(snap, hp);
                if (fight.m == null) continue;
                if (notes != null && notes.Count < 2 && formationMode == 1) notes.Add($"{id} seed {seed}: band chapter {BattleV2Config.Active.Chapter} {(BattleV2Config.Active.Boss ? "boss" : "normal")}, book {BattleV2Config.Active.Book}, enemy unit damage x{BattleV2Config.Active.EnemyUnitDamageMultiplier}, enemy unit HP x{BattleV2Config.Active.EnemyUnitHpMultiplier}, overflow x{BattleV2Config.Active.AvatarOverflowMultiplier}, opening cap {BattleV2Config.Active.StartUnits}, refill clashes [{string.Join(",", BattleV2Config.Active.RefillClashes)}], sponge cap x{BattleV2Config.Active.SpongeCapMultiple}; dry run chose enemy Avatar HP {hp} (tier HP {tierHp}); live fight {fight.clashes} clashes");
                BattleMetrics m = fight.m; var win = AdaptiveEnemyHp.V2Window(id, boss);
                var r = new R99
                {
                    Tag = "real", Stage = id, Ch = ch, Band = B99(ch, boss), Style = formationMode == 5 ? "save3" : formationMode == 6 ? "minsave" : "spend", Seed = seed, Won = fight.won, Draw = m.Result == BattleMetrics.Outcome.Draw, Cap = m.CapHit, Clashes = fight.clashes,
                    InWin = AdaptiveEnemyHp.InWindow(fight.won, fight.clashes, win.Min, win.Max), Hp = hp, TierHp = tierHp, MaxEnemy = fight.maxEnemy, FinalSiege = fight.finalSiege, StartUnits = BattleV2Config.Active.StartUnits,
                    Bound = hp >= BattleV2Config.Active.SpongeCapMultiple * tierHp - 1, FlagOut = (res.Flag ?? "").Contains(AdaptiveEnemyHp.FlagOutOfWindow),
                };
                foreach (BattleMetrics.ClashRecord k in m.Clashes)
                {
                    bool contact = k.DamageToEnemyByLane.Sum() + k.DamageToPlayerByLane.Sum() > 0;
                    if (k.BothSidesHadUnits) r.Both++; if (contact) r.Contact++; if (k.BothSidesHadUnits && !contact) r.BothNoContact++; if (k.EmptyBoardSiege) r.EmptySiege++;
                }
                r.MeanEnemy = Live99Counts.Count > 0 ? Live99Counts.Average(x => x.enemy) : 0;
                rows.Add(r);
            }
            return rows;
        }

        private void Run99(int ch, int[] modes)
        {
            List<Card> pool = LoadPool(); var byId = pool.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
            var rows = new List<R99>(); var notes = new List<string>();
            ReleaseFlags.SetCardSkillsForTests(true); BattleRules.SetAdaptiveLength(false); BattleRules.SetV2(true); BattleRedesignScenarioRunner.SeedStride = 17;
            Application.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
            try { foreach (string sid in S99(ch)) foreach (int mode in modes) rows.AddRange(Cell99(pool, byId, ch, sid, mode, 100, notes)); }
            finally { Neutral99(); BattleRedesignScenarioRunner.SeedStride = 1; BattleRules.SetV2(false); ReleaseFlags.SetCardSkillsForTests(null); BattleRedesignScenarioRunner.MinSaverN = 5; }
            Directory.CreateDirectory(Path.GetDirectoryName(T99("real", ch)));
            File.WriteAllLines(T99("real", ch), rows.Select(r => string.Join("\t", new[] { r.Tag, r.Stage, r.Band, r.Style, r.Won ? "1" : "0", r.Draw ? "1" : "0", r.Cap ? "1" : "0", r.InWin ? "1" : "0", r.Clashes.ToString(), r.Both.ToString(), r.Contact.ToString(), r.BothNoContact.ToString(), r.EmptySiege.ToString(), r.Hp.ToString(), r.TierHp.ToString(), r.FinalSiege ? "1" : "0", r.MaxEnemy.ToString(), F99(r.MeanEnemy, "0.00"), r.Bound ? "1" : "0", r.StartUnits.ToString(), r.FlagOut ? "1" : "0" })), new UTF8Encoding(false));
            File.WriteAllLines(T99("real_notes", ch), notes, new UTF8Encoding(false));
            Assert.Greater(rows.Count, 0);
        }

        [Test, Explicit("P2499"), Timeout(3000000)] public void P2499_Ch1() { Run99(1, new[] { 1, 5 }); }
        [Test, Explicit("P2499"), Timeout(3000000)] public void P2499_Ch2() { Run99(2, new[] { 1, 6 }); }
        [Test, Explicit("P2499"), Timeout(3000000)] public void P2499_Ch3() { Run99(3, new[] { 1, 6 }); }
        [Test, Explicit("P2499"), Timeout(3000000)] public void P2499_Ch4() { Run99(4, new[] { 1, 6 }); }

        // ---------------- report ----------------
        private static List<R99> L99(string path, int ch, bool real)
        {
            var rows = new List<R99>(); if (!File.Exists(path)) return rows;
            foreach (string line in File.ReadAllLines(path))
            {
                string[] f = line.Split('\t');
                var r = new R99 { Ch = ch, Stage = f[1], Band = f[2], Style = f[3], Won = f[4] == "1", Draw = f[5] == "1", Cap = f[6] == "1", InWin = f[7] == "1", Clashes = int.Parse(f[8]), Both = int.Parse(f[9]), Contact = int.Parse(f[10]), BothNoContact = int.Parse(f[11]), EmptySiege = int.Parse(f[12]) };
                if (real) { r.Hp = int.Parse(f[13]); r.TierHp = int.Parse(f[14]); r.FinalSiege = f[15] == "1"; r.MaxEnemy = int.Parse(f[16]); r.MeanEnemy = double.Parse(f[17], CultureInfo.InvariantCulture); r.Bound = f[18] == "1"; r.StartUnits = int.Parse(f[19]); }
                else { r.Hp = int.Parse(f[14]); r.TierHp = int.Parse(f[15]); r.FinalSiege = f[16] == "1"; r.MaxEnemy = int.Parse(f[18]); r.MeanEnemy = f.Length > 22 ? double.Parse(f[22], CultureInfo.InvariantCulture) : 0; r.Bound = r.Hp >= (f[2].EndsWith("boss") ? 10 : 8) * r.TierHp - 1; }
                rows.Add(r);
            }
            return rows;
        }

        private sealed class M99 { public int N; public double Win, Inside, Contact, Watch, Empty, Final, Bind, Clashes, MeanEn; public int MaxEn, Draws, Min, Max; }
        private static M99 Meas99(List<R99> g)
        {
            double cl = Math.Max(1, g.Sum(r => r.Clashes));
            return new M99 { N = g.Count, Win = 100.0 * g.Count(r => r.Won) / g.Count, Inside = 100.0 * g.Count(r => r.InWin) / g.Count, Contact = 100.0 * g.Sum(r => r.Contact) / cl, Watch = 100.0 * g.Sum(r => r.Both) / cl, Empty = 100.0 * g.Sum(r => r.EmptySiege) / cl, Final = 100.0 * g.Count(r => r.FinalSiege) / g.Count, Bind = 100.0 * g.Count(r => r.Bound) / g.Count, Clashes = g.Average(r => r.Clashes), MeanEn = g.Average(r => r.MeanEnemy), MaxEn = g.Max(r => r.MaxEnemy), Draws = g.Count(r => r.Draw), Min = g.Min(r => r.Clashes), Max = g.Max(r => r.Clashes) };
        }

        private static string Gate99(M99 m, bool boss, string style)
        {
            var f = new List<string>(); double winMin = boss ? (style == "minsave" ? 85 : 90) : (style == "minsave" ? 90 : 95);
            if (m.Win < winMin) f.Add("win " + F99(m.Win, "0.0") + "<" + winMin);
            if (m.Inside < (boss ? 70 : 60)) f.Add("window " + F99(m.Inside, "0.0") + "<" + (boss ? 70 : 60));
            if (m.Contact < (boss ? 65 : 55)) f.Add("contact " + F99(m.Contact, "0.0") + "<" + (boss ? 65 : 55));
            if (m.Watch < (boss ? 70 : 60)) f.Add("watchable " + F99(m.Watch, "0.0") + "<" + (boss ? 70 : 60));
            if (m.Empty > (boss ? 15 : 20)) f.Add("empty siege " + F99(m.Empty, "0.0") + ">" + (boss ? 15 : 20));
            if (m.Final > (boss ? 35 : 25)) f.Add("final siege " + F99(m.Final, "0.0") + ">" + (boss ? 35 : 25));
            if (m.Bind > 25) f.Add("cap binding " + F99(m.Bind, "0.0") + ">25");
            if (m.Draws > 0) f.Add("draws " + m.Draws);
            return f.Count == 0 ? "PASS" : "FAIL (" + string.Join("; ", f) + ")";
        }

        [Test, Explicit("P2499"), Timeout(600000)]
        public void P2499_Report()
        {
            var all = new List<R99>(); var missing = new List<string>(); var notes = new List<string>();
            foreach (int ch in new[] { 1, 2, 3, 4 }) { var rows = L99(T99("real", ch), ch, true); if (rows.Count == 0) missing.Add("ch" + ch); all.AddRange(rows); if (File.Exists(T99("real_notes", ch))) notes.AddRange(File.ReadAllLines(T99("real_notes", ch))); }
            // the hook cells measured earlier (P2488 / P2492 / P2493): the frozen cell per band
            var hook = new Dictionary<string, (string tag, int ch)>
            {
                ["ch1 normal"] = ("r93_b50", 1), ["ch1 boss"] = ("r88_bo35", 1), ["ch2 normal"] = ("r86_o30", 2), ["ch2 boss"] = ("r92_v23", 2), ["ch3 normal"] = ("fin_mas", 3), ["ch3 boss"] = ("fin_mas", 3), ["ch4 normal"] = ("fin_tit", 4),
            };
            var sb = new StringBuilder("# P2499 - the frozen cell through the REAL game path vs the hook measurements" + Environment.NewLine + Environment.NewLine);
            sb.AppendLine("Integration d22885d55 (BattleV2Config + the real Config/battle_v2_chapters.json), NO VS hooks. Each fight: SetV2 -> BattleV2Config.ApplyForMatch(stageId) (stage id -> chapter and band, as GameBootstrap) -> dry run (real AdaptiveEnemyHp.Compute with the file target 38 and the file sponge cap) -> live fight on the real controller with the real EnemyTrickle.ForStage schedule. Books: ch1 Novice, ch2 Veteran, ch3 Master, ch4 Titan (SoloAIScalingSystem.TierForChapter). 100 seeds per stage and formation. Formations: spend = production AutoFormation (standard); minsave = top 5 (ch2) / 7 (ch3, ch4) by Attack+Health; ch1 normal also the 3-card stress (diagnostic, not gated); ch1 minimum saver is identical to standard (N = 5), not run separately. Parts not run: " + (missing.Count == 0 ? "none" : string.Join(", ", missing)) + ". Chapter 4 boss does not exist; chapter 4 normal = stages 4-x of the campaign map." + Environment.NewLine);
            sb.AppendLine("Band wiring proof (first fights of each run):").AppendLine(); foreach (string n in notes) sb.AppendLine("- " + n); sb.AppendLine();
            sb.AppendLine("## Real game per band (gates: normal win >=95 std / >=90 minsave, window >=60, contact >=55, watchable >=60, empty siege <=20, final siege <=25, cap binding <=25; boss win >=90 / >=85, window >=70, contact >=65, watchable >=70, empty siege <=15, final siege <=35, cap binding <=25; draws 0)").AppendLine();
            sb.AppendLine("| band | formation | fights | win | inside 36-40 | clashes mean (min-max) | WATCHABLE | CONTACT | empty siege | final-siege share | cap binding | enemy alive max / mean | draws | verdict |").AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            var bandPass = new Dictionary<string, bool>();
            foreach (string key in hook.Keys)
            {
                int ch = hook[key].ch; bool boss = key.EndsWith("boss"); string b = B99(ch, boss);
                foreach (string style in new[] { "spend", "minsave", "save3" })
                {
                    var g = all.Where(r => r.Ch == ch && r.Band == b && r.Style == style).ToList(); if (g.Count == 0) continue;
                    M99 m = Meas99(g); string v = style == "save3" ? "diagnostic" : Gate99(m, boss, style);
                    if (style != "save3") bandPass[key] = (!bandPass.ContainsKey(key) || bandPass[key]) && v == "PASS";
                    sb.AppendLine($"| {key} | {style} | {m.N} | {F99(m.Win, "0.0")}% | {F99(m.Inside, "0.0")}% | {F99(m.Clashes)} ({m.Min}-{m.Max}) | {F99(m.Watch, "0.0")}% | {F99(m.Contact, "0.0")}% | {F99(m.Empty, "0.0")}% | {F99(m.Final, "0.0")}% | {F99(m.Bind, "0.0")}% | {m.MaxEn} / {F99(m.MeanEn)} | {m.Draws} | {v} |");
                }
            }
            sb.AppendLine().AppendLine("## Real game vs hook (standard formation; the hook cell = the frozen cell measured in P2488 / P2492 / P2493; difference = real minus hook, in points)").AppendLine();
            sb.AppendLine("| band | source of the hook row | win real / hook (diff) | window real / hook (diff) | contact real / hook (diff) | watchable real / hook (diff) | final siege real / hook (diff) | empty siege real / hook | cap binding real / hook | clashes mean real / hook |").AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            foreach (string key in hook.Keys)
            {
                int ch = hook[key].ch; bool boss = key.EndsWith("boss"); string b = B99(ch, boss);
                var rg = all.Where(r => r.Ch == ch && r.Band == b && r.Style == "spend").ToList(); var hg = L99(H99(hook[key].tag, ch), ch, false).Where(r => r.Band == b && r.Style == "spend").ToList();
                if (rg.Count == 0 || hg.Count == 0) { sb.AppendLine($"| {key} | {hook[key].tag} | (no {(rg.Count == 0 ? "real" : "hook")} rows) | | | | | | | |"); continue; }
                M99 r2 = Meas99(rg), h2 = Meas99(hg);
                string d(double a, double c) => F99(a, "0.0") + " / " + F99(c, "0.0") + " (" + (a - c >= 0 ? "+" : "") + F99(a - c, "0.0") + ")";
                sb.AppendLine($"| {key} | {hook[key].tag} ({hg.Count} fights) | {d(r2.Win, h2.Win)} | {d(r2.Inside, h2.Inside)} | {d(r2.Contact, h2.Contact)} | {d(r2.Watch, h2.Watch)} | {d(r2.Final, h2.Final)} | {F99(r2.Empty, "0.0")} / {F99(h2.Empty, "0.0")} | {F99(r2.Bind, "0.0")} / {F99(h2.Bind, "0.0")} | {F99(r2.Clashes)} / {F99(h2.Clashes)} |");
            }
            bool allPass = hook.Keys.All(k => bandPass.ContainsKey(k) && bandPass[k]);
            sb.AppendLine().AppendLine(allPass ? "**EVERY campaign band passes in the real game.**" : "**NOT every campaign band passes in the real game:** " + string.Join(", ", hook.Keys.Where(k => !bandPass.ContainsKey(k) || !bandPass[k])) + " fail(s) or were not run.");
            File.WriteAllText(D99("P2499_REAL_GAME_VERIFICATION_2026-11-25.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.AI;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// P2618: two proofs through a REAL BattleController match (Battle V2 rules, the stage's real band via BattleV2Config.ApplyForMatch, the real adaptive enemy HP, the real enemy trickle, AdvanceCombatTick only).
    /// (1) every skills V2 archetype is DELIVERED in a match with card_skills on: a trigger is a unit whose per-battle budget (SkillV2Budget.Used) rose during one AdvanceCombatTick; the effect is read from the HP / Resource / Energy changes around it.
    /// (2) a chapter-1 normal stage and a chapter-1 boss stage played start to finish with the star rule; OnMatchCompleted must fire exactly once with the MatchResult that matches the controller. Test code only: no balance number changes.
    /// </summary>
    public class BattleSkillsAndFullBattleP2618Tests
    {
        protected static readonly string[] StarterDeck = { "warrior", "novice_knight", "goblin_caster", "cleric", "archer_elf", "fox", "bunny", "forest", "tribal_warrior", "undead_soldier" };
        protected GameObject _db; protected readonly List<GameObject> _spawned = new List<GameObject>();
        private static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [SetUp]
        public void SetUp()
        {
            BattleRulesTestIsolation.Reset();
            var snap = ReleaseFlags.Defaults(true); snap.card_skills = true; snap.battle_v2 = true; snap.adaptive_enemy_hp = true;
            ReleaseFlags.SetSnapshotForTests(snap); ReleaseFlags.SetBattleV2ForTests(true); BattleRules.SetV2(true); CardSkillsV2.ResetForTests(); BattleV2Config.ResetCacheForTests(); BattleV2Config.Reset();
            _db = new GameObject("P2618Db"); _db.AddComponent<CardDatabase>().Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear(); if (_db != null) UnityEngine.Object.DestroyImmediate(_db);
            ReleaseFlags.SetSnapshotForTests(null); ReleaseFlags.SetBattleV2ForTests(null); CardSkillsV2.ResetForTests(); BattleRulesTestIsolation.Reset();
            PlayerBattleState.ClearShuffleSeedForTests();
        }

        // ------------------------------------------------------------------ one real match

        public sealed class Trigger { public int Seed, Tick; public string Stage, Side, Card, Archetype, Effect; public int PerActivation, Used, Activations; }
        public sealed class Match
        {
            public string Stage; public int Seed, Chapter; public bool Boss; public bool Started;
            public int Clashes, ClashesLost, CardsLost, EnemyCardsLost, Stars, CompletedFired, EndedFired; public MatchResult Result; public bool Victory, PlayerDefeated, EnemyDefeated;
            public int PlayerHp, PlayerMax, EnemyHp, EnemyMax; public string Reason; public List<string> Log = new List<string>(); public List<Trigger> Triggers = new List<Trigger>();
            public int AfterEndTicks, AfterEndCompleted; public int PlayerDeployed, EnemyDeployed;
            public string AdaptivePath = "", AdaptiveReason = "", EnemyDeployedIds = "", PlayerDeployedIds = ""; public int AdaptiveHp0, AdaptiveProbe; public float AdaptiveFactor; public bool AdaptiveFallback;
        }

        private static Card Find(string id) => CardDatabase.Instance.GetCard(id);

        private static int Place(BattleController c, List<string> wishOrder, Func<Card, Lane[]> lanePrefs)
        {
            int placed = 0;
            foreach (string id in wishOrder)
            {
                Card card = c.PlayerState.Hand.FirstOrDefault(h => h.Id == id); if (card == null) continue;
                foreach (Lane lane in lanePrefs(card)) if (c.TryPlayCard(c.PlayerState, card, lane)) { placed++; break; }
            }
            foreach (Card card in c.PlayerState.Hand.ToList())      // whatever is still affordable, any lane
                foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back }) if (c.TryPlayCard(c.PlayerState, card, lane)) { placed++; break; }
            return placed;
        }

        /// <summary>Plays one match start to finish. deckIds: the 10 player cards; wish: the cards placed first at the formation; levels: (card level, skill level) of the player's cards (null = not supplied).</summary>
        protected Match PlayMatch(string stageId, int seed, IList<string> deckIds, IList<string> wish, Func<Card, Lane[]> lanePrefs, Func<string, (int, int)> levels, bool watchSkills, int avatar = 3, int castle = 3, int barracks = 25)
        {
            var m = new Match { Stage = stageId, Seed = seed };
            CampaignStageData stage = CampaignMapPresenter.GetStageForTests(stageId); Assert.IsNotNull(stage, "stage " + stageId);
            m.Boss = stage.isBoss; m.Chapter = int.Parse(stageId.Substring(0, stageId.IndexOf('-')));
            BattleRules.SetV2(true); BattleV2Config.ApplyForMatch(stageId);
            var empire = new PlayerEmpireData(); empire.SetLevelsForTesting(avatar, castle, barracksLevel: barracks); empire.InitializeTCGModifiers();
            var pe = new BattleController.MatchEconomy(empire.ResourceCap, empire.Turn1Resource, empire.StartingAvatarHealth); var ee = new BattleController.MatchEconomy(empire.ResourceCap, empire.Turn1Resource, empire.StartingAvatarHealth);
            List<Card> player = deckIds.Select(Find).ToList(), enemy = stage.enemyDeckCardIds.Select(Find).ToList();
            var go = new GameObject("P2618Fight") { hideFlags = HideFlags.HideAndDontSave }; _spawned.Add(go);
            BattleController c = go.AddComponent<BattleController>();
            c.OnMatchCompleted += r => { m.CompletedFired++; m.Result = r; }; c.OnMatchEnded += _ => m.EndedFired++;
            c.StartMatch(player, enemy, pe, ee, avatar, null, null, AIDifficultyTier.Novice, seed, seed);
            c.EnableMirroredEnemySpellsForPvE(); c.SetTrickleSchedule(EnemyTrickle.ForStage(stageId));
            c.PlayerCardLevels = levels == null ? null : new Func<string, (int cardLevel, int skillLevel)>(id => { var t = levels(id); return (t.Item1, t.Item2); });
            c.EnemySkillLevel = BetaStageData.EnemySkillLevelFor(stageId);
            c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);
            m.PlayerDeployed = Place(c, wish.ToList(), lanePrefs);
            SimpleAIOpponent.TakeTurn(c, AIArchetype.Balanced);
            var snap = AdaptiveEnemyHp.Capture(c, stageId, stage.isBoss, player, enemy, pe, ee, avatar, null, null, AIDifficultyTier.Novice, AIArchetype.Balanced);
            AdaptiveEnemyHp.Result res = AdaptiveEnemyHp.Compute(snap); c.EnemyState.SetStartingAvatarHealth(res.EnemyMaxHp);
            m.AdaptivePath = res.Path; m.AdaptiveReason = res.Reason; m.AdaptiveHp0 = res.Hp0; m.AdaptiveProbe = res.ProbeClashes; m.AdaptiveFactor = res.Factor; m.AdaptiveFallback = res.UsedFallback;
            m.EnemyDeployedIds = string.Join(",", c.EnemyState.Lanes.Values.SelectMany(l => l.Cards).Select(u => u.Definition.Id).OrderBy(x => x)); m.PlayerDeployedIds = string.Join(",", c.PlayerState.Lanes.Values.SelectMany(l => l.Cards).Select(u => u.Definition.Id).OrderBy(x => x));
            Assert.IsTrue(c.ConfirmFormation(), "formation accepted (" + stageId + " seed " + seed + ")"); m.Started = true;
            m.EnemyDeployed = c.EnemyState.Lanes.Values.Sum(l => l.Cards.Count);
            m.PlayerMax = c.PlayerState.MaxAvatarHealth; m.EnemyMax = c.EnemyState.MaxAvatarHealth;
            m.Log.Add($"stage {stageId} seed {seed} boss={m.Boss}: player Avatar {m.PlayerMax}, enemy Avatar {m.EnemyMax} (adaptive path {res.Path}), deployed player {m.PlayerDeployed} / enemy {m.EnemyDeployed}");

            var used = new Dictionary<BattleCardInstance, int>(); var side = new Dictionary<BattleCardInstance, string>(); int strikes = 0;
            void Note()
            {
                foreach (var (name, st) in new[] { ("player", c.PlayerState), ("enemy", c.EnemyState) })
                    foreach (LaneState lane in st.Lanes.Values) foreach (BattleCardInstance u in lane.Cards) if (u != null && !side.ContainsKey(u)) { side[u] = name; used[u] = u.SkillsV2 ? u.SkillV2Budget.Used : 0; }
            }
            Note();
            while (c.Phase == BattlePhase.Combat)
            {
                Note();
                var hpBefore = side.Keys.ToDictionary(u => u, u => u.CurrentHealth); var maxBefore = side.Keys.ToDictionary(u => u, u => u.MaxHealth);
                int pRes = c.PlayerState.Resource, eRes = c.EnemyState.Resource, pEn = c.Energy, ePerf = c.EnemyState.PerfectResourceGranted, pPerf = c.PlayerState.PerfectResourceGranted;
                TurnResolutionResult r = c.AdvanceCombatTick();
                int tick = c.TickCount;
                if (r.LaneResults != null)
                    foreach (LaneClashResult sl in r.LaneResults)
                    {
                        int dA = sl.DefeatedCardNamesA?.Count ?? 0, dB = sl.DefeatedCardNamesB?.Count ?? 0; m.CardsLost += dA; m.EnemyCardsLost += dB;
                        if (dA * 1000 + sl.OverflowToA > dB * 1000 + sl.OverflowToB) m.ClashesLost++;
                    }
                m.Log.Add($"clash {tick}: " + string.Join(" ", (r.LaneResults ?? new List<LaneClashResult>()).Select(l => $"{l.Lane}[lostA {l.DefeatedCardNamesA?.Count ?? 0} lostB {l.DefeatedCardNamesB?.Count ?? 0} ovA {l.OverflowToA} ovB {l.OverflowToB}]")) + $" | Avatars player {c.PlayerState.AvatarHealth} enemy {c.EnemyState.AvatarHealth}");
                if (watchSkills)
                {
                    Note();
                    foreach (BattleCardInstance u in side.Keys.ToList())
                    {
                        if (!u.SkillsV2) continue; int now = u.SkillV2Budget.Used, was = used[u]; if (now <= was) { continue; }
                        bool mine = side[u] == "player"; PlayerBattleState st = mine ? c.PlayerState : c.EnemyState; string eff;
                        int hpDelta = u.CurrentHealth - hpBefore.GetValueOrDefault(u, u.CurrentHealth);
                        switch (u.SkillV2Archetype)
                        {
                            case CardSkillsV2.Perfect: eff = $"side Resource {(mine ? pRes : eRes)}->{st.Resource}, Perfect Resource granted so far {(mine ? pPerf : ePerf)}->{st.PerfectResourceGranted}, per trigger {BattleRules.V2PerfectResourcePerTrigger}"; break;
                            case CardSkillsV2.Strategist: eff = $"side Resource {(mine ? pRes : eRes)}->{st.Resource} (+{u.SkillV2PerActivation} per activation at the open window, cap {st.ResourceCap})"; break;
                            case CardSkillsV2.Ash: eff = $"own HP {hpBefore.GetValueOrDefault(u, u.CurrentHealth)}->{u.CurrentHealth} of {u.MaxHealth} (heal {u.SkillV2PerActivation} below 50 percent)"; break;
                            case CardSkillsV2.Shield: eff = $"first hit reduced by {u.SkillV2PerActivation}; own HP {hpBefore.GetValueOrDefault(u, u.CurrentHealth)}->{u.CurrentHealth}"; break;
                            case CardSkillsV2.Hex: eff = $"{u.SkillV2PerActivation} damage to a living opposing unit in the lane; enemy-side unit HP total {EnemyLaneHp(c, mine)}"; break;
                            case CardSkillsV2.Mend: eff = $"{u.SkillV2PerActivation} HP restored to the most damaged friendly unit in the lane; lane friendly HP total {FriendLaneHp(c, mine)}"; break;
                            default: eff = "?"; break;
                        }
                        m.Triggers.Add(new Trigger { Seed = seed, Stage = stageId, Tick = tick, Side = side[u], Card = u.Definition.Id, Archetype = u.SkillV2Archetype, PerActivation = u.SkillV2PerActivation, Used = now, Activations = u.SkillV2Budget.Activations, Effect = eff });
                        used[u] = now;
                    }
                }
                if (c.Phase != BattlePhase.Combat) break;
                AdaptiveEnemyHp.ApplyPlayerPolicy(c, ref strikes);      // the real dry-run player: reinforce at the windows, cast the best ready spell
            }
            m.Clashes = c.TickCount; m.PlayerHp = c.PlayerState.AvatarHealth; m.EnemyHp = c.EnemyState.AvatarHealth; m.PlayerDefeated = c.PlayerState.IsDefeated; m.EnemyDefeated = c.EnemyState.IsDefeated; m.Victory = m.EnemyDefeated && !m.PlayerDefeated; m.Reason = c.OutcomeReason;
            int completedAtEnd = m.CompletedFired;
            for (int i = 0; i < 3; i++) { c.AdvanceCombatTick(); m.AfterEndTicks++; }
            m.AfterEndCompleted = m.CompletedFired - completedAtEnd;
            m.Stars = StageStars.Evaluate(new StageStarInput(m.Result.IsVictory, m.Result.PlayerHealthRemaining, m.Result.PlayerMaxHealth, m.Result.TicksTaken, m.ClashesLost, m.CardsLost, m.Chapter, m.Boss));
            return m;
        }

        private static int EnemyLaneHp(BattleController c, bool mine) => (mine ? c.EnemyState : c.PlayerState).Lanes.Values.Sum(l => l.Cards.Where(u => u.IsAlive).Sum(u => u.CurrentHealth));
        private static int FriendLaneHp(BattleController c, bool mine) => (mine ? c.PlayerState : c.EnemyState).Lanes.Values.Sum(l => l.Cards.Where(u => u.IsAlive).Sum(u => u.CurrentHealth));

        private static string[] Stages(out string normal, out string boss)
        {
            normal = null; boss = null;
            for (int i = 4; i <= 14; i++) { CampaignStageData s = CampaignMapPresenter.GetStageForTests("1-" + i); if (s == null) continue; if (!s.isBoss && normal == null) normal = "1-" + i; if (s.isBoss && boss == null) boss = "1-" + i; }
            return new[] { normal, boss };
        }

        // ------------------------------------------------------------------ (1) skills

        [Test, Explicit("P2618"), Timeout(2400000)]
        public void P2618_Skills_AreDeliveredInRealMatches()
        {
            // a deck that holds one card of every skill archetype (the lowest-weight, lowest-cost card of each), padded with the strongest plain cards; card level 100, skill level 3 (as P2540)
            var chosen = new List<Card>(); var arch = CardSkillsV2.ArchetypeIds;
            foreach (string a in arch) chosen.Add(CardDatabase.Instance.AllCards.Where(x => !x.Retired && CardSkillCatalog.ArchetypeOf(x.Id) == a).OrderBy(x => x.SlotWeight).ThenBy(x => x.ResourceCost).First());
            foreach (Card x in CardDatabase.Instance.AllCards.Where(x => !x.Retired && x.Rarity <= 3 && !chosen.Contains(x)).OrderBy(x => x.ResourceCost).ThenByDescending(x => x.Health).Take(4)) chosen.Add(x);
            List<string> deck = chosen.Select(x => x.Id).ToList(); var archOf = chosen.ToDictionary(x => x.Id, x => CardSkillCatalog.ArchetypeOf(x.Id));
            Func<Card, Lane[]> prefs = card => archOf.TryGetValue(card.Id, out string a) && a == CardSkillsV2.Perfect ? new[] { Lane.Back, Lane.Middle, Lane.Front } : a == CardSkillsV2.Shield ? new[] { Lane.Front, Lane.Middle, Lane.Back } : new[] { Lane.Middle, Lane.Front, Lane.Back };
            Func<string, (int, int)> lv = id => (100, 3);
            Stages(out string normal, out string boss);
            var stages = new[] { normal, boss, "2-5", "3-5" }.Where(s => s != null && CampaignMapPresenter.GetStageForTests(s) != null).ToArray();

            var fired = new Dictionary<string, Trigger>(); var firedEnemy = new Dictionary<string, Trigger>(); var perSeedFirst = new Dictionary<string, int>(); var countP = arch.ToDictionary(a => a, a => 0); var countE = arch.ToDictionary(a => a, a => 0);
            var sb = new StringBuilder("# P2618 (1) - skills delivered in real BattleController matches" + Environment.NewLine + Environment.NewLine);
            sb.AppendLine("Method: real BattleController, Battle V2 rules, the stage's real band (BattleV2Config.ApplyForMatch), real adaptive enemy HP, real enemy trickle, AdvanceCombatTick only, card_skills ON. Player deck (card level 100, skill level 3): " + string.Join(", ", chosen.Select(x => x.Id + " [" + (archOf[x.Id] == "" ? "plain" : archOf[x.Id]) + "]")) + ". Enemy cards carry their stage's skill level (BetaStageData.EnemySkillLevelFor). Stages: " + string.Join(", ", stages) + ", seeds 1-" + 60 + " each. A trigger = a unit whose SkillV2Budget.Used rose during one AdvanceCombatTick.").AppendLine();
            int matches = 0, completedBad = 0;
            foreach (string stageId in stages)
                for (int seed = 1; seed <= 60; seed++)
                {
                    Match m = PlayMatch(stageId, seed, deck, deck, prefs, lv, true); matches++; if (m.CompletedFired != 1 || m.AfterEndCompleted != 0) completedBad++;
                    foreach (Trigger t in m.Triggers) { var dict = t.Side == "player" ? fired : firedEnemy; if (!dict.ContainsKey(t.Archetype)) dict[t.Archetype] = t; (t.Side == "player" ? countP : countE)[t.Archetype]++; }
                    foreach (string a in arch) if (!perSeedFirst.ContainsKey(a) && fired.ContainsKey(a)) perSeedFirst[a] = matches;
                }
            sb.AppendLine($"Matches played: {matches}; matches where OnMatchCompleted did not fire exactly once or fired again after the end: {completedBad}.").AppendLine();
            sb.AppendLine("| skill type | triggers, player side (all matches) | triggers, enemy side | first match number with a player trigger | first player trigger: stage / seed / clash / card / per activation / used of activations / effect |").AppendLine("|---|---|---|---|---|");
            foreach (string a in arch)
            {
                Trigger t = fired.TryGetValue(a, out Trigger x) ? x : null;
                sb.AppendLine($"| {a} | {countP[a]} | {countE[a]} | {(perSeedFirst.TryGetValue(a, out int first) ? first.ToString() : "NEVER")} | " + (t == null ? "**NEVER FIRED (defect)**" : $"{t.Stage} / {t.Seed} / {t.Tick} / {t.Card} / {t.PerActivation} / {t.Used} of {t.Activations} / {t.Effect}") + " |");
            }
            File.WriteAllText(Path.Combine(Root, "docs", "p2618_skills_report.md"), sb.ToString(), new UTF8Encoding(false));
            var never = arch.Where(a => !fired.ContainsKey(a)).ToList();
            Assert.IsEmpty(never, "skill types that never fired on the player side: " + string.Join(", ", never));
            Assert.AreEqual(0, completedBad, "OnMatchCompleted exactly once per match");
        }

        // ------------------------------------------------------------------ (2) full battles

        [Test, Explicit("P2618"), Timeout(2400000)]
        public void P2618_FullBattles_Chapter1NormalAndBoss()
        {
            Stages(out string normal, out string boss); Assert.IsNotNull(normal, "a chapter 1 normal stage from 1-4"); Assert.IsNotNull(boss, "a chapter 1 boss stage");
            Func<Card, Lane[]> prefs = card => card.Id == "warrior" || card.Id == "novice_knight" ? new[] { Lane.Front, Lane.Middle, Lane.Back } : card.Id == "goblin_caster" || card.Id == "archer_elf" ? new[] { Lane.Back, Lane.Middle, Lane.Front } : new[] { Lane.Middle, Lane.Front, Lane.Back };
            var sb = new StringBuilder("# P2618 (2) - full chapter 1 battles through BattleController.AdvanceCombatTick" + Environment.NewLine + Environment.NewLine);
            sb.AppendLine($"Method: the P2044 starter deck ({string.Join(", ", StarterDeck)}), player card level 1 skill level 1 (card_skills ON), Avatar level 3 / castle 3 economy, real stage band, real adaptive enemy HP, real enemy trickle, the real dry-run player policy between clashes (reinforce at the windows, best ready spell); star rule = StageStars.Evaluate (Battle V2 table, chapter 1), clashes lost / cards lost counted exactly as GameBootstrap.ShowClashEffects. One clash = BattleRules.ClashSeconds = {BattleRules.ClashSeconds.ToString(CultureInfo.InvariantCulture)} s at speed x1 (V2 pace); duration = clashes x that.").AppendLine();
            var summary = new List<string>(); int anomalies = 0;
            foreach (string stageId in new[] { normal, boss })
            {
                Match one = null; var all = new List<Match>();
                for (int seed = 1; seed <= 30; seed++)
                {
                    Match m = PlayMatch(stageId, seed, StarterDeck, StarterDeck, prefs, null, false); all.Add(m); if (seed == 1) one = m;
                    var bad = new List<string>();
                    if (m.CompletedFired != 1) bad.Add("OnMatchCompleted fired " + m.CompletedFired + " times");
                    if (m.EndedFired != 1) bad.Add("OnMatchEnded fired " + m.EndedFired + " times");
                    if (m.AfterEndCompleted != 0) bad.Add("OnMatchCompleted fired again after the end");
                    if (m.Result.IsVictory != m.Victory) bad.Add($"IsVictory {m.Result.IsVictory} vs controller {m.Victory}");
                    if (m.Result.TicksTaken != m.Clashes) bad.Add($"TicksTaken {m.Result.TicksTaken} vs {m.Clashes}");
                    if (m.Result.PlayerHealthRemaining != m.PlayerHp || m.Result.EnemyHealthRemaining != m.EnemyHp) bad.Add($"Avatar HP in the result {m.Result.PlayerHealthRemaining}/{m.Result.EnemyHealthRemaining} vs controller {m.PlayerHp}/{m.EnemyHp}");
                    if (m.Result.PlayerMaxHealth != m.PlayerMax || m.Result.EnemyMaxHealth != m.EnemyMax) bad.Add("max HP in the result differs");
                    if (m.Victory && m.Stars < 1) bad.Add("a victory with 0 stars"); if (!m.Result.IsVictory && m.Stars != 0) bad.Add("a defeat with stars");
                    if (bad.Count > 0) { anomalies += bad.Count; summary.Add($"ANOMALY {stageId} seed {seed}: " + string.Join("; ", bad)); }
                }
                sb.AppendLine($"## Stage {stageId} ({(CampaignMapPresenter.GetStageForTests(stageId).isBoss ? "boss" : "normal")}) - seed 1, clash by clash").AppendLine();
                foreach (string line in one.Log) sb.AppendLine("- " + line);
                sb.AppendLine().AppendLine($"Result (seed 1): victory {one.Result.IsVictory}, clashes {one.Clashes} = {(one.Clashes * BattleRules.ClashSeconds).ToString("0.0", CultureInfo.InvariantCulture)} simulated s, Avatar HP {one.Result.PlayerHealthRemaining}/{one.Result.PlayerMaxHealth} ({(100.0 * one.Result.PlayerHealthRemaining / Math.Max(1, one.Result.PlayerMaxHealth)).ToString("0", CultureInfo.InvariantCulture)} percent), clashes lost {one.ClashesLost}, cards lost {one.CardsLost}, **stars {one.Stars}**, reason \"{one.Reason}\". OnMatchCompleted fired {one.CompletedFired} time(s) (OnMatchEnded {one.EndedFired}); {one.AfterEndTicks} extra AdvanceCombatTick calls after the end fired it {one.AfterEndCompleted} more times. MatchResult: IsVictory {one.Result.IsVictory}, TicksTaken {one.Result.TicksTaken}, player {one.Result.PlayerHealthRemaining}/{one.Result.PlayerMaxHealth}, enemy {one.Result.EnemyHealthRemaining}/{one.Result.EnemyMaxHealth}, matches the controller: {(one.Result.IsVictory == one.Victory && one.Result.TicksTaken == one.Clashes && one.Result.PlayerHealthRemaining == one.PlayerHp && one.Result.EnemyHealthRemaining == one.EnemyHp)}.").AppendLine();
                var wins = all.Where(x => x.Result.IsVictory).ToList();
                sb.AppendLine($"30 seeds ({stageId}): wins {wins.Count}, stars 0/1/2/3 = {all.Count(x => x.Stars == 0)}/{all.Count(x => x.Stars == 1)}/{all.Count(x => x.Stars == 2)}/{all.Count(x => x.Stars == 3)}; clashes min/median/max = {all.Min(x => x.Clashes)}/{all.OrderBy(x => x.Clashes).ElementAt(15).Clashes}/{all.Max(x => x.Clashes)}; every match fired OnMatchCompleted once: {all.All(x => x.CompletedFired == 1)}.").AppendLine();
            }
            sb.AppendLine("Anomalies: " + (summary.Count == 0 ? "none" : Environment.NewLine + string.Join(Environment.NewLine, summary)));
            File.WriteAllText(Path.Combine(Root, "docs", "p2618_full_battles_report.md"), sb.ToString(), new UTF8Encoding(false));
            Assert.AreEqual(0, anomalies, string.Join(" | ", summary));
        }
    }
}

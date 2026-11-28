using System;
using System.Collections.Generic;
using System.Linq;

namespace MyriadOfDragons.Battle
{
    /// <summary>
    /// P2420 (BS P2406-P2409): the per-battle measurement record VS reads (BattleController.Metrics). A pure OBSERVER: it is filled from state the controller already computed and changes no rule, no damage and no result. One record per match.
    /// "Watchable" is the share of the clashes fought in which BOTH sides still had at least one living unit when the clash began (a clash of empty boards, or of one board against nothing, is not watchable).
    /// </summary>
    public sealed class BattleMetrics
    {
        public enum Outcome { Unfinished, Win, Loss, Draw }

        /// <summary>One clash. Lane damage is the Health the units of a lane lost in the clash (Front, Middle, Back = index 0, 1, 2). The Avatar damage of a side is split into overflow past a cleared lane, the siege of an empty board, and spells (strikes) that landed since the previous clash.</summary>
        public sealed class ClashRecord
        {
            public int Clash;
            public bool BothSidesHadUnits, EmptyBoardSiege;
            public readonly int[] DamageToEnemyByLane = new int[3], DamageToPlayerByLane = new int[3];
            public int AvatarOverflowToEnemy, AvatarSiegeToEnemy, AvatarSpellToEnemy;
            public int AvatarOverflowToPlayer, AvatarSiegeToPlayer, AvatarSpellToPlayer;
            public int AvatarDamageToEnemy => AvatarOverflowToEnemy + AvatarSiegeToEnemy + AvatarSpellToEnemy;
            public int AvatarDamageToPlayer => AvatarOverflowToPlayer + AvatarSiegeToPlayer + AvatarSpellToPlayer;
        }

        public readonly List<ClashRecord> Clashes = new List<ClashRecord>();
        /// <summary>The reinforcement window clashes of the profile in force and each side's Resource when that window opened (-1 = the battle ended first).</summary>
        public int[] WindowClashes = new int[0], PlayerResourceAtWindow = new int[0], EnemyResourceAtWindow = new int[0];
        public readonly Dictionary<string, int> PlayerCasts = new Dictionary<string, int>(), EnemyCasts = new Dictionary<string, int>();
        public Outcome Result = Outcome.Unfinished;
        public string EndReason = string.Empty;
        public bool CapHit;
        /// <summary>Battle V2: the battle ended on the siege (a knockout the siege made, or the final siege resolution at clash 40).</summary>
        public bool EndedBySiege;
        public int PlayerAvatarHpRemaining, EnemyAvatarHpRemaining, PlayerAvatarMaxHp, EnemyAvatarMaxHp, Cap;

        public int ClashesFought => Clashes.Count;
        public int ClashesWithUnitsOnBothSides => Clashes.Count(c => c.BothSidesHadUnits);
        public int EmptyBoardSiegeClashes => Clashes.Count(c => c.EmptyBoardSiege);
        public float WatchablePercent => Clashes.Count == 0 ? 0f : 100f * ClashesWithUnitsOnBothSides / Clashes.Count;

        private int _pendingSpellToEnemy, _pendingSpellToPlayer;

        internal void BeginMatch(int[] windows, int cap)
        {
            Clashes.Clear(); PlayerCasts.Clear(); EnemyCasts.Clear(); Result = Outcome.Unfinished; EndReason = string.Empty; CapHit = false; Cap = cap;
            WindowClashes = (int[])windows.Clone();
            PlayerResourceAtWindow = windows.Select(_ => -1).ToArray(); EnemyResourceAtWindow = windows.Select(_ => -1).ToArray();
            _pendingSpellToEnemy = _pendingSpellToPlayer = 0;
        }

        internal void SpellAvatarDamage(bool byPlayer, int damage)
        {
            if (damage <= 0) return;
            if (byPlayer) _pendingSpellToEnemy += damage; else _pendingSpellToPlayer += damage;
        }

        internal void WindowOpened(int clash, int playerResource, int enemyResource)
        {
            int index = Array.IndexOf(WindowClashes, clash);
            if (index < 0) return;
            PlayerResourceAtWindow[index] = playerResource; EnemyResourceAtWindow[index] = enemyResource;
        }

        /// <summary>The Health of every living unit before a clash, by side and lane, so the clash's lane damage can be read after it.</summary>
        internal sealed class BoardSnapshot
        {
            public readonly List<(BattleCardInstance Unit, int LaneIndex, int Health)> Units = new List<(BattleCardInstance, int, int)>();
            public bool AnyUnit => Units.Count > 0;
            public static BoardSnapshot Of(PlayerBattleState side)
            {
                var snap = new BoardSnapshot();
                if (side == null) return snap;
                foreach (KeyValuePair<Lane, LaneState> lane in side.Lanes)
                    foreach (BattleCardInstance unit in lane.Value.Cards)
                        if (unit != null && unit.IsAlive) snap.Units.Add((unit, LaneIndexOf(lane.Key), unit.CurrentHealth));
                return snap;
            }
            public void LaneDamageSince(int[] into) { foreach (var u in Units) into[u.LaneIndex] += Math.Max(0, u.Health - u.Unit.CurrentHealth); }
        }

        internal static int LaneIndexOf(Lane lane) => lane == Lane.Front ? 0 : lane == Lane.Middle ? 1 : 2;

        internal void ClashResolved(int clash, BoardSnapshot playerBefore, BoardSnapshot enemyBefore, TurnResolutionResult result)
        {
            var record = new ClashRecord { Clash = clash, BothSidesHadUnits = playerBefore.AnyUnit && enemyBefore.AnyUnit };
            enemyBefore.LaneDamageSince(record.DamageToEnemyByLane); playerBefore.LaneDamageSince(record.DamageToPlayerByLane);
            record.AvatarSiegeToEnemy = result.SiegeDamageToSideB; record.AvatarSiegeToPlayer = result.SiegeDamageToSideA;
            record.AvatarOverflowToEnemy = Math.Max(0, result.DamageDealtToSideB - result.SiegeDamageToSideB); record.AvatarOverflowToPlayer = Math.Max(0, result.DamageDealtToSideA - result.SiegeDamageToSideA);
            record.EmptyBoardSiege = result.SiegeDamageToSideA > 0 || result.SiegeDamageToSideB > 0;
            record.AvatarSpellToEnemy = _pendingSpellToEnemy; record.AvatarSpellToPlayer = _pendingSpellToPlayer; _pendingSpellToEnemy = _pendingSpellToPlayer = 0;
            Clashes.Add(record);
        }

        /// <summary>The final siege resolution of clash 40: the whole remaining Avatar of each side, in the siege column of the last clash (so the damage by kind still adds up to the HP lost).</summary>
        internal void AddFinalSiege(int toPlayer, int toEnemy)
        {
            if (Clashes.Count == 0) return;
            ClashRecord last = Clashes[Clashes.Count - 1];
            last.AvatarSiegeToPlayer += toPlayer; last.AvatarSiegeToEnemy += toEnemy;
            if (toPlayer > 0 || toEnemy > 0) last.EmptyBoardSiege = true;
        }

        internal void Finish(bool playerWon, string outcomeReason, BattleController c)
        {
            bool draw = !string.IsNullOrEmpty(outcomeReason) && outcomeReason.StartsWith("DRAW", StringComparison.Ordinal);
            Result = draw ? Outcome.Draw : playerWon ? Outcome.Win : Outcome.Loss;
            EndReason = string.IsNullOrEmpty(outcomeReason) ? (playerWon ? "Enemy Avatar defeated" : "Player Avatar defeated") : outcomeReason;
            CapHit = c.TickCount >= BattleController.MaxCombatTicks && (c.EndedByFinalSiege || !(c.EnemyState.IsDefeated || c.PlayerState.IsDefeated));      // reached the cap: the final siege resolution counts
            EndedBySiege = c.EndedBySiege;
            PlayerAvatarHpRemaining = c.PlayerState.AvatarHealth; EnemyAvatarHpRemaining = c.EnemyState.AvatarHealth; PlayerAvatarMaxHp = c.PlayerState.MaxAvatarHealth; EnemyAvatarMaxHp = c.EnemyState.MaxAvatarHealth;
            if (Clashes.Count > 0) { ClashRecord last = Clashes[Clashes.Count - 1]; last.AvatarSpellToEnemy += _pendingSpellToEnemy; last.AvatarSpellToPlayer += _pendingSpellToPlayer; _pendingSpellToEnemy = _pendingSpellToPlayer = 0; }
            PlayerCasts.Clear(); EnemyCasts.Clear();
            foreach (SpellCastRecord cast in c.SpellCastLog)
            {
                Dictionary<string, int> into = cast.CastByPlayer ? PlayerCasts : EnemyCasts;
                into[cast.SpellName] = (into.TryGetValue(cast.SpellName, out int n) ? n : 0) + 1;
            }
        }
    }
}

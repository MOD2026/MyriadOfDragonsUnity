using MyriadOfDragons.Cards;

namespace MyriadOfDragons.Battle
{
    /// <summary>
    /// A card once it's on the battlefield - wraps the static <see cref="Card"/> definition
    /// with the mutable state a live match needs (current Health, whether it's already acted).
    /// </summary>
    public class BattleCardInstance
    {
        public readonly Card Definition;
        public readonly bool IsPlayerOwned;

        /// <summary>Live Attack. No longer readonly: Avatar spells (see AvatarSpell) can buff a
        /// unit mid-combat, which is the whole point of the active-spell layer.</summary>
        public int Attack { get; private set; }

        /// <summary>The Health ceiling a Heal spell may restore up to, so healing can't inflate
        /// a unit past what it was deployed at. Not readonly: formation synergy raises it (see
        /// BuffMaxHealth) before combat starts.</summary>
        public int MaxHealth { get; private set; }

        public int CurrentHealth { get; private set; }
        public bool HasTaunt { get; }

        /// <summary>Absorbs damage before Health. Wave 3 lock: replace-not-stack - a second Shield
        /// replaces a weaker one rather than adding; expires naturally at match end since nothing
        /// resets it mid-match and a BattleCardInstance never outlives a match.</summary>
        public int Shield { get; private set; }

        /// <summary>Wave 3 lock: a single mark, consumed (+1 damage) the next time this unit takes
        /// damage, or cleared unused at the end of the clash it was cast into - see
        /// LaneBattleResolver.ResolveLaneClash's end-of-clash sweep.</summary>
        private bool _vulnerabilityMarked;

        /// <summary>Wave 3 lock: spell-granted Attack buffs (War Cry/Rallying Gale/Banner of
        /// Ashes/Thunder Decree) cap at +3/unit cumulative, regardless of how many different
        /// spells contribute.</summary>
        private int _spellAttackBuffApplied;
        private const int SpellAttackBuffCap = 3;

        /// <summary>The lane bonus (Front Attack / Middle Health, Part II §2.3) already folded
        /// into Attack/MaxHealth above, tracked separately so <see cref="ReapplyLaneBonuses"/> -
        /// Windstep/Seismic Swap moving this unit to a different lane (GPT spec, LOCKED
        /// 2026-08-25) - can remove exactly the old bonus and add exactly the new one, without
        /// touching any spell buff/Shield/etc. also folded into the same two fields.</summary>
        private int _laneAttackBonusApplied;
        private int _laneHealthBonusApplied;

        /// <summary>Suppressible triggered-ability package (LOCKED 2026-08-25, GPT, register
        /// commit 2b54084): which of the four named cards' passives this copy carries, resolved
        /// once from Definition.Id at construction - None for every other card.</summary>
        public readonly CardTriggerAbility Ability;

        /// <summary>CR-1700: the magnitude of that ability for this copy (Hex Spark / Battle Mend damage or heal, Shield Discipline reduction, Ash Rebirth retained HP). 1 with the card_skills flag off, as before.</summary>
        public readonly int AbilityMagnitude;

        /// <summary>One flag covers all four abilities' "once per unit per match" - a given copy
        /// only ever has one Ability, so there is never a case where two different triggers need
        /// independent used-state on the same instance.</summary>
        public bool HasUsedTrigger { get; private set; }

        // ---------- CR-1988 (P1991): skills V2 ----------

        /// <summary>The skills V2 archetype of this copy (card_skills flag on and the skill unlocked), "" otherwise. With it set the old one-shot ability rules do not apply: the unit has a per-battle <see cref="SkillV2Budget"/>.</summary>
        public readonly string SkillV2Archetype = string.Empty;
        /// <summary>What one activation does at this copy's skill level (BS P1927 total / activations).</summary>
        public readonly int SkillV2PerActivation;
        public readonly MyriadOfDragons.Cards.SkillBudget SkillV2Budget;
        public bool SkillsV2 => SkillV2Budget != null;

        private int _clashesLived;
        /// <summary>This unit's own clash number (1 for the first clash it takes part in): the unit of "once per clash" and of "after clash 1" for its skill.</summary>
        public int ClashIndex => _clashesLived + 1;
        /// <summary>
        /// CR-1988 (P1991 S5): Ash V2, a RECURRING HEAL (it replaces survive-lethal): at the start of a clash, with own HP below 50 percent, once per clash, up to 4 activations, restores the per-activation amount. Returns true when it healed.
        /// </summary>
        public bool TryAshHeal()
        {
            if (!SkillsV2 || Ability != CardTriggerAbility.AshRebirth || !IsAlive || IsSilenced) return false;
            if (CurrentHealth * 2 >= MaxHealth || !SkillV2Budget.CanActivate(ClashIndex)) return false;
            Heal(SkillV2PerActivation); SkillV2Budget.TrySpend(ClashIndex); return true;
        }

        /// <summary>Called once per clash for each unit that was alive at its start.</summary>
        public void EndClash() { _clashesLived++; }

        /// <summary>Clashes remaining under Silence - triggers are suppressed while &gt; 0.
        /// Decremented once per clash (LaneBattleResolver.ResolveLaneClash's end-of-clash sweep,
        /// same point Vulnerability's mark expires). Consumed trigger uses are NOT restored when
        /// this reaches 0 - only an unused trigger becomes checkable again (per the locked Silence
        /// contract).</summary>
        private int _silencedClashesRemaining;
        public bool IsSilenced => _silencedClashesRemaining > 0;

        /// <summary>P2496: the frozen Battle V2 ENEMY-ONLY unit Health multiplier of the stage band (BattleV2Config.ApplyForMatch); 1 = none. Applied only under the V2 geometry and only to enemy-owned units (the opening board and every refill arrival).</summary>
        public static float EnemyUnitHpMultiplier = 1f;
        public BattleCardInstance(Card definition, bool isPlayerOwned, int laneAttackBonus, int laneHealthBonus, int cardLevel = 0, int skillLevel = 1)
        {
            Definition = definition;
            IsPlayerOwned = isPlayerOwned;
            Attack = BattleRules.ScaleUnitDamage(definition.Attack) + laneAttackBonus;      // P2410: the V2 unit damage / HP scalars (1.0 by default, V2 engine only; the card data and the 1-12 display scale are untouched)
            MaxHealth = BattleRules.ScaleUnitHp(definition.Health) + laneHealthBonus;
            if (!isPlayerOwned && BattleRules.V2 && EnemyUnitHpMultiplier != 1f) MaxHealth = System.Math.Max(1, (int)System.Math.Round(MaxHealth * EnemyUnitHpMultiplier, System.MidpointRounding.AwayFromZero));      // P2496
            CurrentHealth = MaxHealth;
            HasTaunt = definition.Class == CardClass.Knight;
            _laneAttackBonusApplied = laneAttackBonus;
            _laneHealthBonusApplied = laneHealthBonus;
            // CR-1700: with the card_skills flag on, the ability is locked below its unlock card level and its magnitude follows the skill level; flag off: the ability as before, magnitude 1. cardLevel 0 = not supplied (no gate).
            CardTriggerAbility ability = CardTriggerAbilities.For(definition.Id); int magnitude = 1;
            if (MyriadOfDragons.Cards.CardSkillCatalog.Enabled)
            {   // CR-1705: with the flag on the ability comes from the card's archetype (any card, e.g. all 31 HexSparkDamage cards fire the Hex Spark trigger); the draw archetypes are on-play hooks, not triggers, so they leave Ability None
                ability = CardTriggerAbilities.ForArchetype(MyriadOfDragons.Cards.CardSkillCatalog.ArchetypeOf(definition.Id)); magnitude = 1;
                if (ability != CardTriggerAbility.None)
                {
                    (bool active, int m) = MyriadOfDragons.Cards.CardSkillCatalog.Lookup(definition.Id, cardLevel, skillLevel, true);
                    if (!active) ability = CardTriggerAbility.None; else magnitude = m;
                }
            }
            Ability = ability; AbilityMagnitude = magnitude;
            if (MyriadOfDragons.Cards.CardSkillCatalog.Enabled)
            {   // CR-1988 (P1991): skills V2: the archetype's per-battle budget replaces the one-shot ability and the old scalar
                string arch = MyriadOfDragons.Cards.CardSkillCatalog.ArchetypeOf(definition.Id);
                if (MyriadOfDragons.Cards.CardSkillsV2.Has(arch))
                {
                    (bool v2Active, _) = MyriadOfDragons.Cards.CardSkillCatalog.Lookup(definition.Id, cardLevel, skillLevel, true);
                    if (v2Active)
                    {
                        SkillV2Archetype = arch; SkillV2PerActivation = MyriadOfDragons.Cards.CardSkillsV2.PerActivation(arch, skillLevel);
                        SkillV2Budget = new MyriadOfDragons.Cards.SkillBudget(arch);
                        if (ability != CardTriggerAbility.None) AbilityMagnitude = SkillV2PerActivation;
                    }
                }
            }
        }

        public bool IsAlive => CurrentHealth > 0;

        public void ApplyDamage(int amount)
        {
            if (amount <= 0) return;
            if (_vulnerabilityMarked)
            {
                amount += 1;
                _vulnerabilityMarked = false;
            }

            // Shield Discipline (Novice Knight, LOCKED 2026-08-25): this unit's first incoming
            // damage this match is reduced by 1, floored at 0 - never a negative "heal". Applied
            // to the raw incoming amount, same stage as Vulnerability's own +1, so the two cancel
            // to a wash when both apply rather than interacting with Shield absorption order.
            if (SkillsV2 && Ability == CardTriggerAbility.ShieldDiscipline)
            {
                // CR-1988 (P1991 S4): up to 2 activations, at most one per clash, each reducing the hit by the per-activation amount (floored at 0)
                if (!IsSilenced && SkillV2Budget.CanActivate(ClashIndex)) { amount = System.Math.Max(0, amount - SkillV2PerActivation); SkillV2Budget.TrySpend(ClashIndex); }
            }
            else if (Ability == CardTriggerAbility.ShieldDiscipline && !HasUsedTrigger && !IsSilenced)
            {
                amount = System.Math.Max(0, amount - AbilityMagnitude);      // CR-1700: 1 unless the card_skills flag gives it a skill level
                HasUsedTrigger = true;
            }

            if (Shield > 0)
            {
                int absorbed = System.Math.Min(Shield, amount);
                Shield -= absorbed;
                amount -= absorbed;
            }

            int newHealth = System.Math.Max(0, CurrentHealth - amount);

            // Ash Rebirth (Phoenix, LOCKED 2026-08-25): the first time this unit would be
            // defeated, it stays at 1 HP instead - once per match. Checked against the health the
            // damage would otherwise produce, not "IsAlive now", so it only ever fires on the hit
            // that would actually cause the defeat, not every subsequent hit on an already-1-HP unit.
            if (newHealth <= 0 && Ability == CardTriggerAbility.AshRebirth && !SkillsV2 && !HasUsedTrigger && !IsSilenced)      // CR-1988: skills V2 replaces survive-lethal by the recurring heal (TryAshHeal)
            {
                newHealth = System.Math.Min(AbilityMagnitude, MaxHealth);      // CR-1700: retains 1 HP unless the card_skills flag gives it a skill level
                HasUsedTrigger = true;
            }

            CurrentHealth = newHealth;
        }

        /// <summary>Restores Health up to MaxHealth. A dead unit stays dead - healing is not a
        /// resurrection, and letting it revive corpses would quietly undo the lane-clearing rules
        /// that overflow damage depends on.</summary>
        public void Heal(int amount)
        {
            if (!IsAlive || amount <= 0) return;
            CurrentHealth = System.Math.Min(MaxHealth, CurrentHealth + amount);
        }

        /// <summary>Permanent (for this match) Attack increase from a buff spell. Wave 3 lock:
        /// capped at +3/unit cumulative across every spell-sourced buff this unit receives.</summary>
        public void BuffAttack(int amount)
        {
            if (amount <= 0) return;
            int room = System.Math.Max(0, SpellAttackBuffCap - _spellAttackBuffApplied);
            int applied = System.Math.Min(amount, room);
            if (applied <= 0) return;
            Attack += applied;
            _spellAttackBuffApplied += applied;
        }

        /// <summary>Wave 3 lock: replace-not-stack.</summary>
        public void ApplyShield(int amount)
        {
            if (amount > Shield) Shield = amount;
        }

        public void ClearShield()
        {
            Shield = 0;
        }

        public void MarkVulnerable()
        {
            _vulnerabilityMarked = true;
        }

        public void ClearVulnerabilityMark()
        {
            _vulnerabilityMarked = false;
        }

        /// <summary>Called once per clash for every living unit on both sides (see
        /// LaneBattleResolver.ResolveLaneClash) - implements "expires next clash if unused" as a
        /// no-op for a mark that already triggered via ApplyDamage this same clash.</summary>
        public void ExpireVulnerabilityMarkAtClashEnd()
        {
            _vulnerabilityMarked = false;
        }

        /// <summary>Marks this unit's one-time trigger as spent - Hex Spark/Battle Mend call this
        /// from LaneBattleResolver's trigger-resolution pass; Shield Discipline/Ash Rebirth set it
        /// themselves inside ApplyDamage.</summary>
        public void MarkTriggerUsed()
        {
            HasUsedTrigger = true;
        }

        /// <summary>Applies Silence for `clashes` clashes. Extends rather than shortens an
        /// existing Silence (a second cast landing mid-duration should not reduce it) - this
        /// implementation's own inference, since the locked contract does not specify stacking
        /// behaviour.</summary>
        public void ApplySilence(int clashes)
        {
            if (clashes > _silencedClashesRemaining) _silencedClashesRemaining = clashes;
        }

        /// <summary>Called once per clash for every living unit on both sides, same sweep point
        /// as ExpireVulnerabilityMarkAtClashEnd - ticks Silence down by one clash. Consumed
        /// trigger uses are never restored here; only IsSilenced changes.</summary>
        public void ExpireSilenceAtClashEnd()
        {
            if (_silencedClashesRemaining > 0) _silencedClashesRemaining--;
        }

        /// <summary>
        /// Raises both the Health ceiling and current Health - used by formation synergy, which
        /// applies before a single blow is struck. Raising only the ceiling would hand the unit
        /// a bonus it starts already missing, which reads as a bug rather than a buff.
        /// </summary>
        /// <summary>The authored tutorial enemy scaling (BetaStageData.TutorialEncounterPlan): Attack and Health as a percent of what the unit has, never below 1, applied before the first clash. Not a spell, not a buff.</summary>
        public void ScaleStatsPercent(int attackPercent, int healthPercent)
        {
            if (attackPercent > 0 && attackPercent != 100) Attack = System.Math.Max(1, (int)System.Math.Floor(Attack * attackPercent / 100.0 + 0.5));
            if (healthPercent > 0 && healthPercent != 100) { MaxHealth = System.Math.Max(1, (int)System.Math.Floor(MaxHealth * healthPercent / 100.0 + 0.5)); CurrentHealth = MaxHealth; }
        }

        /// <summary>P2461: an ABSOLUTE Health for the authored tutorial enemy cards (a percent cannot turn 5-10 into 25): Max and Current become exactly <paramref name="health"/>. Tutorial data only; the card data is never touched.</summary>
        public void SetHealthAbsolute(int health)
        {
            if (health <= 0) return;
            MaxHealth = health; CurrentHealth = health;
        }

        public void BuffMaxHealth(int amount)
        {
            if (amount <= 0) return;
            MaxHealth += amount;
            CurrentHealth += amount;
        }

        /// <summary>Windstep/Seismic Swap (GPT spec, LOCKED 2026-08-25): removes exactly the lane
        /// bonus this unit was carrying and applies exactly the new lane's, so moving a unit into
        /// or out of Front/Middle correctly changes its Attack/MaxHealth - a straight relocate
        /// with no recompute would leave a unit permanently carrying a bonus from a lane it no
        /// longer occupies, or missing one it now qualifies for. CurrentHealth shifts by the same
        /// delta as MaxHealth (mirrors BuffMaxHealth's own reasoning) and is clamped like
        /// ApplyDamage - losing a Health bonus can, in the rare case a unit was already at exactly
        /// that much Health, legitimately defeat it; that is a natural consequence of the same
        /// Health model everywhere else, not a special case invented for repositioning.</summary>
        public void ReapplyLaneBonuses(int newAttackBonus, int newHealthBonus)
        {
            Attack = Attack - _laneAttackBonusApplied + newAttackBonus;
            _laneAttackBonusApplied = newAttackBonus;

            int healthDelta = newHealthBonus - _laneHealthBonusApplied;
            MaxHealth += healthDelta;
            CurrentHealth = System.Math.Max(0, System.Math.Min(MaxHealth, CurrentHealth + healthDelta));
            _laneHealthBonusApplied = newHealthBonus;
        }
    }
}

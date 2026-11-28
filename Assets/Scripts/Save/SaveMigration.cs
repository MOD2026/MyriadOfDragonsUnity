using System.Collections.Generic;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Economy;
using MyriadOfDragons.Empire;

namespace MyriadOfDragons.Save
{
    /// <summary>
    /// Repairs a loaded <see cref="PlayerProfile"/> so the rest of the game can trust it.
    ///
    /// Adapted 2026-08-07 to operate on PlayerProfile directly - the profile is now the
    /// serialised type itself (see PlayerProfile.cs), there is no separate SaveData wrapper and
    /// no saveVersion field, so there is nothing to Upgrade() between schema versions yet. What
    /// remains is exactly the "structurally valid but nonsensical" repair job: a hand-edited or
    /// truncated file can carry a level of 0 or a negative currency balance, and JsonUtility
    /// leaves a List null for any key absent from the JSON - both are a NullReferenceException or
    /// an unplayable match on the boot path if nothing catches them first.
    /// </summary>
    public static class SaveMigration
    {
        public static void Normalize(PlayerProfile profile)
        {
            if (profile == null) return;

            profile.seenChapters ??= new List<string>();
            profile.unlockedStageIds ??= new List<string>();
            profile.claimedStageRewardIds ??= new List<string>();
            profile.activeDeckCardIds ??= new List<string>();
            profile.cardCollection ??= new List<string>();
            profile.inventoryAssets ??= new List<TradeableAssetInstance>();
            profile.ownedSpellIds ??= new List<string>();
            profile.equippedSpellIds ??= new List<string>();
            if (string.IsNullOrEmpty(profile.playerName)) profile.playerName = "Sovereign";

            profile.avatarLevel = AtLeastOne(profile.avatarLevel);
            profile.castleLevel = AtLeastOne(profile.castleLevel);
            profile.barracksLevel = AtLeastOne(profile.barracksLevel);
            profile.gateLevel = AtLeastOne(profile.gateLevel);
            profile.level = AtLeastOne(profile.level);

            if (profile.empireConstruction == null)
                profile.empireConstruction = new EmpireConstructionState();

            // Empire Expedition daily scope (2026-08-24, additive) - JsonUtility leaves a missing
            // string field null, not empty, on an old save that predates this field entirely; a
            // null key would never equal EmpireExpeditionDailyReset.CurrentUtcDayKey()'s real
            // "yyyy-MM-dd" result, which is harmless (it just forces one reset), but a null string
            // is still worth normalizing to empty here for the same reason every other string/list
            // field in this method is - nothing downstream should have to null-check it.
            profile.expeditionDayKeyUtc ??= string.Empty;
            profile.vipPlanId ??= string.Empty;
            profile.vipClaimsConsumed = AtLeastZero(profile.vipClaimsConsumed);
            if (profile.vipStartedUtcTicks < 0) profile.vipStartedUtcTicks = 0;
            if (profile.vipExpiresUtcTicks < 0) profile.vipExpiresUtcTicks = 0;
            profile.constructionMaterials = AtLeastZero(profile.constructionMaterials);
            profile.expeditionGoldEarnedTodayUtc = AtLeastZero(profile.expeditionGoldEarnedTodayUtc);
            profile.expeditionAttemptsTodayUtc = AtLeastZero(profile.expeditionAttemptsTodayUtc);

            // Daily Login + Daily Quests (2026-08-25, additive) — JsonUtility leaves missing
            // strings null on old saves; normalize like expeditionDayKeyUtc.
            profile.lastLoginClaimUtcDate ??= string.Empty;
            profile.dailyQuestUtcDate ??= string.Empty;
            profile.loginStreakIndex = AtLeastZero(profile.loginStreakIndex);
            profile.dailyQuestCompletionMask = AtLeastZero(profile.dailyQuestCompletionMask);
            profile.dailyQuestGenerationId = AtLeastZero(profile.dailyQuestGenerationId);
            profile.passSeasonXp = AtLeastZero(profile.passSeasonXp);

            profile.preferredLanguageCode = string.IsNullOrWhiteSpace(profile.preferredLanguageCode)
                ? "en"
                : profile.preferredLanguageCode.Trim();

            profile.gold = AtLeastZero(profile.gold);
            profile.gems = AtLeastZero(profile.gems);
            profile.eventMedals = AtLeastZero(profile.eventMedals);
            profile.guildContribution = AtLeastZero(profile.guildContribution);
            profile.dragonRelics = AtLeastZero(profile.dragonRelics);
            profile.maxStamina = AtLeastZero(profile.maxStamina);

            // Clamped to its OWN max, not just >= 0 - a hand-edited or corrupted file claiming
            // more current stamina than its own maximum would let a consumer render a >100% bar
            // or treat it as spendable beyond what maxStamina should ever allow.
            profile.stamina = Clamp(profile.stamina, 0, profile.maxStamina);

            profile.totalMatches = AtLeastZero(profile.totalMatches);
            profile.totalWins = AtLeastZero(profile.totalWins);
            profile.winStreak = AtLeastZero(profile.winStreak);

            // Wins can never exceed matches played - a file where they do divides every
            // downstream win-rate calculation into nonsense.
            if (profile.totalWins > profile.totalMatches) profile.totalMatches = profile.totalWins;

            // Spell-Book Acquisition + Ownership Sync (LOCKED 2026-08-24): the required "once as
            // a migration repair pass" call site. Runs after avatarLevel/unlockedStageIds above are
            // already normalized, so a pre-existing save's REAL progress (not just the starter
            // four) backfills ownedSpellIds correctly - a returning player who had already reached,
            // say, Avatar L12 under the old avatarLevel-driven spellbook must not lose access to
            // Stone Judgment just because ownedSpellIds didn't exist yet when they last saved.
            // Idempotent, so this is also a harmless no-op safety net on every other load.
            SpellOwnershipSync.SynchronizeEligibleSpellOwnership(profile);

            CollectionSchemaMigration.Apply(profile);

            // Saved decks (VS-B, additive): structure only, idempotent, never touches a deck's cards.
            SavedDecks.Normalize(profile);

            // Building placement (VS-C, additive): moves a below-current version on once and re-validates the
            // records under the Empire grid; the one-time legacy layout for saves that predate the field is
            // applied in SaveSystem.Deserialize, where the raw JSON is known.
            EmpireBuildingPlacements.Migrate(profile);

            NormalizeProfileV4(profile);
        }

        // ---------- Frozen save v4 (D381, VS-F) ----------
        // Structure and safety only: nothing is backfilled and nothing is granted. empireConstruction (Slot 1) is never touched.

        private static void NormalizeProfileV4(PlayerProfile profile)
        {
            profile.empireConstructionSecond ??= new EmpireConstructionState();
            NormalizeResearch(profile);
            NormalizeCosmetics(profile);

            // Avatar appearance (VS-H2, D391): empty means derive; the lady look is always valid; any other value must be
            // an owned card id, else it is cleared - a selection never grants a card.
            string appearance = profile.selectedAvatarAppearanceId;
            bool validAppearance = !string.IsNullOrEmpty(appearance)
                && (string.Equals(appearance, ProfileSchema.LadyAvatarId, System.StringComparison.Ordinal)
                    || (profile.cardCollection != null && profile.cardCollection.Contains(appearance)));
            if (!validAppearance) profile.selectedAvatarAppearanceId = string.Empty;

            if (profile.profileSchemaVersion < ProfileSchema.Current) profile.profileSchemaVersion = ProfileSchema.Current;
        }

        private static void NormalizeResearch(PlayerProfile profile)
        {
            ResearchProfileState r = profile.research ??= new ResearchProfileState();
            r.items ??= new List<ResearchItemProgress>();
            r.activeSlots ??= new List<ResearchSlotState>();
            r.trees ??= new List<ResearchTreeTierState>();
            if (r.definitionVersion < 0) r.definitionVersion = 0;
            r.ownedSlotCount = Clamp(r.ownedSlotCount, 1, ProfileSchema.MaxResearchSlots);

            // Item ranks: negative -> 0; a duplicated item keeps its highest rank (progress is never lost).
            var items = new List<ResearchItemProgress>();
            var itemIndex = new Dictionary<string, int>(System.StringComparer.Ordinal);
            foreach (ResearchItemProgress it in r.items)
            {
                if (it == null || string.IsNullOrWhiteSpace(it.itemId)) continue;
                if (it.completedRank < 0) it.completedRank = 0;
                if (itemIndex.TryGetValue(it.itemId, out int at))
                {
                    if (it.completedRank > items[at].completedRank) items[at].completedRank = it.completedRank;
                    continue;
                }

                itemIndex[it.itemId] = items.Count;
                items.Add(it);
            }

            r.items.Clear();
            r.items.AddRange(items);

            // Running research: anything that is not a complete, owned-slot, positive-duration research is dropped, so
            // that slot reads as Idle. A dropped entry never completes and never grants.
            var slots = new List<ResearchSlotState>();
            var usedSlots = new HashSet<int>();
            foreach (ResearchSlotState s in r.activeSlots)
            {
                if (s == null) continue;
                if (s.targetRank < 0) s.targetRank = 0;
                if (s.durationSeconds < 0) s.durationSeconds = 0;
                if (s.startedUtcMs < 0) s.startedUtcMs = 0;

                bool running = !string.IsNullOrWhiteSpace(s.itemId) && s.targetRank > 0 && s.durationSeconds > 0
                               && s.startedUtcMs > 0 && s.slotIndex >= 0 && s.slotIndex < r.ownedSlotCount
                               && usedSlots.Add(s.slotIndex);
                if (running) slots.Add(s);
            }

            r.activeSlots.Clear();
            r.activeSlots.AddRange(slots);

            var trees = new List<ResearchTreeTierState>();
            var treeIndex = new Dictionary<string, int>(System.StringComparer.Ordinal);
            foreach (ResearchTreeTierState t in r.trees)
            {
                if (t == null || string.IsNullOrWhiteSpace(t.treeId)) continue;
                if (t.completedTier < 0) t.completedTier = 0;
                if (t.publishedTierRevision < 0) t.publishedTierRevision = 0;
                if (treeIndex.TryGetValue(t.treeId, out int at))
                {
                    if (t.completedTier > trees[at].completedTier) trees[at].completedTier = t.completedTier;
                    if (t.publishedTierRevision > trees[at].publishedTierRevision) trees[at].publishedTierRevision = t.publishedTierRevision;
                    continue;
                }

                treeIndex[t.treeId] = trees.Count;
                trees.Add(t);
            }

            r.trees.Clear();
            r.trees.AddRange(trees);
        }

        private static void NormalizeCosmetics(PlayerProfile profile)
        {
            CosmeticEntitlementsState c = profile.cosmetics ??= new CosmeticEntitlementsState();
            c.ownedCardFrameIds = DistinctNonEmpty(c.ownedCardFrameIds);
            c.ownedTitleIds = DistinctNonEmpty(c.ownedTitleIds);
            c.equippedCardFrameId = c.equippedCardFrameId != null && c.ownedCardFrameIds.Contains(c.equippedCardFrameId)
                ? c.equippedCardFrameId : string.Empty;
            c.equippedTitleId = c.equippedTitleId != null && c.ownedTitleIds.Contains(c.equippedTitleId)
                ? c.equippedTitleId : string.Empty;
        }

        private static List<string> DistinctNonEmpty(List<string> ids)
        {
            var result = new List<string>();
            if (ids == null) return result;
            var seen = new HashSet<string>(System.StringComparer.Ordinal);
            foreach (string id in ids)
                if (!string.IsNullOrWhiteSpace(id) && seen.Add(id)) result.Add(id);
            return result;
        }

        private static int AtLeastOne(int value) => value < 1 ? 1 : value;

        private static int AtLeastZero(int value) => value < 0 ? 0 : value;

        private static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;
    }
}

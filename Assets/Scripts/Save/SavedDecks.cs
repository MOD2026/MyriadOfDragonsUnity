using System;
using System.Collections.Generic;
using MyriadOfDragons.Empire;

namespace MyriadOfDragons.Save
{
    /// <summary>One named, saved deck. Card ids are stored exactly as the player chose them and are
    /// never repaired, filtered or substituted by this layer.</summary>
    [Serializable]
    public sealed class SavedDeck
    {
        public string deckId = string.Empty;
        public string name = string.Empty;
        public List<string> cardIds = new List<string>();
    }

    /// <summary>Why a saved deck cannot be used as the active deck right now. Derived from the
    /// profile every time, never persisted, so a mark can never go stale.</summary>
    [Flags]
    public enum SavedDeckProblem
    {
        None = 0,
        /// <summary>At least one card id is not in the player's collection.</summary>
        NotOwned = 1,
        /// <summary>More cards than the deck capacity.</summary>
        OverCapacity = 2,
        /// <summary>The same card id appears more than once.</summary>
        DuplicateCards = 4,
        /// <summary>The deck id is blank or shared with another saved deck.</summary>
        BadDeckId = 8,
    }

    public sealed class SavedDeckStatus
    {
        public string DeckId = string.Empty;
        public SavedDeckProblem Problems;
        public int CardCount;
        public int Capacity;
        public List<string> NotOwnedCardIds = new List<string>();
        public List<string> DuplicateCardIds = new List<string>();

        public bool IsValid => Problems == SavedDeckProblem.None;
    }

    public enum SavedDeckResult
    {
        Applied,
        NotFound,
        /// <summary>The deck is marked invalid, so it was not activated. Nothing changed.</summary>
        Invalid,
        /// <summary>A new deck would exceed the caller's limit. Nothing changed.</summary>
        LimitReached,
        BadRequest,
        /// <summary>The save failed or threw. The profile was restored to exactly what it was.</summary>
        SaveFailed,
    }

    public sealed class SavedDeckOutcome
    {
        public SavedDeckResult Result;
        /// <summary>The deck's marks after the operation (or the reason it was refused), when a deck was involved.</summary>
        public SavedDeckStatus Status;
    }

    /// <summary>
    /// Saved decks (VS-B, additive). <c>PlayerProfile.activeDeckCardIds</c> stays THE active deck and
    /// the only thing the battle side reads; a saved deck only reaches it through
    /// <see cref="Activate"/>, which copies a valid deck's cards verbatim. An empty or absent list is
    /// the existing implicit single deck.
    ///
    /// Invalid decks are marked, never repaired: an unowned card, an over-capacity deck or a duplicate
    /// is reported with the offending ids and the deck is left exactly as saved. Every mutation is
    /// transactional against the save - if the save fails or throws, the active deck and the list are
    /// restored to what they were.
    /// </summary>
    public static class SavedDecks
    {
        public const int CurrentVersion = 1;

        /// <summary>The idempotent migration step. Only repairs structure (null lists/strings, null
        /// entries) and stamps the version; it never lowers a newer version and never touches a deck's cards.</summary>
        public static void Normalize(PlayerProfile profile)
        {
            if (profile == null) return;

            profile.savedDecks ??= new List<SavedDeck>();
            profile.savedDecks.RemoveAll(d => d == null);
            foreach (SavedDeck deck in profile.savedDecks)
            {
                deck.deckId ??= string.Empty;
                deck.name ??= string.Empty;
                deck.cardIds ??= new List<string>();
            }

            if (profile.savedDecksVersion < CurrentVersion) profile.savedDecksVersion = CurrentVersion;
        }

        /// <summary>The same capacity rule the deck builder uses: the Empire deck slot count, or the
        /// Barracks level 1 value when the Empire projection has not been populated. Call
        /// <c>profile.ApplyDataToEmpire()</c> first if the projection may be stale.</summary>
        public static int CapacityFor(PlayerProfile profile)
        {
            if (profile?.Empire != null && profile.Empire.DeckSlotCount > 0) return profile.Empire.DeckSlotCount;
            return PlayerEmpireData.DeckSlotsForBarracksLevel(1);
        }

        public static SavedDeckStatus Validate(PlayerProfile profile, SavedDeck deck, int capacity)
        {
            var status = new SavedDeckStatus { DeckId = deck?.deckId ?? string.Empty, Capacity = capacity };
            if (deck == null || profile == null) return status;

            List<string> ids = deck.cardIds ?? new List<string>();
            status.CardCount = ids.Count;

            var owned = new HashSet<string>(profile.cardCollection ?? new List<string>(), StringComparer.Ordinal);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var dupes = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in ids)
            {
                if (string.IsNullOrEmpty(id) || !owned.Contains(id)) status.NotOwnedCardIds.Add(id ?? string.Empty);
                if (!string.IsNullOrEmpty(id) && !seen.Add(id) && dupes.Add(id)) status.DuplicateCardIds.Add(id);
            }

            if (status.NotOwnedCardIds.Count > 0) status.Problems |= SavedDeckProblem.NotOwned;
            if (status.DuplicateCardIds.Count > 0) status.Problems |= SavedDeckProblem.DuplicateCards;
            if (ids.Count > capacity) status.Problems |= SavedDeckProblem.OverCapacity;

            if (string.IsNullOrWhiteSpace(deck.deckId)) status.Problems |= SavedDeckProblem.BadDeckId;
            else if (CountWithId(profile, deck.deckId) > 1) status.Problems |= SavedDeckProblem.BadDeckId;

            return status;
        }

        public static List<SavedDeckStatus> ValidateAll(PlayerProfile profile, int capacity)
        {
            var all = new List<SavedDeckStatus>();
            if (profile?.savedDecks == null) return all;
            foreach (SavedDeck deck in profile.savedDecks)
                if (deck != null) all.Add(Validate(profile, deck, capacity));
            return all;
        }

        /// <summary>Creates or replaces a saved deck, storing the cards exactly as given. Never touches
        /// <c>activeDeckCardIds</c>. <paramref name="maxDecks"/> null means no limit; replacing an existing
        /// deck is always allowed.</summary>
        public static SavedDeckOutcome Upsert(PlayerProfile profile, string deckId, string name,
            IEnumerable<string> cardIds, int? maxDecks, Func<PlayerProfile, bool> save)
        {
            if (profile == null || string.IsNullOrWhiteSpace(deckId))
                return new SavedDeckOutcome { Result = SavedDeckResult.BadRequest };

            SavedDeck existing = Find(profile, deckId);
            if (existing == null && maxDecks.HasValue && (profile.savedDecks?.Count ?? 0) >= maxDecks.Value)
                return new SavedDeckOutcome { Result = SavedDeckResult.LimitReached };

            return Transact(profile, save, () =>
            {
                SavedDeck target = existing;
                if (target == null)
                {
                    target = new SavedDeck { deckId = deckId };
                    profile.savedDecks.Add(target);
                }

                target.name = name ?? string.Empty;
                target.cardIds = cardIds == null ? new List<string>() : new List<string>(cardIds);
                return Validate(profile, target, CapacityFor(profile));
            });
        }

        /// <summary>Makes a saved deck the active deck by copying its cards verbatim. A deck with any
        /// mark is refused and nothing changes - there is no substitution, trimming or repair.</summary>
        public static SavedDeckOutcome Activate(PlayerProfile profile, string deckId, int capacity,
            Func<PlayerProfile, bool> save)
        {
            if (profile == null || string.IsNullOrWhiteSpace(deckId))
                return new SavedDeckOutcome { Result = SavedDeckResult.BadRequest };

            SavedDeck deck = Find(profile, deckId);
            if (deck == null) return new SavedDeckOutcome { Result = SavedDeckResult.NotFound };

            SavedDeckStatus status = Validate(profile, deck, capacity);
            if (!status.IsValid) return new SavedDeckOutcome { Result = SavedDeckResult.Invalid, Status = status };

            return Transact(profile, save, () =>
            {
                profile.activeDeckCardIds ??= new List<string>();
                profile.activeDeckCardIds.Clear();
                profile.activeDeckCardIds.AddRange(deck.cardIds);
                return status;
            });
        }

        /// <summary>Removes a saved deck. Never touches <c>activeDeckCardIds</c>, even if the deck had the same cards.</summary>
        public static SavedDeckOutcome Delete(PlayerProfile profile, string deckId, Func<PlayerProfile, bool> save)
        {
            if (profile == null || string.IsNullOrWhiteSpace(deckId))
                return new SavedDeckOutcome { Result = SavedDeckResult.BadRequest };

            if (Find(profile, deckId) == null) return new SavedDeckOutcome { Result = SavedDeckResult.NotFound };

            return Transact(profile, save, () =>
            {
                profile.savedDecks.RemoveAll(d => d != null && string.Equals(d.deckId, deckId, StringComparison.Ordinal));
                return null;
            });
        }

        // ---------- Transaction ----------

        private sealed class Snapshot
        {
            public List<string> Active;
            public List<SavedDeck> Decks;
            public int Version;
        }

        private static Snapshot Capture(PlayerProfile profile)
        {
            var snap = new Snapshot
            {
                Active = new List<string>(profile.activeDeckCardIds ?? new List<string>()),
                Decks = new List<SavedDeck>(),
                Version = profile.savedDecksVersion,
            };
            if (profile.savedDecks != null)
            {
                foreach (SavedDeck d in profile.savedDecks)
                {
                    if (d == null) continue;
                    snap.Decks.Add(new SavedDeck
                    {
                        deckId = d.deckId,
                        name = d.name,
                        cardIds = new List<string>(d.cardIds ?? new List<string>()),
                    });
                }
            }

            return snap;
        }

        private static void Restore(PlayerProfile profile, Snapshot snap)
        {
            profile.activeDeckCardIds ??= new List<string>();
            profile.activeDeckCardIds.Clear();
            profile.activeDeckCardIds.AddRange(snap.Active);
            profile.savedDecks ??= new List<SavedDeck>();
            profile.savedDecks.Clear();
            profile.savedDecks.AddRange(snap.Decks);
            profile.savedDecksVersion = snap.Version;
        }

        private static SavedDeckOutcome Transact(PlayerProfile profile, Func<PlayerProfile, bool> save,
            Func<SavedDeckStatus> mutate)
        {
            // Captured before the structural repair so a failed save also undoes that repair.
            Snapshot before = Capture(profile);
            Normalize(profile);
            SavedDeckStatus status = mutate();

            bool saved;
            try
            {
                saved = (save ?? SaveSystem.Save)(profile);
            }
            catch (Exception)
            {
                saved = false;
            }

            if (!saved)
            {
                Restore(profile, before);
                return new SavedDeckOutcome { Result = SavedDeckResult.SaveFailed, Status = status };
            }

            return new SavedDeckOutcome { Result = SavedDeckResult.Applied, Status = status };
        }

        private static SavedDeck Find(PlayerProfile profile, string deckId)
        {
            if (profile.savedDecks == null) return null;
            foreach (SavedDeck d in profile.savedDecks)
                if (d != null && string.Equals(d.deckId, deckId, StringComparison.Ordinal)) return d;
            return null;
        }

        private static int CountWithId(PlayerProfile profile, string deckId)
        {
            int n = 0;
            if (profile.savedDecks == null) return 0;
            foreach (SavedDeck d in profile.savedDecks)
                if (d != null && string.Equals(d.deckId, deckId, StringComparison.Ordinal)) n++;
            return n;
        }
    }
}

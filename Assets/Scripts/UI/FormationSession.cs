using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-54: the Deck Builder LINEUP (Formation tab) carried into the next battle's Formation phase. SESSION ONLY: a static in-memory list of card ids per lane,
    /// never written to PlayerProfile or any save (the profile is frozen); it is gone when the app closes.</summary>
    public static class FormationSession
    {
        private static readonly List<string>[] Ids = { new List<string>(), new List<string>(), new List<string>() };
        private static bool persistenceLoaded;

        public static IReadOnlyList<string> IdsFor(Lane lane)
        {
            EnsurePersistenceLoaded();
            return Ids[(int)lane];
        }

        public static bool HasAny
        {
            get
            {
                EnsurePersistenceLoaded();
                return Ids.Any(l => l.Count > 0);
            }
        }

        public static void Clear() { foreach (List<string> l in Ids) l.Clear(); }

        /// <summary>Remembers the preview board as it stands now (called whenever the Formation tab redraws).</summary>
        public static void Capture(FormationPreview preview)
        {
            if (preview == null) return;
            EnsurePersistenceLoaded();
            foreach (Lane lane in FormationPreview.Lanes)
            {
                List<string> ids = Ids[(int)lane];
                ids.Clear();
                foreach (Card c in preview.CardsIn(lane)) if (c != null) ids.Add(c.Id);
            }
            FormationSessionPersistence.Save(Ids);
        }

        /// <summary>Puts the remembered lineup back on an EMPTY preview board (a fresh Deck Builder visit in the same session).</summary>
        public static void RestoreInto(FormationPreview preview, CardDatabase db)
        {
            if (preview == null || db == null || preview.PlacedCount > 0) return;
            EnsurePersistenceLoaded();
            foreach (Lane lane in FormationPreview.Lanes)
                foreach (string id in Ids[(int)lane])
                {
                    Card c = db.GetCard(id);
                    if (c != null) preview.Place(c, lane);
                }
        }

        private static void EnsurePersistenceLoaded()
        {
            if (persistenceLoaded) return;
            PlayerProfile profile = SaveSystem.CurrentProfile;
            if (profile == null) return;
            persistenceLoaded = true;
            FormationSessionPersistence.Load(Ids, id => IsOwned(profile, id));
        }

        private static bool IsOwned(PlayerProfile profile, string id)
        {
            if (profile == null || string.IsNullOrEmpty(id)) return false;
            if (profile.UsesCollectionV1 && profile.cardProgression != null)
            {
                foreach (CardProgressionRecord record in profile.cardProgression)
                    if (record != null && record.copyCount > 0 && record.cardId == id) return true;
                return false;
            }
            return profile.cardCollection != null && profile.cardCollection.Contains(id);
        }
    }
}

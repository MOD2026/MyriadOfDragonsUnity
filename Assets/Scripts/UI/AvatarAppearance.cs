using System;
using System.Collections.Generic;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-125 (D391, D393): the Avatar's look as plain logic. The Avatar is a PRESENTATION choice only (cosmetic: no effect on stats, spells, deck, battle or economy). The ring only ever shows a 3D figure:
    /// the chosen card's <c>UI/Standees/Figures3D/&lt;cardId&gt;</c> sprite when it exists, else the 3D lady on her dais. NEVER the 2D card art and never the old Vaeldrin painting.
    /// A card without a 3D figure is listed but NOT selectable yet ("figure coming"), so the choice grows automatically as figure batches land.
    /// </summary>
    public static class AvatarAppearance
    {
        public const string LadyId = "lady_avatar";
        public const string FigureFolder = "UI/Standees/Figures3D/";
        public const string LadyResource = "UI/AvatarSpells3DV1/pieces/Avatar_Lady_Statue_On_Dais";
        public static string CosmeticLine => StringTable.T("avatarappearance.cosmetic_only_your_avatar_s_look_nev", "Cosmetic only. Never changes your stats, spells or deck.");
        public static string UnavailableLine => StringTable.T("avatarappearance.selected_avatar_unavailable_default", "That avatar can't be shown. Your default avatar is back.");
        public static string FigureComingLine => StringTable.T("avatarappearance.figure_coming", "figure coming");

        public static string FigureResource(string cardId) => CardFaceArt.FigureResource(cardId);      // CR-177: prefers <cardId>_premium when it exists

        public enum Kind { Card, Lady }

        public sealed class Look
        {
            public Kind Kind;
            public string Id;            // the card id, or LadyId
            public string Resource;      // the sprite to draw (always a 3D asset)
            public string Notice;        // non-null when a stored choice could not be honoured
            public bool IsDefault;       // true when nothing was chosen (the derived featured card, or the lady)
        }

        public static bool Selectable(string cardId, ICollection<string> owned, Func<string, bool> figureExists) =>
            !string.IsNullOrEmpty(cardId) && owned != null && owned.Contains(cardId) && figureExists != null && figureExists(FigureResource(cardId));

        /// <summary>
        /// The figure to draw. <paramref name="stored"/> is the saved choice ("" = none), <paramref name="featuredCardId"/> the derived featured card (AvatarPresenter.FeaturedCardFor), <paramref name="owned"/> the owned card ids.
        /// Rules: a stored lady id is always valid; a stored card needs to be owned AND have a 3D figure; an invalid stored id restores the default with <see cref="UnavailableLine"/>;
        /// CR-526 (D2, CC13 decision): the default is ALWAYS the lady; the featured card's figure is only shown after the player picks it in the strip (kept in selectedAvatarAppearanceId). Never a 2D image, never null.
        /// </summary>
        public static Look Resolve(string stored, string featuredCardId, ICollection<string> owned, Func<string, bool> figureExists)
        {
            if (string.Equals(stored, LadyId, StringComparison.Ordinal))
                return new Look { Kind = Kind.Lady, Id = LadyId, Resource = LadyResource };
            if (!string.IsNullOrEmpty(stored))
            {
                if (Selectable(stored, owned, figureExists))
                    return new Look { Kind = Kind.Card, Id = stored, Resource = FigureResource(stored) };
                Look fallback = Default(featuredCardId, owned, figureExists);
                fallback.Notice = UnavailableLine;
                return fallback;
            }
            return Default(featuredCardId, owned, figureExists);
        }

        private static Look Default(string featuredCardId, ICollection<string> owned, Func<string, bool> figureExists)
        {
            return new Look { Kind = Kind.Lady, Id = LadyId, Resource = LadyResource, IsDefault = true };
        }

        /// <summary>The owned card ids (collection v1 progression when used, else the plain collection), in a stable order.</summary>
        public static List<string> OwnedCardIds(PlayerProfile profile)
        {
            var ids = new List<string>();
            if (profile == null) return ids;
            var seen = new HashSet<string>();
            if (profile.UsesCollectionV1 && profile.cardProgression != null)
            {
                foreach (CardProgressionRecord r in profile.cardProgression)
                    if (r != null && !string.IsNullOrEmpty(r.cardId) && r.copyCount >= 1 && seen.Add(r.cardId)) ids.Add(r.cardId);
            }
            else if (profile.cardCollection != null)
            {
                foreach (string id in profile.cardCollection) if (!string.IsNullOrEmpty(id) && seen.Add(id)) ids.Add(id);
            }
            return ids;
        }

        /// <summary>One entry of the left strip: the lady first, then every owned card; a card without a 3D figure is locked ("figure coming").</summary>
        public sealed class StripSlot
        {
            public string Id; public bool IsLady; public bool Locked; public bool Selected;
        }

        public static List<StripSlot> BuildStrip(IList<string> ownedInOrder, Look current, Func<string, bool> figureExists)
        {
            var slots = new List<StripSlot> { new StripSlot { Id = LadyId, IsLady = true, Selected = current != null && current.Kind == Kind.Lady } };
            foreach (string id in ownedInOrder)
                slots.Add(new StripSlot { Id = id, Locked = figureExists == null || !figureExists(FigureResource(id)), Selected = current != null && current.Kind == Kind.Card && current.Id == id });
            // selectable (figure) cards first, locked ones after, each group keeping its order
            var sorted = new List<StripSlot>(); sorted.Add(slots[0]);
            for (int i = 1; i < slots.Count; i++) if (!slots[i].Locked) sorted.Add(slots[i]);
            for (int i = 1; i < slots.Count; i++) if (slots[i].Locked) sorted.Add(slots[i]);
            return sorted;
        }
    }

    /// <summary>
    /// Where the chosen look is stored: ONE additive profile field, <c>selectedAvatarAppearanceId</c> (D391, VS-H2, still schema v4). It holds the lady look ("lady_avatar") or an owned card id;
    /// SaveMigration clears anything else on load, so a stored value can never grant a card.
    /// </summary>
    public static class AvatarAppearanceStore
    {
        public static Func<PlayerProfile, string> Get = p => p == null ? string.Empty : (p.selectedAvatarAppearanceId ?? string.Empty);

        public static Action<PlayerProfile, string> Set = (p, id) =>
        {
            if (p == null) return;
            p.selectedAvatarAppearanceId = id ?? string.Empty;
        };
    }
}

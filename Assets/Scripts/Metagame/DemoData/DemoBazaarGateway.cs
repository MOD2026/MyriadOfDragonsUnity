using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MyriadOfDragons.Metagame.DemoData
{
    /// <summary>In-memory fake Bazaar: twelve listings from named riders across five rarity tiers (the tier is in the item id; the asks rise with it and are not
    /// real prices) and a wallet big enough to buy a few. The card shown for a listing is chosen by the Bazaar screen from the listing number. Buy/list/cancel change this object only; no receipt, tax figure or real item is created.</summary>
    public sealed class DemoBazaarGateway : IBazaarGateway, IDemoDataSource
    {
        public const string LocalSellerId = "Thorne";

        private readonly List<BazaarListingSummaryDto> _listings = new List<BazaarListingSummaryDto>();
        private int _wallet = 600;

        private static readonly string[] Rarities = { "common", "common", "common", "common", "uncommon", "uncommon", "uncommon", "rare", "rare", "rare", "epic", "legendary" };
        private static readonly int[] Asks = { 10, 15, 20, 25, 45, 60, 75, 120, 160, 200, 320, 480 };

        // Real cards from Resources/Data/card_data.json (id, name, ATK, HP) for the closed-test sandbox listings; art is the card's Figures3D standee.
        private static readonly string[] CardIds = { "butcher", "bunny", "warrior", "forest", "pandora", "minotaur", "cyclops", "archer_dragon", "medusa", "arcanemage", "phoenix", "dragonqueen" };
        private static readonly string[] CardNames = { "Butcher", "Moon bunny keeper", "Spartan warrior", "Forest keeper", "Pandora", "Minotaur", "Marsh cyclops", "Dragon watch archer", "Medusa", "Arcane mage", "Phoenix binder", "Dragon queen" };
        private static readonly int[] CardAttack = { 3, 2, 4, 4, 4, 6, 6, 6, 6, 7, 8, 12 };
        private static readonly int[] CardHealth = { 2, 2, 3, 4, 4, 5, 6, 5, 6, 7, 7, 12 };

        public DemoBazaarGateway()
        {
            for (int i = 1; i <= Asks.Length; i++)
                _listings.Add(new BazaarListingSummaryDto
                {
                    listingId = "demo-listing-" + i, instanceId = "demo-item-" + Rarities[i - 1] + "-" + i, sellerId = MyriadOfDragons.Metagame.DemoData.DemoNames.Rider(i),
                    askCredits = Asks[i - 1], createdUtcMs = DemoDataTag.BaseUtcMs + i * 600000L,
                    cardId = CardIds[i - 1], cardName = CardNames[i - 1], rarity = Rarities[i - 1], attack = CardAttack[i - 1], health = CardHealth[i - 1],
                });
        }

        private const string OwnedCopyPrefix = "sandbox-owned-copy-";

        private static void FillOwnedCopyCard(BazaarListingSummaryDto dto)
        {
            if (dto.instanceId == null || !dto.instanceId.StartsWith(OwnedCopyPrefix, System.StringComparison.Ordinal)) return;
            string id = dto.instanceId.Substring(OwnedCopyPrefix.Length);
            MyriadOfDragons.Cards.CardDatabase db = MyriadOfDragons.Cards.CardDatabase.Instance;
            MyriadOfDragons.Cards.Card c = db != null ? db.GetCard(id) : null;
            if (c == null) return;
            dto.cardId = id;
            dto.cardName = c.DisplayName;
            dto.attack = c.Attack;
            dto.health = c.Health;
            dto.rarity = c.Rarity <= 2 ? "common" : c.Rarity == 3 ? "uncommon" : c.Rarity <= 5 ? "rare" : c.Rarity == 6 ? "epic" : "legendary";
        }

        public Task<BazaarWalletResult> GetWalletAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new BazaarWalletResult { balanceCredits = _wallet });

        public Task<BazaarListingsQueryResult> QueryListingsAsync(int pageSize, string pageToken, CancellationToken cancellationToken) =>
            Task.FromResult(new BazaarListingsQueryResult { success = true, listings = new List<BazaarListingSummaryDto>(_listings) });

        public Task<BazaarBuyResult> BuyItemAsync(string listingId, string idempotencyKey, CancellationToken cancellationToken)
        {
            BazaarListingSummaryDto l = _listings.Find(x => x.listingId == listingId);
            if (l == null) return Task.FromResult(new BazaarBuyResult { errorCode = "LISTING_NOT_FOUND" });
            if (l.askCredits > _wallet) return Task.FromResult(new BazaarBuyResult { errorCode = "INSUFFICIENT_FUNDS" });
            _wallet -= l.askCredits;
            _listings.Remove(l);
            return Task.FromResult(new BazaarBuyResult { success = true, listingId = listingId, pricePaidCredits = l.askCredits });
        }

        public Task<BazaarListingResult> ListItemAsync(string instanceId, int askCredits, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(instanceId) || askCredits <= 0)
                return Task.FromResult(new BazaarListingResult { errorCode = "INVALID_REQUEST" });
            string id = "demo-listing-" + (_listings.Count + 100);
            var added = new BazaarListingSummaryDto { listingId = id, instanceId = instanceId, sellerId = LocalSellerId, askCredits = askCredits, createdUtcMs = DemoDataTag.BaseUtcMs };
            FillOwnedCopyCard(added);
            _listings.Add(added);
            return Task.FromResult(new BazaarListingResult { success = true, listingId = id });
        }

        public Task<BazaarCancelResult> CancelListingAsync(string listingId, CancellationToken cancellationToken)
        {
            BazaarListingSummaryDto l = _listings.Find(x => x.listingId == listingId);
            if (l == null) return Task.FromResult(new BazaarCancelResult { errorCode = "LISTING_NOT_FOUND" });
            _listings.Remove(l);
            return Task.FromResult(new BazaarCancelResult { success = true });
        }
    }
}

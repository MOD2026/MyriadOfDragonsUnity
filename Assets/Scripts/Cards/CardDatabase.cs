using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.Cards
{
    /// <summary>
    /// Loads Assets/Resources/Data/card_data.json once and hands out Card objects and their
    /// art. Mirrors the role of CardDatabase.gd in the earlier Godot prototype, rebuilt here
    /// against the v2 integer-stat model instead of the old multiplier formulas.
    /// </summary>
    public class CardDatabase : MonoBehaviour
    {
        public static CardDatabase Instance { get; private set; }

        public IReadOnlyList<Card> AllCards => _allCards;

        private readonly List<Card> _allCards = new List<Card>();
        private readonly Dictionary<string, Card> _cardsById = new Dictionary<string, Card>();
        private readonly Dictionary<string, Sprite> _artCache = new Dictionary<string, Sprite>();

        private bool _initialized;

        private void Awake() => Initialize();

        /// <summary>
        /// Test-only hook: drops the static singleton reference so the next Initialize() claims
        /// it cleanly. EditMode fixtures all share a single Unity process and nothing else ever
        /// resets this, which is how one fixture's leftover instance can affect later ones.
        /// </summary>
        public static void ResetForTests() => Instance = null;

        /// <summary>
        /// Explicitly (re-)runs singleton setup and card loading. Awake() calls this
        /// automatically at runtime, but Unity never invokes Awake for a plain MonoBehaviour
        /// added via AddComponent while the Editor isn't in Play Mode - which is exactly the
        /// situation in EditMode tests - so callers that need a populated database outside of
        /// Play Mode must call this directly instead of relying on the lifecycle callback.
        /// </summary>
        public void Initialize()
        {
            if (_initialized) return;

            if (Instance != null && Instance != this)
            {
                // Play Mode: a second CardDatabase is a genuine duplicate-singleton mistake, so
                // destroy it exactly as before.
                if (Application.isPlaying)
                {
                    Destroy(gameObject);
                    return;
                }

                // EditMode: the whole suite shares one process and nothing resets the static, so
                // a fixture that leaves a live CardDatabase behind used to make a later fixture's
                // own database get DestroyImmediate'd out from under it - the caller kept a dead
                // reference with an empty AllCards and failed with "expected N real cards ... But
                // was: 0". 2179bae fixed the 130 known call sites that were exposed to this; this
                // branch is the engine-side backstop so a new call site can't reintroduce it.
                // Load this instance's cards and let it serve its owner; it never claims the
                // static. Call ResetForTests() in a fixture that wants the singleton itself.
                LoadCards();
                _initialized = true;
                return;
            }

            Instance = this;
            if (Application.isPlaying)
            {
                DontDestroyOnLoad(gameObject);
            }
            LoadCards();
            _initialized = true;
        }

        private void LoadCards()
        {
            TextAsset json = Resources.Load<TextAsset>("Data/card_data");
            if (json == null)
            {
                Debug.LogError("CardDatabase: could not find Resources/Data/card_data.json");
                return;
            }

            // JsonUtility can't parse a bare top-level array, so wrap it before parsing.
            string wrapped = "{\"cards\":" + json.text + "}";
            CardDataList parsed = JsonUtility.FromJson<CardDataList>(wrapped);
            if (parsed?.cards == null)
            {
                Debug.LogError("CardDatabase: card_data.json failed to parse");
                return;
            }

            foreach (CardData entry in parsed.cards)
            {
                Card card = Card.FromData(entry);
                _allCards.Add(card);
                _cardsById[card.Id] = card;
            }
        }

        public Card GetCard(string id)
        {
            return _cardsById.TryGetValue(id, out Card card) ? card : null;
        }

        /// <summary>
        /// Loads (and caches) a card's art as a Sprite. Art ships as raw imported textures in
        /// Resources/CardArt/ - set each one's Texture Type to "Sprite (2D and UI)" in the
        /// Unity importer the first time this project opens (not done automatically without
        /// the Editor installed to process it).
        /// </summary>
        public Sprite GetArt(Card card)
        {
            if (card == null) return null;

            if (_artCache.TryGetValue(card.Id, out Sprite cached) && cached != null)
            {
                return cached;
            }

            // CR-136 (D398): the card face shows the approved 3D figure of the card (cropped to the figure); only a card whose figure has not landed yet falls back to its painting, and a RETIRED painting is never drawn.
            Sprite figure = MyriadOfDragons.UI.CardFaceArt.FigureSprite(card.Id);
            Sprite sprite = figure;
            if (sprite == null)
            {
                bool retired = MyriadOfDragons.UI.CardFaceArt.RetiredPaintings.Contains(card.Id);
                Sprite painting = retired ? null : Resources.Load<Sprite>(card.ResourcePath());
                switch (MyriadOfDragons.UI.CardFaceArt.Resolve(card.Id, false, painting != null))
                {
                    case MyriadOfDragons.UI.CardFaceArt.Source.Painting:
                        sprite = painting;
                        MyriadOfDragons.UI.CardFaceArt.LogFallbackOnce(card.Id);
                        break;
                    default:
                        sprite = MyriadOfDragons.UI.ArcaneUiSprites.CardBack();           // never null: a neutral card back (a retired painting is never shown)
                        Debug.LogWarning($"CardDatabase: no figure and no usable painting for {card.Id}");
                        break;
                }
            }

            _artCache[card.Id] = sprite;
            return sprite;
        }

        /// <summary>The card's existing PAINTING (Resources/CardArt), for tools and tests only. Card faces never call this.</summary>
        public Sprite GetPaintingForTests(Card card) => card == null ? null : Resources.Load<Sprite>(card.ResourcePath());
    }
}

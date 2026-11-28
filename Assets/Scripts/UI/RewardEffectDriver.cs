using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// Thin visual driver. Art is loaded only after the authoritative receipt is available.
    public sealed class RewardEffectDriver : MonoBehaviour
    {
        private readonly Image[] _pool = new Image[40];
        private IRewardAudio _audio = new NoOpRewardAudio();
        private float _time;

        public void Initialize(IRewardAudio audio = null)
        {
            _audio = audio ?? new NoOpRewardAudio();
            for (int i = 0; i < _pool.Length; i++)
            {
                GameObject go = new GameObject("RewardFx_" + i, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(transform, false);
                _pool[i] = go.GetComponent<Image>();
                _pool[i].raycastTarget = false;
                go.SetActive(false);
            }
        }

        public void OnPackOpen() => _audio.OnPackOpen();
        public void OnCardReveal(int rarity)
        {
            _audio.OnCardReveal(rarity);
            // CR-152: rare (3-4) and legendary (6-7) play the AN-7B reveal clips; common keeps the static ring, epic (5) is pending its redo and keeps the shaft
            An7bClip reveal = An7bEffects.ForReveal(rarity);
            if (reveal != null && An7bPlayer.PlayOnce(transform, Vector2.zero, new Vector2(960f, 540f), reveal, 0.95f) != null) return;
            // CR-147: rarity 3+ plays the REAL sheet (rune ring / shaft / burst, animated; one still frame under Reduced Motion). It used to load the whole 8-frame strip as one sprite.
            RewardFxLayer[] plan = RewardFxPlan.For(RewardFxMoment.PackReveal, rarity);
            if (plan.Length > 0) { RewardFxPlayer.Play(transform, new Vector2(960f, 540f), plan); return; }
            if (MotionPolicy.ReduceMotion) return;
            RewardRevealEffect effect = RewardEffectLogic.EffectForRarity(rarity);
            string asset = rarity >= 6 ? "FX_RuneRing_Gold_320x320_8f" : rarity == 5 ? "FX_Shaft_Purple_192x512_8f" : rarity >= 3 ? "FX_Burst_Material_256x256_8f" : "FX_Rarity_" + Mathf.Clamp(rarity, 1, 2) + "_White_512";
            Image image = Next();
            if (image == null) return;
            image.sprite = Resources.Load<Sprite>("UI/RewardFx/" + asset);
            image.color = new Color(1f, 1f, 1f, effect == RewardRevealEffect.FullCelebration ? 0.75f : 0.5f);
            image.gameObject.SetActive(image.sprite != null);
        }

        public void OnClaim(RewardKind kind, int before, int after)
        {
            _audio.OnClaim(kind);
            An7bPlayer.PlayOnce(transform, Vector2.zero, new Vector2(720f, 405f), An7bEffects.FoundItem, 0.8f);      // CR-152: the found-item burst behind the claim burst
            string burst = kind == RewardKind.Gold ? RewardFxPlan.BurstCoin : kind == RewardKind.Gems ? RewardFxPlan.BurstGem : RewardFxPlan.BurstMaterial;
            if (RewardFxPlayer.Play(transform, new Vector2(960f, 540f), new[] { new RewardFxLayer(burst, new Vector2(256f, 256f), Vector2.zero, 0f) }) != null) return;      // CR-147: animated burst
            if (MotionPolicy.ReduceMotion) return;
            Image image = Next();
            if (image == null) return;
            string asset = kind == RewardKind.Gold ? "FX_Burst_Coin_256x256_8f" : kind == RewardKind.Gems ? "FX_Burst_Gem_Emerald_256x256_8f" : "FX_Burst_Material_256x256_8f";
            image.sprite = Resources.Load<Sprite>("UI/RewardFx/" + asset);
            image.color = Color.white; image.gameObject.SetActive(image.sprite != null);
        }

        private Image Next()
        {
            for (int i = 0; i < _pool.Length; i++) if (!_pool[i].gameObject.activeSelf) return _pool[i];
            return null;
        }

        private void Update()
        {
            if (MotionPolicy.ReduceMotion) return;
            _time += Time.unscaledDeltaTime;
            if (_time < 0.4f) return;
            _time = 0f;
            for (int i = 0; i < _pool.Length; i++) if (_pool[i].gameObject.activeSelf) _pool[i].gameObject.SetActive(false);
        }
    }
}

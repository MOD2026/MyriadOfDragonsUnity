using UnityEngine;

namespace MyriadOfDragons.UI
{
    public enum RewardKind { Gold, Gems, Materials }

    public interface IRewardAudio
    {
        void OnPackOpen();
        void OnCardReveal(int rarity);
        void OnClaim(RewardKind kind);
    }

    public sealed class NoOpRewardAudio : IRewardAudio
    {
        public void OnPackOpen() { }
        public void OnCardReveal(int rarity) { }
        public void OnClaim(RewardKind kind) { }
    }

    public enum RewardRevealEffect { RarityRing, RingAndMaterialBurst, PurpleShaftAndSparkle, FullCelebration }

    /// Pure selection and timing rules for reward presentation. It never grants or changes data.
    public static class RewardEffectLogic
    {
        public const float RingFadeSeconds = 0.3f;
        public const float CelebrationWashSeconds = 0.4f;
        public const float CelebrationHoldSeconds = 1.2f;
        public const float WalletCountSeconds = 0.5f;

        public static RewardRevealEffect EffectForRarity(int rarity)
        {
            if (rarity <= 2) return RewardRevealEffect.RarityRing;
            if (rarity <= 4) return RewardRevealEffect.RingAndMaterialBurst;
            if (rarity == 5) return RewardRevealEffect.PurpleShaftAndSparkle;
            return RewardRevealEffect.FullCelebration;
        }

        public static float CountUp(int before, int after, float elapsed)
        {
            float t = Mathf.Clamp01(elapsed / WalletCountSeconds);
            t = 1f - (1f - t) * (1f - t);
            return Mathf.Lerp(before, after, t);
        }

        public static int FlyingSpriteCount(int amount)
        {
            return Mathf.Clamp(amount, 6, 10);
        }

        public static bool ShouldShowNew(bool alreadyOwned) => !alreadyOwned;
        public static bool ShouldShowEvolutionCopy(bool alreadyOwned) => alreadyOwned;
    }
}

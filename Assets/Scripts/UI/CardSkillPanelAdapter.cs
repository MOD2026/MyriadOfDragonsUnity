using MyriadOfDragons.Data;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.UI
{
    /// <summary>Temporary UI seam for CR's CardProgressionService. Once that service lands, this
    /// adapter maps its exact GetView/UpgradeSkill/TrainCard signatures without changing the panel.</summary>
    public sealed class CardSkillPanelView
    {
        public int CardLevel, XpIntoLevel, XpToNext, SkillLevel, UnlockCardLevel, NextUpgradeGold, TrainingGold, TrainingXp;
        public bool SkillUnlocked, CanUpgrade, CanTrain;
        public string SkillNameKey, SkillDescriptionKey, CannotUpgradeReason;
    }

    public sealed class CardSkillPanelAdapter
    {
        private readonly PlayerProfile _profile;
        public CardSkillPanelAdapter(PlayerProfile profile) { _profile = profile; }

        public CardSkillPanelView GetView(string cardId)
        {
            CardSkillView source = CardProgressionService.GetView(cardId);
            return new CardSkillPanelView { CardLevel = source.CardLevel, XpIntoLevel = source.XpIntoLevel, XpToNext = source.XpToNextLevel, SkillLevel = source.SkillLevel, UnlockCardLevel = source.UnlockCardLevel, SkillUnlocked = source.SkillUnlocked, SkillNameKey = source.NameKey, SkillDescriptionKey = source.DescKey, NextUpgradeGold = source.NextUpgradeGold, CanUpgrade = source.CanUpgrade, CannotUpgradeReason = source.UpgradeReason.ToString(), CanTrain = source.CanTrain, TrainingGold = source.TrainingGold, TrainingXp = source.TrainingXp };
        }

        public CardSkillUpgradeResult UpgradeSkill(string cardId, int prisonDiscountPercent = 0) => CardProgressionService.UpgradeSkill(cardId, prisonDiscountPercent);

        public CardTrainResult TrainCard(string cardId) => CardProgressionService.TrainCard(cardId);
    }
}

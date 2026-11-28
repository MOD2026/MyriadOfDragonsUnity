namespace MyriadOfDragons.UI
{
    public class CampaignStageData
    {
        public string stageId;
        // CR-288 D: the three player-visible texts are read through StringTable at DISPLAY time (keys campaign.<stageId>.title / .enemy / .desc), so a language switch works and the
        // tables keep their English defaults; a language with no entry falls back to the default.
        private string _title, _enemyName, _description;
        public string title { get => StringTable.T("campaign." + stageId + ".title", _title); set => _title = value; }
        public string enemyName { get => StringTable.T("campaign." + stageId + ".enemy", _enemyName); set => _enemyName = value; }
        public string enemyPortraitPath;
        public string description { get => StringTable.T("campaign." + stageId + ".desc", _description); set => _description = value; }
        public int goldReward;
        public int gemReward;
        public bool isUnlocked;

        /// <summary>CR-1650 (adaptive enemy HP, VS spec section 0.4): the last stage of Chapters 1, 2 and 3 is a boss. A derived flag (the stage list lives with the Metagame seat): 1-12, 2-21, 3-30.</summary>
        public static readonly string[] BossStageIds = { "1-12", "2-21", "3-30" };
        public bool isBoss => System.Array.IndexOf(BossStageIds, stageId) >= 0;

        /// <summary>Optional and additive (default 0, every existing stage unaffected): the approved
        /// early-Campaign Construction Materials reward, granted alongside Gold/Gems on first clear
        /// (HomePagePresenter.ApplyFirstClearRewards). Construction Materials previously had no
        /// legitimate Campaign acquisition path at all - a fresh player could never earn toward the
        /// real Gate upgrade's Materials cost without visiting an unrelated system first. Does not
        /// change the Gate's own cost, timer, or stage-unlock order - purely a new, small, modest
        /// early-stage income source feeding into the existing sink.</summary>
        public int materialsReward;

        /// <summary>Campaign-stage battle-configuration contract: this stage's data-defined enemy
        /// deck, verified real CardDatabase ids only - null/empty for a stage with no configured
        /// battle (GameBootstrap.TryResolveCampaignEnemyDeck then refuses to launch it rather than
        /// falling back to a random deck). Optional and additive: a stage that never sets this
        /// behaves exactly as before this contract existed.</summary>
        public string[] enemyDeckCardIds;

        public CampaignStageData(string id, string title, string enemy, string portrait, string desc, int gold, int gems, bool unlocked = false, string[] enemyDeckCardIds = null, int materials = 0)
        {
            this.stageId = id;
            this._title = title;
            this._enemyName = enemy;
            this.enemyPortraitPath = portrait;
            this._description = desc;
            this.goldReward = gold;
            this.gemReward = gems;
            this.isUnlocked = unlocked;
            this.enemyDeckCardIds = enemyDeckCardIds;
            this.materialsReward = materials;
        }
    }
}
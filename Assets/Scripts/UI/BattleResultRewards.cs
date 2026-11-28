namespace MyriadOfDragons.UI
{
    public enum BattleRewardKind
    {
        /// <summary>No tiles: a defeat, a draw, the tutorial or a practice match grants nothing.</summary>
        None,
        /// <summary>A Campaign stage cleared for the first time: its Gold, Materials and first-clear reward are granted.</summary>
        FirstClear,
        /// <summary>A Campaign stage already cleared: replaying grants nothing again.</summary>
        Replay,
        /// <summary>CR-535: a won match that is not a Campaign stage (a normal / practice match): the Victory shows its reward cards at zero, because it grants none of these.</summary>
        Practice,
    }

    /// <summary>
    /// What the Battle Result shows as rewards (CR-24). Read-only: it mirrors exactly what HomePagePresenter.ApplyFirstClearRewards grants for a first
    /// clear (the stage's Gold, Materials, Gems and the chapter-finale permit) and never grants anything itself. It runs when the match ends, BEFORE
    /// OnMatchCompleted pays out, so "first clear" is read from the claimed list as it stands then.
    /// </summary>
    public readonly struct BattleResultRewards
    {
        public readonly BattleRewardKind Kind;
        public readonly int Gold, Materials, Gems, Permits;

        private BattleResultRewards(BattleRewardKind kind, int gold, int materials, int gems, int permits)
        {
            Kind = kind; Gold = gold; Materials = materials; Gems = gems; Permits = permits;
        }

        public bool ShowsTiles => Kind != BattleRewardKind.None;

        public static BattleResultRewards Compute(bool victory, bool isTutorial, CampaignStageData stage, bool alreadyClaimed, bool finalePermitStage)
        {
            if (!victory || isTutorial) return new BattleResultRewards(BattleRewardKind.None, 0, 0, 0, 0);
            if (stage == null) return new BattleResultRewards(BattleRewardKind.Practice, 0, 0, 0, 0);
            if (alreadyClaimed) return new BattleResultRewards(BattleRewardKind.Replay, 0, 0, 0, 0);
            return new BattleResultRewards(BattleRewardKind.FirstClear, stage.goldReward, stage.materialsReward, stage.gemReward, finalePermitStage ? 1 : 0);
        }

        /// <summary>The three tile captions and values, in display order: Gold, Materials, first-clear reward.</summary>
        public (string label, string value) Tile(int index)
        {
            switch (index)
            {
                case 0: return (StringTable.T("battleresultrewards.gold", "GOLD"), Kind == BattleRewardKind.FirstClear ? "+" + Gold.ToString("N0") : "0");
                case 1: return (StringTable.T("battleresultrewards.materials", "MATERIALS"), Kind == BattleRewardKind.FirstClear ? "+" + Materials.ToString("N0") : "0");
                default:
                    if (Kind == BattleRewardKind.Practice) return (StringTable.T("battleresultrewards.first_clear", "FIRST WIN"), StringTable.T("battleresultrewards.no_bonus_short", "No bonus"));
                    if (Kind != BattleRewardKind.FirstClear) return (StringTable.T("battleresultrewards.first_clear", "FIRST WIN"), StringTable.T("battleresultrewards.already_cleared", "Already won"));
                    string reward = StringTable.F("battleresultrewards.gems", "+{0} Gems", Gems.ToString("N0"));
                    if (Permits > 0) reward += "  " + StringTable.F("battleresultrewards.permit", "+{0} Permit", Permits);
                    return (StringTable.T("battleresultrewards.first_clear", "FIRST WIN"), reward);
            }
        }
    }
}

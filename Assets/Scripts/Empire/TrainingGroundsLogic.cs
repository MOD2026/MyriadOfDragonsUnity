using System;
using System.Collections.Generic;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.Empire
{
    /// <summary>
    /// BLDFN: the plain rules behind the Training Grounds screen (two tabs: Avatar training and Card training). It owns no rule of its own: the Avatar timer is <see cref="AvatarTraining"/>,
    /// the card action is <see cref="CardProgressionService.TrainCard"/> (the same call, the same Gold, the same XP and the same once-per-UTC-day rule as the TRAIN button on the Cards screen, plus the
    /// Training Grounds building bonus). This class only shapes the lists and the tap results so the screen is a thin view and EditMode can test every branch.
    /// </summary>
    public static class TrainingGroundsLogic
    {
        public readonly struct AvatarTap
        {
            public readonly bool Started, Collected; public readonly int NewLevel, Gold;
            public AvatarTap(bool started, bool collected, int newLevel, int gold) { Started = started; Collected = collected; NewLevel = newLevel; Gold = gold; }
        }

        public readonly struct CardRow
        {
            public readonly string CardId; public readonly int Level, Xp, XpToNext; public readonly bool AtMax;
            public CardRow(string cardId, int level, int xp, int xpToNext, bool atMax) { CardId = cardId; Level = level; Xp = xp; XpToNext = xpToNext; AtMax = atMax; }
            public float Fraction => AtMax ? 1f : XpToNext <= 0 ? 0f : Math.Min(1f, Math.Max(0f, (float)Xp / XpToNext));
        }

        /// <summary>The Avatar START / COLLECT tap, the same transitions as the Avatar summary's training panel: a running timer is collected (only when it is finished), otherwise a new level timer starts. Saves on a change.</summary>
        public static AvatarTap TapAvatar(PlayerProfile profile, long nowUtcMs)
        {
            if (profile == null) return new AvatarTap(false, false, 0, 0);
            if (AvatarTraining.IsTraining(profile))
            {
                AvatarTraining.CollectResult done = AvatarTraining.Collect(profile, nowUtcMs);
                if (!done.Done) return new AvatarTap(false, false, profile.avatarLevel, 0);
                profile.Save();
                return new AvatarTap(false, true, done.NewLevel, done.Gold);
            }
            if (AvatarTraining.Start(profile, nowUtcMs)) { profile.Save(); return new AvatarTap(true, false, profile.avatarLevel, 0); }
            return new AvatarTap(false, false, profile.avatarLevel, 0);
        }

        /// <summary>True when the one action button should read COLLECT (a timer exists), false for START.</summary>
        public static bool ShowsCollect(PlayerProfile profile) => AvatarTraining.IsTraining(profile);

        /// <summary>The cards the player owns, highest level first then by id, each with its level, XP and the XP the next level needs (the same 100 x level rule the Cards screen uses).</summary>
        public static List<CardRow> OwnedCards(PlayerProfile profile)
        {
            var rows = new List<CardRow>();
            if (profile == null || profile.cardProgression == null) return rows;
            foreach (CardProgressionRecord r in profile.cardProgression)
            {
                if (r == null || string.IsNullOrEmpty(r.cardId)) continue;
                bool max = r.cardLevel >= CollectionSchemaRules.MaxCardLevel;
                rows.Add(new CardRow(r.cardId, r.cardLevel, r.trainingXp, max ? 0 : CollectionTrainingRules.XpCostForNextLevel(r.cardLevel), max));
            }
            rows.Sort((a, b) => a.Level != b.Level ? b.Level.CompareTo(a.Level) : string.CompareOrdinal(a.CardId, b.CardId));
            return rows;
        }

        /// <summary>The Training Grounds level and the bonus XP its level gives each card session (0 when the building ladders flag is off).</summary>
        public static int BuildingLevel(PlayerProfile profile) => profile == null ? 0 : EmpireBuildingLevels.LevelOf(profile, EmpireBuildingKind.TrainingGrounds);
        public static int BonusXp(PlayerProfile profile) => BuildingEffects.TrainingBonus(profile);
    }
}

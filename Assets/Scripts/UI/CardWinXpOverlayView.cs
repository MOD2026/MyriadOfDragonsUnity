using System;
using System.Collections;
using System.Collections.Generic;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.UI
{
    /// <summary>Pure projection of card win-XP feedback into localized result rows.</summary>
    public readonly struct CardWinXpOverlayRow
    {
        public readonly string CardId, LocalizationKey, Skill;
        public readonly int N, Xp;
        public CardWinXpOverlayRow(string cardId, string key, string skill, int n, int xp) { CardId = cardId ?? string.Empty; LocalizationKey = key ?? string.Empty; Skill = skill ?? string.Empty; N = n; Xp = xp; }
    }

    public readonly struct CardWinXpOverlayEntry
    {
        public readonly string CardId, Skill;
        public readonly int Xp, LevelsGained;
        public readonly bool SkillUnlocked, SkillLevelUp;
        public CardWinXpOverlayEntry(string cardId, string skill, int xp, int levelsGained, bool skillUnlocked, bool skillLevelUp)
        { CardId = cardId; Skill = skill; Xp = xp; LevelsGained = levelsGained; SkillUnlocked = skillUnlocked; SkillLevelUp = skillLevelUp; }
    }

    public static class CardWinXpOverlayView
    {
        public static List<CardWinXpOverlayRow> FromResult(CardWinXpResult result)
        {
            System.Reflection.FieldInfo cardsField = typeof(CardWinXpResult).GetField("Cards");
            if (cardsField != null)
            {
                List<CardWinXpOverlayRow> perCard = FromRuntimeEntries(cardsField.GetValue(result) as IEnumerable);
                if (perCard.Count > 0) return perCard;
            }
            var rows = new List<CardWinXpOverlayRow>();
            if (result.TotalXp > 0) rows.Add(new CardWinXpOverlayRow(string.Empty, "battleresult.card_xp", string.Empty, 0, result.TotalXp));
            if (result.LevelsGained > 0) rows.Add(new CardWinXpOverlayRow(string.Empty, "battleresult.card_level_up", string.Empty, result.LevelsGained, 0));
            return rows;
        }

        private static List<CardWinXpOverlayRow> FromRuntimeEntries(IEnumerable entries)
        {
            var rows = new List<CardWinXpOverlayRow>();
            if (entries == null) return rows;
            foreach (object entry in entries)
            {
                if (entry == null) continue;
                Type type = entry.GetType();
                string cardId = Read<string>(type, entry, "CardId") ?? string.Empty;
                string skill = Read<string>(type, entry, "SkillArchetype") ?? string.Empty;
                int xp = Read<int>(type, entry, "XpGained");
                int levelBefore = Read<int>(type, entry, "LevelBefore");
                int levelAfter = Read<int>(type, entry, "LevelAfter");
                int skillLevel = Read<int>(type, entry, "SkillLevel");
                if (xp > 0) rows.Add(new CardWinXpOverlayRow(cardId, "battleresult.card_xp", skill, 0, xp));
                if (levelAfter > levelBefore) rows.Add(new CardWinXpOverlayRow(cardId, "battleresult.card_level_up", skill, levelAfter, 0));
                if (Read<bool>(type, entry, "SkillUnlocked")) rows.Add(new CardWinXpOverlayRow(cardId, "battleresult.skill_unlocked", skill, 0, 0));
                if (Read<int>(type, entry, "SkillCapAfter") > Read<int>(type, entry, "SkillCapBefore")) rows.Add(new CardWinXpOverlayRow(cardId, "battleresult.skill_level_up", skill, skillLevel, 0));
            }
            return rows;
        }

        private static T Read<T>(Type type, object value, string name)
        {
            System.Reflection.FieldInfo field = type.GetField(name);
            if (field != null) return (T)field.GetValue(value);
            System.Reflection.PropertyInfo property = type.GetProperty(name);
            return property == null ? default(T) : (T)property.GetValue(value, null);
        }

        /// <summary>Future-compatible projection for CR's per-card ApplyWinXp entries.</summary>
        public static List<CardWinXpOverlayRow> FromEntries(IEnumerable<CardWinXpOverlayEntry> entries)
        {
            var rows = new List<CardWinXpOverlayRow>();
            if (entries == null) return rows;
            foreach (CardWinXpOverlayEntry entry in entries)
            {
                if (entry.Xp > 0) rows.Add(new CardWinXpOverlayRow(entry.CardId, "battleresult.card_xp", entry.Skill, 0, entry.Xp));
                if (entry.LevelsGained > 0) rows.Add(new CardWinXpOverlayRow(entry.CardId, "battleresult.card_level_up", entry.Skill, entry.LevelsGained, 0));
                if (entry.SkillUnlocked) rows.Add(new CardWinXpOverlayRow(entry.CardId, "battleresult.skill_unlocked", entry.Skill, 0, 0));
                if (entry.SkillLevelUp) rows.Add(new CardWinXpOverlayRow(entry.CardId, "battleresult.skill_level_up", entry.Skill, 0, 0));
            }
            return rows;
        }
    }
}

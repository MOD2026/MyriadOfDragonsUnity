using System;
using System.Collections.Generic;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>MT-121: every player-visible game-content string that lives in data or code rather than in a UI presenter, with its stable StringTable key and its English text.
    /// The same list feeds the translator export (artifacts/content_strings_en.json) and the key-coverage test, so the two can never disagree.</summary>
    public static class ContentStringCatalog
    {
        public readonly struct Item
        {
            public readonly string Group, Key, English;
            public Item(string group, string key, string english) { Group = group; Key = key; English = english; }
        }

        [Serializable] private class BeatJson { public string speaker; public string text; }
        [Serializable] private class ChapterJson { public string id; public string title; public BeatJson[] beats; }
        [Serializable] private class ChapterListJson { public ChapterJson[] chapters; }
        [Serializable] private class StepJson { public string id; public string instruction; }
        [Serializable] private class StepListJson { public StepJson[] steps; }

        public static List<Item> Build()
        {
            var items = new List<Item>();

            TextAsset cardJson = Resources.Load<TextAsset>("Data/card_data");
            CardDataList cards = cardJson != null ? JsonUtility.FromJson<CardDataList>("{\"cards\":" + cardJson.text + "}") : null;      // a bare top-level array: wrapped, as CardDatabase does
            if (cards?.cards != null)
                foreach (CardData c in cards.cards) items.Add(new Item("cards.name", Card.NameKey(c.id), c.name));

            foreach (AvatarSpell s in AvatarSpell.CreateCatalog())
            {
                items.Add(new Item("spells.name", AvatarSpell.NameKey(s.Id), s.EnglishName));
                items.Add(new Item("spells.description", AvatarSpell.DescriptionKey(s.Id), s.EnglishDescription));
            }

            foreach (EmpireBuildingDefinition b in EmpireBuildingRoster.Buildings)
            {
                items.Add(new Item("buildings.name", EmpireBuildingDefinition.NameKey(b.Kind), b.EnglishName));
                items.Add(new Item("buildings.effect", EmpireBuildingDefinition.EffectKey(b.Kind), b.EnglishEffect));
            }

            foreach (EmpireExpeditionStageDefinition e in EmpireExpeditionCatalog.Stages)
            {
                items.Add(new Item("expedition.title", "expedition." + e.StageId + ".title", e.EnglishTitle));
                items.Add(new Item("expedition.description", "expedition." + e.StageId + ".desc", e.EnglishDescription));
            }

            TextAsset puzzleJson = Resources.Load<TextAsset>(TacticalPuzzleLibrary.ResourcePath);
            TacticalPuzzleDefinitionList puzzles = puzzleJson != null ? JsonUtility.FromJson<TacticalPuzzleDefinitionList>(puzzleJson.text) : null;
            if (puzzles?.puzzles != null)
                foreach (TacticalPuzzleDefinition p in puzzles.puzzles)
                {
                    items.Add(new Item("puzzles.name", TacticalPuzzleLibrary.DisplayNameKey(p.PuzzleId), p.DisplayName));
                    items.Add(new Item("puzzles.brief", TacticalPuzzleLibrary.BriefKey(p.PuzzleId), p.Brief));
                }

            TextAsset storyJson = Resources.Load<TextAsset>("Data/Story/story_chapters");
            ChapterListJson story = storyJson != null ? JsonUtility.FromJson<ChapterListJson>(storyJson.text) : null;
            if (story?.chapters != null)
                foreach (ChapterJson ch in story.chapters)
                {
                    items.Add(new Item("story.title", "story." + ch.id + ".title", ch.title));
                    for (int i = 0; ch.beats != null && i < ch.beats.Length; i++)
                    {
                        string stem = "story." + ch.id + ".beat" + (i + 1);
                        items.Add(new Item("story.text", stem + ".text", ch.beats[i].text));
                        if (!string.IsNullOrEmpty(ch.beats[i].speaker)) items.Add(new Item("story.speaker", stem + ".speaker", ch.beats[i].speaker));
                    }
                }

            TextAsset tutorialJson = Resources.Load<TextAsset>("Data/Story/tutorial_steps");
            StepListJson steps = tutorialJson != null ? JsonUtility.FromJson<StepListJson>(tutorialJson.text) : null;
            if (steps?.steps != null)
                foreach (StepJson st in steps.steps) items.Add(new Item("tutorial.instruction", "tutorial." + st.id + ".instruction", st.instruction));

            foreach (CardClass cc in Enum.GetValues(typeof(CardClass)))
                items.Add(new Item("labels.class", "class." + cc.ToString().ToLowerInvariant(), cc.ToString()));
            foreach (SkillTag tag in Enum.GetValues(typeof(SkillTag)))
                if (tag != SkillTag.None) items.Add(new Item("labels.skilltag", "skilltag." + tag.ToString().ToLowerInvariant(), tag.ToString()));

            return items;
        }
    }
}

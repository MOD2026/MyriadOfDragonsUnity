using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using UnityEngine;

namespace MyriadOfDragons.Metagame.DemoData
{
    /// <summary>
    /// CR-203: the profile a REVIEW build starts with, so a reviewer sees a mid-game save instead of a new player: Avatar 30, Chapter 10 reached (every stage of chapters 1-10 open: 273),
    /// the whole 85-card collection owned, the four starter spells owned and equipped, 100,000 Gold, 1,650 Gems and a saved 10-card deck. It carries no "DEMO DATA" marker of any kind.
    /// <see cref="Build"/> is plain data (the capture harness and tests use it); the isolating startup hook below exists only in a demo build (MOD_DEMO_DATA) and points the save
    /// system at its own folder, so a real player's save is never read or written.
    /// </summary>
    public static class DemoReviewProfile
    {
        public const int AvatarLevel = 30, ChapterReached = 10, Gold = 100000, Gems = 1650, DeckSize = 10, CardsOwned = 85;
        /// <summary>Construction Materials (not part of the signed list): without any, a reviewer with 100,000 Gold could not start a single upgrade (every step costs Materials).</summary>
        public const int Materials = 50000;
        public const string FolderName = "ReviewBuildProfile";

        /// <summary>The ten cards of the saved deck: the starter squad, so Lineup and the Deck Builder open on a full, real deck.</summary>
        public static readonly string[] DeckCardIds = { "warrior", "novice_knight", "goblin_caster", "cleric", "archer_elf", "fox", "bunny", "forest", "tribal_warrior", "undead_soldier" };
        public static readonly string[] SpellIds = { "firestorm", "mend", "war_cry", "divine_bolt" };

        /// <summary>Every card id in Resources/Data/card_data.json (read as text, so it works before any CardDatabase exists).</summary>
        public static List<string> AllCardIds()
        {
            var ids = new List<string>();
            TextAsset json = Resources.Load<TextAsset>("Data/card_data");
            if (json == null) return ids;
            foreach (Match m in Regex.Matches(json.text, @"""id""\s*:\s*""([^""]+)""")) ids.Add(m.Groups[1].Value);
            return ids;
        }

        public static PlayerProfile Build()
        {
            var p = new PlayerProfile
            {
                playerName = "Sovereign",
                level = AvatarLevel,
                avatarLevel = AvatarLevel,
                gold = Gold,
                gems = Gems,
                constructionMaterials = Materials,
                stamina = 100,
                maxStamina = 100,
                hasSeenIntro = true,
            };
            p.gateLevel = PlayerEmpireData.MinimumGateLevelForChapter(ChapterReached);
            p.castleLevel = Math.Max(PlayerEmpireData.MinimumCastleForGateLevel(p.gateLevel), 10);
            p.barracksLevel = 1;      // 10 deck slots, so the saved 10-card deck reads 10 / 10

            var stages = new List<string>(); var claimed = new List<string>();
            foreach (CampaignStageData s in CampaignMapPresenter.GetAllStagesForTests())
            {
                int dash = s.stageId.IndexOf('-');
                if (dash <= 0 || !int.TryParse(s.stageId.Substring(0, dash), out int chapter) || chapter > ChapterReached) continue;
                stages.Add(s.stageId);
                if (chapter < ChapterReached) claimed.Add(s.stageId);      // chapters 1-9 cleared, chapter 10 open
            }
            p.unlockedStageIds = stages;
            p.claimedStageRewardIds = claimed;

            List<string> cards = AllCardIds();
            p.cardCollection = new List<string>(cards);
            p.collectionSchemaVersion = CollectionSchemaRules.CurrentCollectionSchemaVersion;
            p.cardProgression = new List<CardProgressionRecord>();
            foreach (string id in cards) p.cardProgression.Add(new CardProgressionRecord { cardId = id, copyCount = 1, cardLevel = 1, evolutionStep = 0, trainingXp = 0 });

            // Closed-beta Bazaar fixture: exactly one unevolved card outside every equipped deck has a duplicate.
            // The presenter may list only the spare copy and never mutates this profile, so the retained copy remains visible.
            var equipped = new HashSet<string>(DeckCardIds, StringComparer.Ordinal);
            CardProgressionRecord tradeableDuplicate = p.cardProgression.Find(r => r != null && !equipped.Contains(r.cardId));
            if (tradeableDuplicate != null) tradeableDuplicate.copyCount = 2;

            p.activeDeckCardIds = new List<string>(DeckCardIds);
            p.ownedSpellIds = new List<string>(SpellIds);
            p.equippedSpellIds = new List<string>(SpellIds);
            p.seenChapters = new List<string> { GameBootstrap.TutorialCompletedChapterId };
            return p;
        }

#if MOD_DEMO_DATA
        /// <summary>Review build only: point the save system at its own folder before anything loads, and seed the demo profile the first time (a missing file). Progress a reviewer makes persists
        /// in that folder; deleting it restores the demo profile. The store build never compiles this, and the default save folder is never touched here.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void IsolateAndSeed()
        {
            string dir = Path.Combine(Application.persistentDataPath, FolderName);
            Directory.CreateDirectory(dir);
            SaveSystem.OverrideRootDirectoryForTests(dir);
            SaveSystem.ResetCurrentProfileForTests();
            if (!SaveSystem.Exists)
            {
                SaveSystem.Save(Build());
                SaveSystem.ResetCurrentProfileForTests();
            }
        }
#endif
    }
}

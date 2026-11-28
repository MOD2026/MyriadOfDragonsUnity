using System;
using System.Collections.Generic;
using MyriadOfDragons.Empire;
using UnityEngine;

namespace MyriadOfDragons.Metagame
{
    public enum CommandCircuitLane
    {
        Front,
        Middle,
        Back,
        Reserve,
    }

    [Serializable]
    public sealed class CommandCircuitCardPlacement
    {
        public string cardId;
        public CommandCircuitLane lane;
    }

    [Serializable]
    public sealed class CommandCircuitTrialDefinition
    {
        public SoloCircuitTrial trial;
        public string title;
        public int difficulty;
        public string enemyAvatarName;
        public CommandCircuitCardPlacement[] cards;
    }

    [Serializable]
    internal sealed class CommandCircuitTrialCollection
    {
        public CommandCircuitTrialDefinition[] trials;
    }

    /// <summary>
    /// Authored Command Circuit opponents. The JSON keeps composition and formation together so
    /// the battle handoff cannot accidentally select the right ten cards with the wrong lanes.
    /// Difficulty is descriptive trial data; balance remains an engine-simulation decision.
    /// </summary>
    public static class CommandCircuitTrials
    {
        private const string Json = @"{
  ""trials"": [
    {
      ""trial"": 0, ""title"": ""Broken Causeway"", ""difficulty"": 1, ""enemyAvatarName"": ""Causeway Warden"",
      ""cards"": [
        { ""cardId"": ""warrior"", ""lane"": 0 }, { ""cardId"": ""cyclops"", ""lane"": 0 }, { ""cardId"": ""minotaur"", ""lane"": 0 },
        { ""cardId"": ""ogre"", ""lane"": 1 }, { ""cardId"": ""forest"", ""lane"": 1 }, { ""cardId"": ""cleric"", ""lane"": 1 },
        { ""cardId"": ""archer_elf"", ""lane"": 2 }, { ""cardId"": ""fox"", ""lane"": 2 }, { ""cardId"": ""bunny"", ""lane"": 2 },
        { ""cardId"": ""goblin_shaman"", ""lane"": 3 }
      ]
    },
    {
      ""trial"": 1, ""title"": ""Silent Gardens"", ""difficulty"": 2, ""enemyAvatarName"": ""Garden Keeper"",
      ""cards"": [
        { ""cardId"": ""guardian"", ""lane"": 0 }, { ""cardId"": ""protector"", ""lane"": 0 },
        { ""cardId"": ""shaman"", ""lane"": 1 }, { ""cardId"": ""druid"", ""lane"": 1 }, { ""cardId"": ""drain"", ""lane"": 1 },
        { ""cardId"": ""ladyinlake"", ""lane"": 2 }, { ""cardId"": ""elfangel"", ""lane"": 2 },
        { ""cardId"": ""cleric"", ""lane"": 3 }, { ""cardId"": ""forest_fairy"", ""lane"": 3 }, { ""cardId"": ""medusa"", ""lane"": 3 }
      ]
    },
    {
      ""trial"": 2, ""title"": ""Forgotten Sanctum"", ""difficulty"": 3, ""enemyAvatarName"": ""Sanctum Guardian"",
      ""cards"": [
        { ""cardId"": ""guardian"", ""lane"": 0 }, { ""cardId"": ""warrior"", ""lane"": 0 },
        { ""cardId"": ""arcanemage"", ""lane"": 1 }, { ""cardId"": ""shaman"", ""lane"": 1 },
        { ""cardId"": ""witch"", ""lane"": 2 }, { ""cardId"": ""drain"", ""lane"": 2 },
        { ""cardId"": ""druid"", ""lane"": 3 }, { ""cardId"": ""forest"", ""lane"": 3 }, { ""cardId"": ""cleric"", ""lane"": 3 }, { ""cardId"": ""goblin_shaman"", ""lane"": 3 }
      ]
    }
  ]
}";

        private static readonly IReadOnlyList<CommandCircuitTrialDefinition> Definitions = Load();

        public static IReadOnlyList<CommandCircuitTrialDefinition> All => Definitions;

        public static CommandCircuitTrialDefinition For(SoloCircuitTrial trial)
        {
            foreach (CommandCircuitTrialDefinition definition in Definitions)
                if (definition != null && definition.trial == trial) return definition;
            return null;
        }

        private static IReadOnlyList<CommandCircuitTrialDefinition> Load()
        {
            CommandCircuitTrialCollection collection = JsonUtility.FromJson<CommandCircuitTrialCollection>(Json);
            return collection?.trials ?? Array.Empty<CommandCircuitTrialDefinition>();
        }
    }
}

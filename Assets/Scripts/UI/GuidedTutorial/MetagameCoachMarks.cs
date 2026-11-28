using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI.GuidedTutorial
{
    /// <summary>First-open metagame guidance. Seen state is device-only; save/profile data is untouched.</summary>
    public static class MetagameCoachMarks
    {
        private const string Prefix = "mod.coach.v1.";
        private static readonly Dictionary<string, string[]> TextKeys = new Dictionary<string, string[]>
        {
            { "lineup", new[] { "coach.lineup.place", "coach.lineup.lanes", "coach.lineup.auto", "coach.lineup.start" } },
            { "war_room", new[] { "coach.war_room.goal", "coach.war_room.tray", "coach.war_room.play" } },
            { "spell_library", new[] { "coach.spell.pick", "coach.spell.equip", "coach.spell.confirm" } },
            { "evolution", new[] { "coach.evolution.pick", "coach.evolution.evolve", "coach.evolution.confirm" } }
        };
        public static bool HasSeen(string screen) => PlayerPrefs.GetInt(Prefix + screen, 0) == 1;
        public static void MarkSeenForTests(string screen) { PlayerPrefs.SetInt(Prefix + screen, 1); PlayerPrefs.Save(); }
        public static GuidedTutorialFlow BuildFlowForTests(string screen)
        {
            if (!TextKeys.TryGetValue(screen, out string[] keys)) return null;
            string[] anchors = Anchors(screen); var steps = new List<GuidedTutorialStep>();
            foreach (string key in keys) steps.Add(new GuidedTutorialStep { Id = key, AnchorId = anchors[steps.Count], Prompt = Copy(key), Kind = TutorialStepKind.Info });
            return new GuidedTutorialFlow(steps);
        }
        public static void ClearAll() { foreach (string s in TextKeys.Keys) PlayerPrefs.DeleteKey(Prefix + s); PlayerPrefs.Save(); }

        public static GuidedTutorialOverlay ShowIfFirst(GameObject root, string screen)
        {
            if (root == null || HasSeen(screen) || !TextKeys.ContainsKey(screen)) return null;
            string[] anchors = Anchors(screen), names = Names(screen), keys = TextKeys[screen];
            for (int i = 0; i < keys.Length; i++)
            {
                RectTransform t = Find(root.transform, names[i]);
                if (t == null) t = FirstButton(root.transform, i);
                if (t == null) t = root.transform as RectTransform;
                TutorialAnchors.Register(anchors[i], t);
            }
            var steps = new List<GuidedTutorialStep>();
            foreach (string key in keys)
                steps.Add(new GuidedTutorialStep { Id = key, AnchorId = anchors[steps.Count], Prompt = Copy(key), Kind = TutorialStepKind.Info });
            PlayerPrefs.SetInt(Prefix + screen, 1); PlayerPrefs.Save();
            return GuidedTutorialOverlay.Begin(root, new GuidedTutorialFlow(steps));
        }

        private static RectTransform Find(Transform root, string token)
        { foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t is RectTransform && t.name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0) return (RectTransform)t; return null; }
        private static RectTransform FirstButton(Transform root, int i) { Button[] b = root.GetComponentsInChildren<Button>(true); return b.Length == 0 ? null : b[Mathf.Min(i, b.Length - 1)].transform as RectTransform; }
        private static string[] Anchors(string s) => s == "lineup" ? new[] { "Coach.Lineup.Card", "Coach.Lineup.Lanes", "Coach.Lineup.Auto", "Coach.Lineup.Start" } : s == "war_room" ? new[] { "Coach.WarRoom.Goal", "Coach.WarRoom.Tray", "Coach.WarRoom.Play" } : s == "spell_library" ? new[] { "Coach.Spell.Pick", "Coach.Spell.Equip", "Coach.Spell.Confirm" } : new[] { "Coach.Evolution.Card", "Coach.Evolution.Evolve", "Coach.Evolution.Confirm" };
        private static string[] Names(string s) => s == "lineup" ? new[] { "Card", "Lane", "Auto", "Start" } : s == "war_room" ? new[] { "Goal", "Tray", "Play" } : s == "spell_library" ? new[] { "Spell", "Equip", "Confirm" } : new[] { "Card", "Evolve", "Confirm" };
        private static string Copy(string k) => StringTable.T(k, k switch
        {
            "coach.lineup.place" => "Tap a card below, then tap a slot to place it", "coach.lineup.lanes" => "Front takes hits and gets +1 ATK, Middle +1 HP, Back +1 Resource per clash", "coach.lineup.auto" => "AUTO fills the best lineup for you", "coach.lineup.start" => "You need all slots filled or a full deck to start",
            "coach.war_room.goal" => "Start by reading the goal banner", "coach.war_room.tray" => "Use the tray to choose your move", "coach.war_room.play" => "Tap PLAY when your puzzle plan is ready",
            "coach.spell.pick" => "Pick a spell to inspect it", "coach.spell.equip" => "Tap EQUIP to place the spell in a loadout slot", "coach.spell.confirm" => "Tap CONFIRM LOADOUT when your choices are ready",
            "coach.evolution.pick" => "Pick a card to inspect its evolution", "coach.evolution.evolve" => "Review the next step before you spend resources", "coach.evolution.confirm" => "Confirm only when the preview is right", _ => "Continue when you are ready."
        });
    }
}

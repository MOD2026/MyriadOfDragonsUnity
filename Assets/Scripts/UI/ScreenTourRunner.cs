using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-116: the plan of the demo screen tour as plain logic (testable). The order is <see cref="ScreenTour.Order"/>. An entry is opened by (1) one of the Home presenter's own hidden hit buttons (the same mechanism
    /// <see cref="EmpireHomeRoutes"/> uses), or (2) its parent screen first and then a button on that screen whose name or label is the entry's name, or (3) the Menu hub and then such a button. An entry whose button
    /// cannot be found is skipped with a reason; nothing is invented, no presenter or navigation is changed.
    /// </summary>
    public static class ScreenTourPlan
    {
        public const string MenuHit = "HomeRail_Menu";

        /// <summary>Entries the Home presenter exposes as a hit button of their own.</summary>
        public static readonly Dictionary<string, string> HomeHits = new Dictionary<string, string>
        {
            { "Quests", "HomeRail_Quests" }, { "Guild", "HomeRail_Guild" }, { "Campaign", "HomeRail_WorldMap" }, { "Shop", "HomeRail_Shop" }, { "Avatar", "IdentityRoot" }, { "Events", "HomeEvents" },
        };

        /// <summary>Sub-pages: the screen that has to be open first.</summary>
        public static readonly Dictionary<string, string> Parents = new Dictionary<string, string>
        {
            { "GuildLanding", "Guild" }, { "GuildOffices", "Guild" }, { "GuildExpedition", "Guild" },
            { "Bazaar", "Shop" }, { "BattlePass", "Events" }, { "Story", "Campaign" },
            { "Deck", "Cards" }, { "Lineup", "Deck" }, { "SpellLoadout", "Deck" },
            { "Cargo", "Expedition" }, { "VeinRelay", "Expedition" }, { "Memory", "Expedition" }, { "CommandCircuit", "Expedition" }, { "WarRoom", "Expedition" },
        };

        /// <summary>Words that make a button unsafe to click for a tour (it would grant, spend or change something).</summary>
        private static readonly string[] Unsafe = { "buy", "purchase", "claim", "collect", "spend", "redeem", "reset", "delete", "sign", "logout", "log out", "quit", "unlock", "upgrade", "train", "start", "battle", "play" };

        public enum Kind { HomeHit, ChildOfParent, ViaMenu }

        public sealed class Step
        {
            public string Name; public Kind Kind; public string HomeButton; public string Parent;
        }

        public static List<Step> Build(IList<string> order)
        {
            var steps = new List<Step>();
            foreach (string name in order)
            {
                if (HomeHits.TryGetValue(name, out string hit)) steps.Add(new Step { Name = name, Kind = Kind.HomeHit, HomeButton = hit });
                else if (Parents.TryGetValue(name, out string parent)) steps.Add(new Step { Name = name, Kind = Kind.ChildOfParent, Parent = parent });
                else steps.Add(new Step { Name = name, Kind = Kind.ViaMenu, HomeButton = MenuHit });
            }
            return steps;
        }

        /// <summary>The chain of entries to open, outermost first, ending with the entry itself (a sub-page of a sub-page opens both parents).</summary>
        public static List<string> Chain(string name)
        {
            var chain = new List<string> { name };
            int guard = 0;
            while (Parents.TryGetValue(chain[0], out string parent) && guard++ < 6) chain.Insert(0, parent);
            return chain;
        }

        public static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            var sb = new StringBuilder();
            foreach (char c in s) if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
            return sb.ToString();
        }

        public static bool IsSafeLabel(string label)
        {
            string l = (label ?? string.Empty).ToLowerInvariant();
            foreach (string w in Unsafe) if (l.Contains(w)) return false;
            return true;
        }

        /// <summary>How well a button (its object name and its label text) matches an entry: 2 exact, 1 contains, 0 none or unsafe.</summary>
        public static int MatchScore(string entry, string buttonName, string label)
        {
            if (!IsSafeLabel(label) || !IsSafeLabel(buttonName)) return 0;
            string e = Normalize(entry), n = Normalize(buttonName), l = Normalize(label);
            if (e.Length == 0) return 0;
            if (n == e || l == e) return 2;
            return n.Contains(e) || l.Contains(e) ? 1 : 0;
        }

        /// <summary>Index of the best matching button, or -1.</summary>
        public static int BestMatch(string entry, IList<KeyValuePair<string, string>> nameAndLabel)
        {
            int best = -1, bestScore = 0;
            for (int i = 0; i < nameAndLabel.Count; i++)
            {
                int s = MatchScore(entry, nameAndLabel[i].Key, nameAndLabel[i].Value);
                if (s > bestScore) { best = i; bestScore = s; }
            }
            return best;
        }

        public static string SkipLine(string name, string reason) => "[Tour] skipped " + name + " " + reason;
        public static string DoneLine(int opened, int skipped) => "[Tour] done opened=" + opened + " skipped=" + skipped;
    }

#if MOD_DEMO_DATA
    /// <summary>CR-116: runs the tour when MOD_AUDIT_TOUR=1 (demo builds only). Clicks existing buttons only; never grants, spends or changes the save.</summary>
    public sealed class ScreenTourRunner : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (!ScreenTour.IsAuditTourRequested()) return;
            var go = new GameObject("ScreenTourRunner");
            DontDestroyOnLoad(go);
            ScreenTourRunner runner = go.AddComponent<ScreenTourRunner>();
            runner.StartCoroutine(runner.Run());
        }

        private int _opened, _skipped;
        private readonly HashSet<Button> _baseline = new HashSet<Button>();

        private static IEnumerator Settle()
        {
            for (int i = 0; i < 3; i++) yield return null;
            yield return new WaitForSecondsRealtime(1f);
        }

        private static string LabelOf(Button b)
        {
            Text t = b.GetComponentInChildren<Text>(true);
            return t != null ? t.text : string.Empty;
        }

        private static IEnumerable<Button> ActiveButtons()
        {
            foreach (Button b in FindObjectsByType<Button>(FindObjectsSortMode.None))
                if (b != null && b.gameObject.activeInHierarchy && b.interactable) yield return b;
        }

        private static bool IsBack(Button b) => b.name == "Btn_Back" || b.name == "Btn_Back_Rail";

        private void TakeBaseline()
        {
            _baseline.Clear();
            foreach (Button b in ActiveButtons()) if (IsBack(b)) _baseline.Add(b);
        }

        private List<Button> NewBackButtons()
        {
            var list = new List<Button>();
            foreach (Button b in ActiveButtons()) if (IsBack(b) && !_baseline.Contains(b)) list.Add(b);
            return list;
        }

        private IEnumerator ReturnHome(Action<bool> done)
        {
            for (int i = 0; i < 8; i++)
            {
                List<Button> back = NewBackButtons();
                if (back.Count == 0) { done(true); yield break; }
                back[back.Count - 1].onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.6f);
            }
            done(NewBackButtons().Count == 0);
        }

        private bool ClickChild(string entry)
        {
            var buttons = new List<Button>(); var keys = new List<KeyValuePair<string, string>>();
            foreach (Button b in ActiveButtons())
            {
                if (IsBack(b)) continue;
                buttons.Add(b); keys.Add(new KeyValuePair<string, string>(b.name, LabelOf(b)));
            }
            int idx = ScreenTourPlan.BestMatch(entry, keys);
            if (idx < 0) return false;
            buttons[idx].onClick.Invoke();
            return true;
        }

        private IEnumerator OpenOne(string entry, Action<string> failReason)
        {
            List<string> chain = ScreenTourPlan.Chain(entry);
            for (int i = 0; i < chain.Count; i++)
            {
                string part = chain[i];
                bool ok;
                if (ScreenTourPlan.HomeHits.TryGetValue(part, out string hit)) ok = EmpireHomeRoutes.Invoke(hit);
                else if (i == 0)
                {
                    if (!EmpireHomeRoutes.Invoke(ScreenTourPlan.MenuHit)) { failReason("no Menu button on Home"); yield break; }
                    yield return Settle();
                    ok = ClickChild(part);
                }
                else ok = ClickChild(part);
                if (!ok) { failReason(i == 0 ? "no Home button or Menu entry named " + part : "no button named " + part + " on " + chain[i - 1]); yield break; }
                if (i < chain.Count - 1) yield return Settle();
            }
            failReason(null);
        }

        public IEnumerator Run()
        {
            float waited = 0f;
            while (UnityEngine.Object.FindAnyObjectByType<HomePagePresenter>(FindObjectsInactive.Include) == null && waited < 90f)
            { waited += 0.5f; yield return new WaitForSecondsRealtime(0.5f); }
            yield return new WaitForSecondsRealtime(3f);          // the Empire / Home settles

            foreach (ScreenTourPlan.Step step in ScreenTourPlan.Build(ScreenTour.Order))
            {
                TakeBaseline();
                string reason = "unknown";
                yield return OpenOne(step.Name, r => reason = r);
                if (reason == null)
                {
                    yield return Settle();                          // UiWhiteImageAudit logs [LayoutAudit:<label>] for the new canvas in these frames
                    _opened++;
                    Debug.Log("[Tour] opened " + step.Name);
                }
                else
                {
                    _skipped++;
                    Debug.Log(ScreenTourPlan.SkipLine(step.Name, reason));
                }
                bool home = false;
                yield return ReturnHome(ok => home = ok);
                if (!home) { Debug.Log("[Tour] stopped: could not return Home after " + step.Name); break; }
            }
            Debug.Log(ScreenTourPlan.DoneLine(_opened, _skipped));
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
#endif
}

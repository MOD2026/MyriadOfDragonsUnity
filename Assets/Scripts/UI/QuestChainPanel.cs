using System;
using System.Collections.Generic;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    [Serializable]
    public sealed class QuestChainRewardData
    {
        public int gold;
        public int gems;
        public int materials;
        public int stamina;
    }

    [Serializable]
    public sealed class QuestChainTaskData
    {
        public string id;
        public string trigger;
        public int target;
        public string go;
        public QuestChainRewardData reward;
    }

    [Serializable]
    public sealed class QuestChainStageData
    {
        public int id;
        public string title;
        public QuestChainTaskData[] tasks;
        public QuestChainRewardData claim;
    }

    [Serializable]
    public sealed class QuestChainDocument
    {
        public QuestChainStageData[] stages;
    }

    /// <summary>Compact, data-driven Getting Stronger panel. It reads quest_chain.json and never creates save counters.</summary>
    public sealed class QuestChainPanel : MonoBehaviour
    {
        private const string ResourcePath = "Data/quest_chain";
        private static readonly Color Panel = new Color(0.015f, 0.025f, 0.06f, 0.94f);
        private static readonly Color Gold = new Color(0.98f, 0.84f, 0.45f, 1f);
        private static readonly Color Ivory = new Color(0.94f, 0.91f, 0.82f, 1f);
        private readonly List<Button> _goButtons = new List<Button>();
        private readonly List<Text> _progressTexts = new List<Text>();
        private readonly List<Text> _taskTexts = new List<Text>();
        private Text _title;
        private string _fullTitle, _shortTitle;
        private Text _reward;
        private Text _claimLabel;
        private Button _claim;
        private RectTransform _rootRect;
        private Button _toggle;
        private bool _expanded;
        private readonly List<GameObject> _tickerObjects = new List<GameObject>();
        private readonly List<bool> _tickerStates = new List<bool>();
        private QuestChainStageData _stage;
        private PlayerProfile _profile;
        public Action<string> OnGo;
        public Action<bool> OnExpandedChanged;

        public static QuestChainPanel Build(Transform parent, Font font)
        {
            GameObject root = new GameObject("GettingStrongerPanel", typeof(RectTransform), typeof(Image));
            root.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)root.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f); rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(40f, 48f); rt.sizeDelta = new Vector2(440f, 56f);      // CR-640: collapsed 440 wide at x 64 (the safe margin), ends x 504, so a 128 px gap to STORY (x 632); y stays in the lower band (anchor y > 900, x < 600) that FR-430 reads
            Image bg = root.GetComponent<Image>(); bg.color = Panel; bg.raycastTarget = true;
            QuestChainPanel panel = root.AddComponent<QuestChainPanel>();
            panel._rootRect = rt;
            panel.BuildView(font);
            panel._toggle = root.AddComponent<Button>();
            panel._toggle.targetGraphic = bg;
            panel._toggle.transition = Selectable.Transition.None;
            panel._toggle.onClick.AddListener(panel.ToggleExpanded);
            TouchTarget.Expand(bg);      // CR-720 (P720): outside the first-session window the collapsed chip is 56 px tall: its hit area is 88
            panel.ApplyLayout();
            return panel;
        }

        private void BuildView(Font font)
        {
            _title = MakeText("Title", font, 24, new Rect(16f, 10f, 408f, 36f), Gold, true);
            _title.resizeTextForBestFit = false; _title.fontSize = 22;      /* P2547: a fixed 22 px (the best-fit reported 10 px at design size) */ _title.horizontalOverflow = HorizontalWrapMode.Wrap; _title.verticalOverflow = VerticalWrapMode.Truncate;      // CR-640: the long heading shrinks to 18 inside the 440 plate instead of filling it
            for (int i = 0; i < 3; i++)
            {
                int captured = i;
                Text task = MakeText("Task_" + i, font, 22, new Rect(20f, 52f + i * 38f, 430f, 32f), Ivory, false);
                Button go = MakeButton("Go_" + i, font, new Rect(474f, 50f + i * 38f, 126f, 34f), StringTable.T("questchainpanel.go", "GO"), () => Go(captured));
                _taskTexts.Add(task); _progressTexts.Add(null); _goButtons.Add(go);
            }
            _reward = MakeText("RewardStrip", font, 22, new Rect(20f, 174f, 390f, 32f), Gold, false);
            _claim = MakeButton("Claim", font, new Rect(474f, 170f, 126f, 38f), StringTable.T("questchainpanel.claim", "CLAIM"), Claim);
            _claimLabel = _claim.GetComponentInChildren<Text>();
            HideUntilRefresh();
        }

        private Text MakeText(string name, Font font, int size, Rect rect, Color color, bool bold)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text)); go.transform.SetParent(transform, false);
            RectTransform rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f); rt.anchoredPosition = new Vector2(rect.x, -rect.y); rt.sizeDelta = rect.size;
            Text text = go.GetComponent<Text>(); text.font = font; text.fontSize = size; text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal; text.color = color; text.alignment = TextAnchor.MiddleLeft; text.raycastTarget = false; text.resizeTextForBestFit = true; text.resizeTextMinSize = 18; text.resizeTextMaxSize = size; text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        private Button MakeButton(string name, Font font, Rect rect, string label, UnityEngine.Events.UnityAction action)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(transform, false);
            RectTransform rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f); rt.anchoredPosition = new Vector2(rect.x, -rect.y); rt.sizeDelta = rect.size;
            Image image = go.GetComponent<Image>(); image.color = new Color(0.16f, 0.28f, 0.48f, 1f); image.raycastTarget = true;
            Button button = go.GetComponent<Button>(); button.targetGraphic = image; button.transition = Selectable.Transition.None; button.onClick.AddListener(action);
            Text text = MakeText("Label", font, 22, new Rect(8f, 0f, rect.width - 16f, rect.height), Ivory, true); text.transform.SetParent(go.transform, false); RectTransform tr = (RectTransform)text.transform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = new Vector2(8f, 0f); tr.offsetMax = new Vector2(-8f, 0f); text.alignment = TextAnchor.MiddleCenter; text.text = label;
            return button;
        }

        private void HideUntilRefresh()
        {
            gameObject.SetActive(false);
        }

        public void Refresh(PlayerProfile profile)
        {
            _profile = profile;
            if (MyriadOfDragons.UI.GuidedTutorial.Ftue.InWindow) { gameObject.SetActive(false); return; }      // CR-1567 (P1567 item 1): the quest chain is not shown inside the first session (only Play Stage 1-1 stands out); it appears after Stage 1-3
            gameObject.SetActive(true);
            QuestChainDocument document = LoadDocument();
            _stage = SelectStage(document != null ? document.stages : null, profile);
            if (_stage == null)
            {
                _title.text = StringTable.T("questchainpanel.missing_data", "Getting Stronger");
                for (int i = 0; i < _taskTexts.Count; i++) { _taskTexts[i].text = string.Empty; _goButtons[i].gameObject.SetActive(false); }
                _reward.text = string.Empty; _claim.interactable = false; return;
            }
            int completed = 0;
            if (_stage.tasks != null) for (int si = 0; si < _stage.tasks.Length; si++) if (_stage.tasks[si] != null && CounterFor(profile, _stage.tasks[si].trigger) >= _stage.tasks[si].target) completed++;
            string count = completed + "/" + (_stage.tasks == null ? 0 : _stage.tasks.Length);
            _shortTitle = StringTable.T("questchainpanel.getting_stronger", "GETTING STRONGER") + "  ·  " + count;      // CR-481: the collapsed chip is one short line (the stage title wrapped to a second line that the 36 px box cut after "SET YOUR")
            _fullTitle = StringTable.T("questchainpanel.getting_stronger", "GETTING STRONGER") + "  ·  " + (_stage.title ?? string.Empty) + "  " + count;
            _title.text = _expanded ? _fullTitle : _shortTitle;
            bool allDone = true;
            for (int i = 0; i < _taskTexts.Count; i++)
            {
                QuestChainTaskData task = _stage.tasks != null && i < _stage.tasks.Length ? _stage.tasks[i] : null;
                bool available = task != null;
                _goButtons[i].gameObject.SetActive(available);
                if (!available) { _taskTexts[i].text = string.Empty; continue; }
                int value = CounterFor(profile, task.trigger);
                bool done = value >= task.target && value >= 0;
                if (!done) allDone = false;
                _taskTexts[i].text = TaskTitle(task) + "   " + (value < 0 ? "—" : value.ToString()) + "/" + task.target;
            }
            _reward.text = StringTable.F("questchainpanel.reward", "REWARD  {0}", RewardText(_stage.claim));
            _claim.interactable = allDone;
            if (_claimLabel != null) _claimLabel.text = allDone ? StringTable.T("questchainpanel.claim", "CLAIM") : StringTable.T("questchainpanel.locked", "LOCKED");
            ApplyLayout();
        }

        private void ToggleExpanded()
        {
            _expanded = !_expanded;
            ApplyLayout();
            OnExpandedChanged?.Invoke(_expanded);
        }

        private void ApplyLayout()
        {
            if (_rootRect == null) return;
            // CR-580 (P580): inside the first-session window the collapsed chip is the written objective at the Story button's weight: 520 x 88 (the touch gate), 30 px text, a gold outline. It stays at the lower left
            // (x 40 to 560, clear of the nav from x 600) so the objective reads next to the Story entry, not under the wallet and identity at the top.
            bool big = !_expanded && MyriadOfDragons.UI.GuidedTutorial.Ftue.InWindow;
            _rootRect.sizeDelta = _expanded ? new Vector2(620f, 224f) : big ? new Vector2(520f, 88f) : new Vector2(440f, 56f);
            Outline ring = GetComponent<Outline>();
            if (big && ring == null) { ring = gameObject.AddComponent<Outline>(); ring.effectColor = new Color(1f, 0.85f, 0.35f, 1f); ring.effectDistance = new Vector2(3f, -3f); }
            if (ring != null) ring.enabled = big;
            if (_title != null && _fullTitle != null) _title.text = _expanded ? _fullTitle : _shortTitle;
            RectTransform title = _title != null ? _title.rectTransform : null;
            if (title != null)
            {
                title.anchoredPosition = big ? new Vector2(20f, -14f) : new Vector2(16f, -10f);
                title.sizeDelta = big ? new Vector2(480f, 60f) : new Vector2(_expanded ? 584f : 408f, 36f);
                _title.resizeTextMaxSize = big ? 30 : 24; _title.resizeTextMinSize = big ? 22 : 18;
            }
            for (int i = 0; i < _taskTexts.Count; i++)
            {
                bool visible = _expanded && _stage != null && _stage.tasks != null && i < _stage.tasks.Length && _stage.tasks[i] != null;
                _taskTexts[i].gameObject.SetActive(visible);
                _goButtons[i].gameObject.SetActive(visible);
            }
            if (_reward != null) _reward.gameObject.SetActive(_expanded && _stage != null);
            if (_claim != null) _claim.gameObject.SetActive(_expanded && _stage != null);
            SetTickerVisible(!_expanded);
        }

        private void SetTickerVisible(bool visible)
        {
            if (_tickerObjects.Count == 0)
            {
                Transform root = transform.root;
                string[] names = { "ChatTickerPill", "ChatTicker_0", "ChatTicker_1", "ChatTicker_2", "ChatTickerHit" };
                for (int i = 0; i < names.Length; i++)
                {
                    Transform item = root != null ? root.Find(names[i]) : null;
                    if (item != null) { _tickerObjects.Add(item.gameObject); _tickerStates.Add(item.gameObject.activeSelf); }
                }
            }
            for (int i = 0; i < _tickerObjects.Count; i++) _tickerObjects[i].SetActive(visible ? _tickerStates[i] : false);
        }

        private QuestChainDocument LoadDocument()
        {
            TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
            return asset == null ? null : JsonUtility.FromJson<QuestChainDocument>(asset.text);
        }

        private static QuestChainStageData SelectStage(QuestChainStageData[] stages, PlayerProfile profile)
        {
            if (stages == null) return null;
            for (int i = 0; i < stages.Length; i++)
            {
                QuestChainStageData stage = stages[i]; if (stage == null || stage.tasks == null) continue;
                bool complete = true; for (int t = 0; t < stage.tasks.Length; t++) if (CounterFor(profile, stage.tasks[t].trigger) < stage.tasks[t].target) complete = false;
                if (!complete) return stage;
            }
            return stages.Length > 0 ? stages[stages.Length - 1] : null;
        }

        private static int CounterFor(PlayerProfile profile, string trigger)
        {
            if (profile == null) return -1;
            switch (trigger ?? string.Empty)
            {
                case "confirm_deck": return profile.activeDeckCardIds != null && profile.activeDeckCardIds.Count > 0 ? 1 : 0;
                case "win_battle": return profile.totalWins;
                case "claim_daily_login": return profile.loginStreakIndex;
                case "save_formation": return QuestChainCounters.Get(trigger);
                case "play_battle": return QuestChainCounters.Get(trigger);
                case "open_shop": return QuestChainCounters.Get(trigger);
                case "upgrade_building":
                    int highest = Mathf.Max(
                        Mathf.Max(Mathf.Max(profile.castleLevel, profile.barracksLevel), Mathf.Max(profile.gateLevel, profile.storageLevel)),
                        Mathf.Max(Mathf.Max(profile.trainingGroundsLevel, profile.quarryLevel), profile.academyLevel));
                    return highest - 1;
                default: return -1;
            }
        }

        private static string RewardText(QuestChainRewardData reward)
        {
            if (reward == null) return string.Empty;
            List<string> parts = new List<string>(); if (reward.gold > 0) parts.Add("+" + reward.gold + " Gold"); if (reward.gems > 0) parts.Add("+" + reward.gems + " Gems"); if (reward.materials > 0) parts.Add("+" + reward.materials + " Materials"); if (reward.stamina > 0) parts.Add("+" + reward.stamina + " Stamina"); return string.Join("  ", parts.ToArray());
        }

        private static string TaskTitle(QuestChainTaskData task)
        {
            if (task == null) return string.Empty;
            string id = task.id ?? task.trigger ?? "unknown";
            string fallback;
            switch (id)
            {
                case "s1_deck": fallback = "Confirm your deck"; break;
                case "s1_form": fallback = "Save your formation"; break;
                case "s1_win": fallback = "Win a battle"; break;
                case "s2_win3": fallback = "Win battles"; break;
                case "s2_play": fallback = "Play battles"; break;
                case "s2_login": fallback = "Claim the daily login"; break;
                case "s3_up1": fallback = "Upgrade a building"; break;
                case "s3_shop": fallback = "Visit the Shop"; break;
                case "s3_win5": fallback = "Win battles"; break;
                case "s4_deck": fallback = "Confirm your deck"; break;
                case "s4_win8": fallback = "Win battles"; break;
                case "s4_up2": fallback = "Upgrade buildings"; break;
                case "s5_win12": fallback = "Win battles"; break;
                case "s5_login": fallback = "Claim the daily login"; break;
                case "s5_up3": fallback = "Upgrade buildings"; break;
                default: fallback = id.Replace('_', ' '); break;
            }
            return StringTable.T("questchain.task." + id, fallback);
        }

        private void Go(int index)
        {
            if (_stage == null || _stage.tasks == null || index < 0 || index >= _stage.tasks.Length) return;
            OnGo?.Invoke(_stage.tasks[index].go);
        }

        private void Claim()
        {
            // Reward claiming remains owned by the existing profile/reward flow; this panel only exposes the enabled state.
        }

        public static bool RowsDoNotOverlap(float panelWidth, float rowHeight, int rowCount) => panelWidth > 0f && rowHeight > 0f && rowCount >= 0 && rowHeight * rowCount <= 224f;
    }
}

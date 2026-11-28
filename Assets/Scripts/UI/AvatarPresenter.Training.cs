using System;
using MyriadOfDragons.Data;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// P2389: the Avatar summary's training panel. "Training: level N to N+1" (and "Paragon n" above level 60), the timer, and one Start / Collect button. It replaces the wins-to-next-bonus
    /// strip on this screen: a win no longer adds a level (it shortens the timer), so the level is gained here. All rules live in <see cref="AvatarTraining"/>; this only draws and calls it.
    /// </summary>
    public partial class AvatarPresenter
    {
        public const string TrainingPanelName = "TrainingPanel", TrainingButtonName = "TrainingButton";
        private Text _trainingTimerText, _trainingButtonLabel, _trainingRewardText;
        private Button _trainingButton;
        private float _trainingRefreshAt;

        private static long NowUtcMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        /// <summary>"3d 4h", "5h 20m", "12m": whole units, largest two.</summary>
        public static string FormatTrainingTime(long seconds)
        {
            if (seconds < 0) seconds = 0;
            long days = seconds / 86400, hours = seconds % 86400 / 3600, minutes = seconds % 3600 / 60;
            if (days > 0) return StringTable.F("avatarpresenter_summaryv2.time_dh", "{0}d {1}h", days, hours);
            if (hours > 0) return StringTable.F("avatarpresenter_summaryv2.time_hm", "{0}h {1}m", hours, minutes);
            return StringTable.F("avatarpresenter_summaryv2.time_m", "{0}m", Math.Max(1L, minutes));
        }

        /// <summary>The panel's timer line for the profile right now (also read by the tests).</summary>
        public static string TrainingTimerText(PlayerProfile profile, long nowUtcMs)
        {
            if (profile == null || profile.avatarLevel >= AvatarTraining.HardCap) return StringTable.T("avatarpresenter_summaryv2.training_max", "Highest level reached");
            if (!AvatarTraining.IsTraining(profile) && profile.avatarLevel >= AvatarTraining.LimitBreakLevel) return StringTable.T("avatarpresenter_summaryv2.training_limit_break", "Limit Break required");      // P2425: BS defines it, it is not built
            if (AvatarTraining.IsTraining(profile))
            {
                if (AvatarTraining.IsReady(profile, nowUtcMs))
                    return AvatarTraining.CanCollectNow(profile, nowUtcMs) ? StringTable.T("avatarpresenter_summaryv2.training_ready", "Training complete") : StringTable.T("avatarpresenter_summaryv2.training_waits_day", "Ready after UTC midnight");
                return StringTable.F("avatarpresenter_summaryv2.training_remaining", "{0} left", FormatTrainingTime(AvatarTraining.RemainingSeconds(profile, nowUtcMs)));
            }
            if (AvatarTraining.CanStart(profile, nowUtcMs) == AvatarTraining.StartStatus.DailyLimit) return StringTable.T("avatarpresenter_summaryv2.training_waits_day", "Ready after UTC midnight");
            return StringTable.F("avatarpresenter_summaryv2.training_takes", "Takes {0}", FormatTrainingTime(AvatarTraining.DurationSeconds(AvatarTraining.TargetLevel(profile))));
        }

        private void BuildTrainingPanel(Transform root, PlayerProfile profile, int level, Rect px)
        {
            Transform old = root.Find(TrainingPanelName);
            if (old != null) TransientUiDestroy.Now(old.gameObject);
            var panel = new GameObject(TrainingPanelName, typeof(RectTransform)); panel.transform.SetParent(root, false);
            Guild3D.PlaceTopLeft((RectTransform)panel.transform, 0f, 0f, 1920f, 1080f);
            bool atCap = level >= AvatarTraining.HardCap;
            string title = atCap
                ? StringTable.T("avatarpresenter_summaryv2.training_max_title", "Training: highest level")
                : StringTable.F("avatarpresenter_summaryv2.training_title", "Training: level {0} to {1}", level, level + 1);
            SvText(panel.transform, "TrainingTitle", title, px.x, px.y, 470f, 44f, 30, SvGold, true);
            _trainingTimerText = SvText(panel.transform, "TrainingTimer", string.Empty, px.x, px.y + 44f, 440f, 36f, 26, SvDim, false);
            _trainingRewardText = SvText(panel.transform, "TrainingReward", string.Empty, px.x, px.y + 82f, 460f, 30f, 22, SvGold, false);      // P2673: what COLLECT pays, shown before START (START itself costs nothing)

            var buttonGo = new GameObject(TrainingButtonName, typeof(RectTransform), typeof(Image), typeof(Button));
            buttonGo.transform.SetParent(panel.transform, false);
            Guild3D.PlaceTopLeft((RectTransform)buttonGo.transform, px.x + 470f, px.y + 52f, 230f, 52f);
            Image buttonImage = buttonGo.GetComponent<Image>(); buttonImage.color = new Color(0.20f, 0.46f, 0.26f, 1f);
            _trainingButton = buttonGo.GetComponent<Button>(); _trainingButton.targetGraphic = buttonImage;
            _trainingButton.onClick.AddListener(OnTrainingClicked);
            _trainingButtonLabel = SvText(buttonGo.transform, "Label", string.Empty, 0f, 0f, 230f, 52f, 26, Color.white, true, TextAnchor.MiddleCenter);
            RefreshTrainingPanel();
        }

        /// <summary>P2673: "Reward on collect: N Gold" for the level the running or next timer ends at (N is the same value Collect pays).</summary>
        public static string TrainingRewardText(PlayerProfile profile) => StringTable.F("avatarpresenter_summaryv2.training_reward", "Reward on collect: {0} Gold", profile == null ? 0 : LevelProgress.GoldFor(AvatarTraining.TargetLevel(profile)));

        public void RefreshTrainingForTests() => RefreshTrainingPanel();

        private void RefreshTrainingPanel()
        {
            if (_trainingTimerText == null || _trainingButton == null) return;
            PlayerProfile profile = SaveManager.SaveData; long now = NowUtcMs();
            _trainingTimerText.text = TrainingTimerText(profile, now);
            if (_trainingRewardText != null) { bool atCap = profile == null || profile.avatarLevel >= AvatarTraining.HardCap; _trainingRewardText.gameObject.SetActive(!atCap); if (!atCap) _trainingRewardText.text = TrainingRewardText(profile); }
            bool training = AvatarTraining.IsTraining(profile), ready = training && AvatarTraining.CanCollectNow(profile, now);
            bool canStart = !training && AvatarTraining.CanStart(profile, now) == AvatarTraining.StartStatus.Ok;
            _trainingButtonLabel.text = ready || training ? StringTable.T("avatarpresenter_summaryv2.training_collect", "COLLECT") : StringTable.T("avatarpresenter_summaryv2.training_start", "START");
            _trainingButton.interactable = true;      // P2667: always tappable: a blocked START names its reason in the timer line instead of staying silently grey
            _trainingButton.GetComponent<Image>().color = ready || canStart || (training && !ready) ? new Color(0.20f, 0.46f, 0.26f, 1f) : new Color(0.30f, 0.30f, 0.32f, 0.9f);
        }

        /// <summary>The Start / Collect tap. Collect: the level goes up, the profile is saved, the summary is rebuilt at the new level and the level-up popup opens over it.</summary>
        public void OnTrainingClicked()
        {
            PlayerProfile profile = SaveManager.SaveData; long now = NowUtcMs();
            if (profile == null) return;
            if (AvatarTraining.IsTraining(profile))
            {
                AvatarTraining.CollectResult collected = AvatarTraining.Collect(profile, now);
                if (!collected.Done) { RefreshTrainingPanel(); return; }
                profile.Save();
                if (_summaryRoot != null) { TransientUiDestroy.Now(_summaryRoot); _summaryRoot = null; }
                BuildSummaryV2(profile);
                if (_summaryRoot != null) LevelProgress.ShowLevelUp(_summaryRoot.transform, collected.NewLevel, () => { });
                return;
            }
            if (AvatarTraining.Start(profile, now)) profile.Save();
            RefreshTrainingPanel();
        }

        private void Update()
        {
            if (_trainingTimerText == null || Time.unscaledTime < _trainingRefreshAt) return;
            _trainingRefreshAt = Time.unscaledTime + 1f;
            RefreshTrainingPanel();
        }
    }
}

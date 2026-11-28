using System.Collections.Generic;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// P2428 (AD-80, AD-81, BS P2409): the Battle V2 HUD wiring of GameBootstrap. Everything here runs only when <see cref="V2Hud"/> is true (BattleRules.V2 and not the tutorial); with it off the legacy HUD is shown exactly as before.
    /// The decisions are plain functions in <see cref="BattleV2HudLogic"/>; this file owns the widgets and their refresh.
    /// </summary>
    public partial class GameBootstrap
    {
        /// <summary>The V2 HUD is in force: Battle V2 rules and not the tutorial (the tutorial keeps the classic HUD, its counter reads 'Clash n / 7').</summary>
        private bool V2Hud => BattleRules.V2 && !IsTutorialMatch;

        private BattleV2Timeline _v2Timeline;
        private readonly BattleV2Clock _v2Clock = new BattleV2Clock();
        private Image _v2ResourcePill, _v2DoneRing;
        private Text _v2ResourceLabel;
        private readonly bool[] _v2SpellWasReady = new bool[6];
        private readonly float[] _v2SpellPulseStart = new float[6];
        private readonly Image[] _v2SpellLock = new Image[6], _v2SpellGlow = new Image[6], _v2SpellBadge = new Image[6];
        private readonly Text[] _v2SpellBadgeText = new Text[6], _v2SpellLockText = new Text[6];      // P2510: the 24 px ember badge (the clash count) and the LOCKED word of the global-lock overlay
        private static bool _v2SpeedX2Locked;
        private Sprite _spellTooltipSpriteClassic; private Image.Type _spellTooltipTypeClassic;

        public BattleV2Timeline V2TimelineForTests => _v2Timeline;
        public Text V2ResourceLabelForTests => _v2ResourceLabel;
        public Image V2DoneRingForTests => _v2DoneRing;
        public Image[] V2SpellLockOverlaysForTests => _v2SpellLock;
        public bool V2HudForTests => V2Hud;

        /// <summary>The player has completed a battle before: a real battle on the profile (the match count) or the tutorial battle (its recorded completion). Existing facts only, no new field.</summary>
        private bool FirstBattleCompleted() => _profile != null && (_profile.totalMatches > 0 || IsTutorialCompletedRecorded(_profile));

        private void ResetV2HudForMatch() { _v2Clock.Reset(); for (int i = 0; i < _v2SpellWasReady.Length; i++) { _v2SpellWasReady[i] = false; _v2SpellPulseStart[i] = -10f; } }

        /// <summary>One refresh of the V2 HUD (after the legacy refresh of the arena): the timeline, the counters, the window state, the Resource label, the spell rail and the speed lock. With the V2 HUD off it puts the legacy widgets back.</summary>
        private void RefreshV2Hud()
        {
            if (_arenaV3 == null || _battleController == null || _arenaV3.Stage == null) return;
            bool on = V2Hud;
            if (!on)
            {
                if (_v2Timeline != null) _v2Timeline.SetVisible(false);
                if (_v2ResourcePill != null) _v2ResourcePill.gameObject.SetActive(false);
                if (_tutorialGuidedPlacement && _battleController.Phase != BattlePhase.Resolved) RefreshV2ResourceLabel(_arenaV3.Stage.parent);      // P2670: the guided first battle teaches RESOURCE, so the number must be on screen
                _arenaV3.SetLegacyTimelineVisible(true);
                _combatHud?.SetV2Hidden(false);
                _v2SpeedX2Locked = false; RestoreSpellTooltipFrame();
                if (BattleRules.V2Rules) ApplyV2SpellRail(_battleController.Phase == BattlePhase.Combat);      // P2433: the tutorial's spell rail has no cost dots: the cooldown ring and READY
                return;
            }
            Transform parent = _arenaV3.Stage.parent;
            if (_v2Timeline == null) _v2Timeline = BattleV2Timeline.Build(parent, GetDisplayFont());
            int clashes = _battleController.Phase == BattlePhase.Formation ? 0 : _battleController.TickCount;
            bool window = _battleController.Phase == BattlePhase.Combat && _battleController.IsReinforcementWindowOpen;
            bool combat = _battleController.Phase == BattlePhase.Combat;
            _arenaV3.SetLegacyTimelineVisible(false); _combatHud?.SetV2Hidden(true);
            _v2Timeline.SetVisible(combat || _battleController.Phase == BattlePhase.Formation);
            _v2Timeline.Refresh(clashes, window, _v2Clock);
            RefreshV2ResourceLabel(parent);
            ApplyV2SpellRail(combat);
            _v2SpeedX2Locked = BattleV2HudLogic.SpeedX2Locked(FirstBattleCompleted());
            if (_v2SpeedX2Locked && BattleSpeed.Multiplier != BattleSpeed.Normal) BattleSpeed.Set(BattleSpeed.Normal);
            RefreshSpeedLabel();
            if (_speedButton != null && window && _reinforcementHold.IsHolding) _speedButton.gameObject.SetActive(false);      // the speed control is hidden during a window
            UpdateV2DoneRing(_reinforcementHold.IsHolding);
        }

        /// <summary>The one label "RESOURCE current / capacity" in Formation AND Combat (the Chrome3DV1 wallet pill); no Energy anywhere in the V2 HUD.</summary>
        private void RefreshV2ResourceLabel(Transform parent)
        {
            if (_v2ResourcePill == null)
            {
                var go = new GameObject("BattleV2_ResourceLabel", typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
                Rect orb = BattleArenaV3Layout.EnergyRect; Rect r = new Rect(Mathf.Max(80f, orb.center.x - 116f), orb.center.y - 18f, 232f, 56f);      // P2658: 80 px in from the screen edge and 10 px lower, off the Avatar frame and its left ornament      // P2524: clear of the screen edge and of the Avatar plate      // P2506: never past the left screen edge (it was 130 px either side of the orb: x -65 at the left edge, over the Commander plate)
                BattleArenaV3View.SetCanvasRect((RectTransform)go.transform, r);
                _v2ResourcePill = go.GetComponent<Image>(); _v2ResourcePill.raycastTarget = false;
                Sprite wallet = Resources.Load<Sprite>("UI/Chrome3DV1/pieces/Wallet_Pill_Normal");
                _v2ResourcePill.sprite = wallet != null ? wallet : ArcaneUiSprites.Disc(); _v2ResourcePill.color = wallet != null ? Color.white : new Color(0.04f, 0.06f, 0.1f, 0.8f); _v2ResourcePill.preserveAspect = false;
                _v2ResourceLabel = CreateText(go.transform, string.Empty, 26, new Color(1f, 0.93f, 0.7f), GetDisplayFont());
                _v2ResourceLabel.fontStyle = FontStyle.Bold; _v2ResourceLabel.alignment = TextAnchor.MiddleCenter; _v2ResourceLabel.raycastTarget = false;
                _v2ResourceLabel.horizontalOverflow = HorizontalWrapMode.Wrap; _v2ResourceLabel.verticalOverflow = VerticalWrapMode.Truncate; _v2ResourceLabel.resizeTextForBestFit = true; _v2ResourceLabel.resizeTextMinSize = 16; _v2ResourceLabel.resizeTextMaxSize = 26; StretchFull(_v2ResourceLabel.rectTransform);      // P2506: fit inside the pill, never overflow
                ((RectTransform)_v2ResourceLabel.transform).offsetMin = new Vector2(14f, 4f); ((RectTransform)_v2ResourceLabel.transform).offsetMax = new Vector2(-14f, -4f);
            }
            _v2ResourcePill.gameObject.SetActive(true);
            {      // P2671: a guided first battle shows the plain blue plate: the wallet pill's hexagon end-badge is not explained there (and the text ran over it)
                Sprite plain = _tutorialGuidedPlacement ? Resources.Load<Sprite>("UI/Chrome3DV1/pieces/Back_Normal") : Resources.Load<Sprite>("UI/Chrome3DV1/pieces/Wallet_Pill_Normal");
                if (plain != null && _v2ResourcePill.sprite != plain) _v2ResourcePill.sprite = plain;
                var lr = (RectTransform)_v2ResourceLabel.transform; float inset = _tutorialGuidedPlacement ? 30f : 14f; if (_tutorialGuidedPlacement) { _v2ResourceLabel.horizontalOverflow = HorizontalWrapMode.Overflow; _v2ResourceLabel.resizeTextForBestFit = false; _v2ResourceLabel.fontSize = 18; } else { _v2ResourceLabel.horizontalOverflow = HorizontalWrapMode.Wrap; _v2ResourceLabel.resizeTextForBestFit = true; } lr.offsetMin = new Vector2(inset, 4f); lr.offsetMax = new Vector2(-inset, -4f);      // the plate's pointed ends are ornament: the text stays inside the blue field
            }
            PlayerBattleState ps = _battleController.PlayerState;
            _v2ResourceLabel.text = BattleV2HudLogic.ResourceText(ps.Resource, ps.ResourceCap);
        }

        /// <summary>The spell rail under V2: no Energy cost dots, a radial COOLDOWN ring with the seconds left, a READY glow (and a brief pulse when a spell becomes ready), and a restrained lock overlay for the global lock (one spell per clash) that is a flat dim
        /// disc with a padlock, never a ring. Art: the SpellObjects3DV1 icons (already bound by the legacy pass); the ring, glow and overlay are tinted discs where the kit has no piece.</summary>
        private void ApplyV2SpellRail(bool inCombat)
        {
            int sockets = BattleArenaV3Layout.Phone != null ? Mathf.Max(BattleArenaV3Layout.SpellSocketCount, BattleArenaV3Layout.Phone.SpellCount) : BattleArenaV3Layout.SpellSocketCount;
            for (int s = 0; s < sockets && s < 6; s++)
            {
                if (_arenaV3.SpellIcons[s] == null) continue;
                bool has = s < _battleController.Spellbook.Count;
                for (int pi = 0; pi < 5; pi++) if (_arenaV3.SpellPips[s, pi] != null) _arenaV3.SpellPips[s, pi].enabled = false;      // no Energy cost dots
                EnsureV2SpellOverlays(s);
                if (!has) { _v2SpellLock[s].enabled = false; _v2SpellLock[s].transform.GetChild(0).gameObject.SetActive(false); _v2SpellGlow[s].enabled = false; _v2SpellWasReady[s] = false; if (_v2SpellBadge[s] != null) _v2SpellBadge[s].gameObject.SetActive(false); if (_v2SpellLockText[s] != null) _v2SpellLockText[s].gameObject.SetActive(false); continue; }
                AvatarSpell sp = _battleController.Spellbook[s];
                bool cooling = inCombat && !sp.IsOffCooldown;
                bool globalLock = inCombat && !cooling && _battleController.PlayerCastThisTick;
                bool ready = inCombat && !cooling && !globalLock && SpellAffordability.IsCastable(sp, _battleController.Energy, _battleController.TickCount);
                _arenaV3.SpellLabels[s].text = cooling ? (V2Hud ? BattleV2HudLogic.RemainingSecondsText(sp) : sp.CooldownRemaining.ToString()) : string.Empty;      // seconds in the main game, clashes in the tutorial
                _arenaV3.SpellSweep[s].enabled = cooling; _arenaV3.SpellSweep[s].fillAmount = BattleV2HudLogic.CooldownFill(sp);
                _arenaV3.SpellRing[s].enabled = cooling; _arenaV3.SpellRing[s].fillAmount = _arenaV3.SpellSweep[s].fillAmount;
                _v2SpellLock[s].enabled = globalLock; _v2SpellLock[s].transform.GetChild(0).gameObject.SetActive(globalLock);
                if (_v2SpellLockText[s] != null) _v2SpellLockText[s].gameObject.SetActive(globalLock);      // P2510: the grey overlay says LOCKED
                if (_v2SpellBadge[s] != null)
                {      // P2510: the 24 px ember badge: the clash count while the spell cools down, a lit ember when it is ready, nothing in Formation
                    bool showBadge = inCombat && (cooling || ready);
                    _v2SpellBadge[s].gameObject.SetActive(showBadge);
                    if (showBadge) { _v2SpellBadge[s].color = ready ? new Color(1f, 0.66f, 0.22f, 1f) : new Color(0.42f, 0.2f, 0.1f, 0.95f); _v2SpellBadgeText[s].text = cooling ? sp.CooldownRemaining.ToString() : string.Empty; }
                }
                _v2SpellGlow[s].enabled = ready && _armedSpellIndex != s; _v2SpellGlow[s].color = new Color(0.5f, 0.88f, 1f, 0.38f);
                if (ready && !_v2SpellWasReady[s] && inCombat && _battleController.TickCount > 0) _v2SpellPulseStart[s] = Time.unscaledTime;      // a brief pulse when it becomes ready
                _v2SpellWasReady[s] = ready;
                _arenaV3.SpellIcons[s].color = ready || !inCombat ? Color.white : globalLock ? new Color(1f, 1f, 1f, 0.7f) : new Color(1f, 1f, 1f, 0.55f);
            }
        }

        private void EnsureV2SpellOverlays(int s)
        {
            if (_v2SpellLock[s] != null) return;
            Transform host = _arenaV3.SpellIcons[s].transform;
            var glow = new GameObject("V2ReadyGlow_" + s, typeof(RectTransform), typeof(Image)); glow.transform.SetParent(host, false); StretchFull((RectTransform)glow.transform);
            ((RectTransform)glow.transform).offsetMin = new Vector2(-10f, -10f); ((RectTransform)glow.transform).offsetMax = new Vector2(10f, 10f);
            _v2SpellGlow[s] = glow.GetComponent<Image>(); _v2SpellGlow[s].sprite = CombatFx.Glow(); _v2SpellGlow[s].raycastTarget = false; _v2SpellGlow[s].enabled = false; glow.transform.SetAsFirstSibling();
            var lockGo = new GameObject("V2GlobalLock_" + s, typeof(RectTransform), typeof(Image)); lockGo.transform.SetParent(host, false); StretchFull((RectTransform)lockGo.transform);
            _v2SpellLock[s] = lockGo.GetComponent<Image>(); _v2SpellLock[s].sprite = ArcaneUiSprites.Disc(); _v2SpellLock[s].color = new Color(0.03f, 0.04f, 0.07f, 0.52f); _v2SpellLock[s].raycastTarget = false; _v2SpellLock[s].enabled = false;
            var pad = new GameObject("Padlock", typeof(RectTransform), typeof(Image)); pad.transform.SetParent(lockGo.transform, false);
            var pr = (RectTransform)pad.transform; pr.anchorMin = new Vector2(0.28f, 0.28f); pr.anchorMax = new Vector2(0.72f, 0.72f); pr.offsetMin = pr.offsetMax = Vector2.zero;
            Image pi = pad.GetComponent<Image>(); pi.sprite = Resources.Load<Sprite>("UI/ActivitiesHub3DV1/pieces/Icon_Lock"); pi.preserveAspect = true; pi.raycastTarget = false; pi.color = new Color(1f, 1f, 1f, 0.8f); pad.SetActive(false);
            // P2510: the word LOCKED under the padlock (fits the tile: best-fit, wrap, never overflow)
            Text lockWord = CreateText(lockGo.transform, StringTable.T("battle.v2.locked", "LOCKED"), 16, new Color(0.85f, 0.88f, 0.95f, 0.95f), GetDisplayFont());
            lockWord.fontStyle = FontStyle.Bold; lockWord.alignment = TextAnchor.LowerCenter; lockWord.raycastTarget = false; lockWord.horizontalOverflow = HorizontalWrapMode.Wrap; lockWord.verticalOverflow = VerticalWrapMode.Truncate; lockWord.resizeTextForBestFit = true; lockWord.resizeTextMinSize = 10; lockWord.resizeTextMaxSize = 16;
            var lwr = lockWord.rectTransform; lwr.anchorMin = new Vector2(0f, 0f); lwr.anchorMax = new Vector2(1f, 0.3f); lwr.offsetMin = new Vector2(2f, 2f); lwr.offsetMax = new Vector2(-2f, 0f); lockWord.gameObject.SetActive(false); _v2SpellLockText[s] = lockWord;
            // P2510: the 24 px ember badge at the top right corner of the icon (procedural: a disc with the clash count; no piece in the kit)
            var badgeGo = new GameObject("V2EmberBadge_" + s, typeof(RectTransform), typeof(Image)); badgeGo.transform.SetParent(host, false);
            var br = (RectTransform)badgeGo.transform; br.anchorMin = br.anchorMax = new Vector2(1f, 1f); br.pivot = new Vector2(0.5f, 0.5f); br.sizeDelta = new Vector2(24f, 24f); br.anchoredPosition = new Vector2(-6f, -6f);
            Image badge = badgeGo.GetComponent<Image>(); badge.sprite = ArcaneUiSprites.Disc(); badge.raycastTarget = false; _v2SpellBadge[s] = badge;
            Text badgeText = CreateText(badgeGo.transform, string.Empty, 14, new Color(1f, 0.95f, 0.8f), GetDisplayFont());
            badgeText.fontStyle = FontStyle.Bold; badgeText.alignment = TextAnchor.MiddleCenter; badgeText.raycastTarget = false; badgeText.horizontalOverflow = HorizontalWrapMode.Wrap; badgeText.verticalOverflow = VerticalWrapMode.Truncate; badgeText.resizeTextForBestFit = true; badgeText.resizeTextMinSize = 9; badgeText.resizeTextMaxSize = 14; StretchFull(badgeText.rectTransform);
            _v2SpellBadgeText[s] = badgeText; badgeGo.SetActive(false);
        }

        /// <summary>Called from Update: the ready pulse (a short, small scale swell of the icon). Reduced Motion shows none.</summary>
        private void PulseV2SpellReady()
        {
            if (_arenaV3 == null || !V2Hud || MotionPolicy.ReduceMotion) return;
            for (int s = 0; s < _v2SpellPulseStart.Length; s++)
            {
                if (_arenaV3.SpellIcons[s] == null) continue;
                float t = Time.unscaledTime - _v2SpellPulseStart[s];
                float scale = t >= 0f && t < 0.6f ? 1f + 0.16f * Mathf.Sin(Mathf.PI * t / 0.6f) : 1f;
                _arenaV3.SpellIcons[s].rectTransform.localScale = new Vector3(scale, scale, 1f);
            }
        }

        /// <summary>The 10 s timeout ring around DONE: it drains and fades as the safety timeout runs out.</summary>
        private void UpdateV2DoneRing(bool holding)
        {
            if (_doneButton == null) return;
            if (_v2DoneRing == null)
            {
                var go = new GameObject("V2DoneRing", typeof(RectTransform), typeof(Image)); go.transform.SetParent(_doneButton.transform, false); StretchFull((RectTransform)go.transform);
                ((RectTransform)go.transform).offsetMin = new Vector2(-10f, -10f); ((RectTransform)go.transform).offsetMax = new Vector2(10f, 10f);
                _v2DoneRing = go.GetComponent<Image>(); _v2DoneRing.sprite = CombatFx.Ring(); _v2DoneRing.type = Image.Type.Filled; _v2DoneRing.fillMethod = Image.FillMethod.Radial360; _v2DoneRing.fillOrigin = (int)Image.Origin360.Top; _v2DoneRing.fillClockwise = false; _v2DoneRing.raycastTarget = false;
            }
            bool show = holding && V2Hud;
            _v2DoneRing.enabled = show;
            if (!show) return;
            float elapsed = _reinforcementHold.ElapsedSeconds;
            _v2DoneRing.fillAmount = BattleV2HudLogic.DoneRingFill(elapsed, ReinforcementHold.SafetyTimeoutSeconds);
            _v2DoneRing.color = new Color(1f, 0.85f, 0.4f, BattleV2HudLogic.DoneRingAlpha(elapsed, ReinforcementHold.SafetyTimeoutSeconds));
        }

        /// <summary>The Chrome3DV1 tooltip frame for the V2 spell tooltip (the classic gradient is restored when V2 is off).</summary>
        private void ApplyV2SpellTooltipFrame()
        {
            if (_spellTooltip == null) return;
            Image bg = _spellTooltip.GetComponent<Image>(); if (bg == null) return;
            if (_spellTooltipSpriteClassic == null) { _spellTooltipSpriteClassic = bg.sprite; _spellTooltipTypeClassic = bg.type; }
            Sprite frame = Resources.Load<Sprite>("UI/Chrome3DV1/pieces/Tooltip_Frame");
            if (frame != null) { bg.sprite = frame; bg.type = Image.Type.Simple; bg.preserveAspect = false; bg.color = Color.white; }
        }

        private void RestoreSpellTooltipFrame()
        {
            if (_spellTooltip == null || _spellTooltipSpriteClassic == null) return;
            Image bg = _spellTooltip.GetComponent<Image>(); if (bg == null) return;
            bg.sprite = _spellTooltipSpriteClassic; bg.type = _spellTooltipTypeClassic;
        }

        /// <summary>The reject text of a refused cast: the classic sentence, except that a spell still cooling down says its seconds under V2 (the Energy sentence cannot arise there).</summary>
        public static string V2RejectText(AvatarSpell spell, SpellAffordability.SpellCastRejectReason reason, int energy)
        {
            if (BattleRules.V2 && spell != null && reason == SpellAffordability.SpellCastRejectReason.OnCooldown)
                return StringTable.F("battle.v2.cooling_seconds", "{0} is cooling down - {1} seconds left.", spell.Name, BattleV2HudLogic.CooldownSeconds(spell.CooldownRemaining));
            return SpellAffordability.DescribeRejectReason(spell, reason, energy);
        }

        /// <summary>The V2 tooltip: name, effect, the cooldown in seconds, the target, Ready or Cooling Down. No Energy.</summary>
        private string V2SpellTooltipContent(AvatarSpell spell)
        {
            string effect = spell.Description ?? string.Empty;
            int lineEnd = effect.IndexOf('\n'); if (lineEnd > 0) effect = effect.Substring(0, lineEnd);
            string target = SpellTargetsFriendlyLane(spell.Effect) ? StringTable.T("battle.ui.spell_tip_target_friendly", "Target: one of your lanes") : StringTable.T("battle.ui.spell_tip_target_enemy", "Target: an enemy lane");
            ApplyV2SpellTooltipFrame();
            return BattleV2HudLogic.SpellTooltip(spell, effect, target);
        }
    }
}

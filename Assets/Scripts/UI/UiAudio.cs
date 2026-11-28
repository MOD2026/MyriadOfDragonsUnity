using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-216: the game audio (AN-31 files under Resources/Audio/UI). Plain, testable rules (<see cref="SoundFor"/>, <see cref="ThemeTargets"/>, <see cref="Fade"/>); the MonoBehaviour only owns the
    /// AudioSources and the per-frame tick. One shared place hooks every button: on pointer release the Button under the pointer gets Click / Back / Toggle / Confirm / Claim / Purchase by its name, or Error when
    /// it is not interactable. The HOME_THEME loop plays outside a battle and fades to the Battle theme (and back) by the battle canvas state. Volumes follow Settings (Music, Effects, the Audio switch).</summary>
    public sealed class AudioService : MonoBehaviour
    {
        public const string ClipRoot = "Audio/UI/", HomeThemeClip = "HOME_THEME_90s_loop";
        private const float FadeSeconds = 1.5f;

        private static AudioService _instance;
        private static float _battleDuckUntil;
        private AudioSource _sfx, _home, _amb, _idle; private string _ambName;
        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private readonly List<RaycastResult> _hits = new List<RaycastResult>();

        // ---- plain rules --------------------------------------------------------------------------------------------------------------------------
        /// <summary>The UI sound for a control name (case-insensitive); the order matters: Back before Confirm, Toggle before Click.</summary>
        public static string SoundFor(string controlName)
        {
            string n = (controlName ?? string.Empty).ToLowerInvariant();
            if (n.Contains("back") || n.Contains("close") || n.Contains("cancel")) return "UI_Back";
            if (n.Contains("toggle")) return "UI_Toggle";
            if (n.Contains("claim")) return "UI_Claim";
            if (n.Contains("buy") || n.Contains("purchase")) return "UI_Purchase";
            if (n.Contains("confirm") || n.Contains("donate") || n.Contains("continue") || n.Contains("request") || n.Contains("equip")) return "UI_Confirm";
            return "UI_Click";
        }

        /// <summary>Target volumes (home theme, battle theme) for a state: the home theme outside a battle, the battle theme inside one; each scaled by the Music setting.</summary>
        public static (float home, float battle) ThemeTargets(bool inBattle, float music) => inBattle ? (0f, music) : (music, 0f);

        public static float Fade(float current, float target, float dt) => Mathf.MoveTowards(current, target, dt / FadeSeconds);

        // ---- CR-306: Battle V4 audio (CANDIDATE files under Resources/Audio/Battle4; swap a file of the same name, no code change) ----------------------------
        public const string BattleRoot = "Audio/Battle4/";
        private static readonly string[] AmbienceByChapter = { "Battle4_Amb_Ch03_GateWind", "Battle4_Amb_Ch04_EmberForge", "Battle4_Amb_Ch05_SeaWallSurf", "Battle4_Amb_Ch06_MountainWind", "Battle4_Amb_Ch07_InnerGateHum", "Battle4_Amb_Ch08_Storm", "Battle4_Amb_Ch09_CitadelHall", "Battle4_Amb_Ch10_ThroneHall" };
        /// <summary>The ambience loop of a chapter (3-10), or null for the others.</summary>
        public static string AmbienceClipFor(int chapter) => chapter >= 3 && chapter <= 10 ? AmbienceByChapter[chapter - 3] : null;
        /// <summary>Ambience volume: under the Music slider, lower still while a dialogue line is on screen (ducked).</summary>
        public static float AmbienceTarget(float music, bool underDialogue) => music * (underDialogue ? 0.3f : 0.55f);
        /// <summary>The placement thud: one of three, by a roll 0..2.</summary>
        public static string PlaceClip(int roll) => "Battle4_Place_" + (1 + Mathf.Abs(roll) % 3);
        /// <summary>The spell cast by school (Andras / Ktini / Pnevmas), one of three variants.</summary>
        public static string CastClip(MyriadOfDragons.Battle.SpellSchool school, int roll) => "Battle4_Cast_" + school + "_" + (1 + Mathf.Abs(roll) % 3);
        public static string HitClip(bool heavy) => heavy ? "Battle4_Hit_Heavy" : "Battle4_Hit_Light";
        /// <summary>The reinforcement horn on clash 4 and 8; null on any other clash.</summary>
        public static string HornClip(int clash) => clash == 4 ? "Battle4_Horn_Clash4" : clash == 8 ? "Battle4_Horn_Clash8" : null;
        /// <summary>The clash sting: win when the enemy avatar took more than the player's, lose when the reverse, none when level.</summary>
        public static string ClashStingClip(int damageToEnemy, int damageToPlayer) => damageToEnemy > damageToPlayer ? "Battle4_Clash_Win" : damageToPlayer > damageToEnemy ? "Battle4_Clash_Lose" : null;

        private static int _storyChapter, _battleChapter; private static bool _storyActive;
        /// <summary>The Story screen is up for a chapter's sequence (0 or less = it ended).</summary>
        public static void SetStoryChapter(int chapter) { _storyChapter = chapter; _storyActive = chapter > 0; }
        public static void SetBattleChapter(int chapter) => _battleChapter = chapter;
        public static void RollPlaceSound() => PlayUi(PlaceClip(Random.Range(0, 3)));
        public static void RollCastSound(MyriadOfDragons.Battle.SpellSchool school) => PlayUi(CastClip(school, Random.Range(0, 3)));

        // ---- CR-321: Packs4 audio (CANDIDATE files under Resources/Audio/Packs4; swap a file of the same name, no code change) ----------------------------
        public const string PacksRoot = "Audio/Packs4/";
        /// <summary>The pack reveal sting by the card's star rarity: 1 common, 2 uncommon, 3-4 rare, 5-6 five-star, 7 seven-star.</summary>
        public static string RevealClip(int rarity) => rarity >= 7 ? "Packs4_Reveal_5_7Star" : rarity >= 5 ? "Packs4_Reveal_4_5Star" : rarity >= 3 ? "Packs4_Reveal_3_Rare" : rarity == 2 ? "Packs4_Reveal_2_Uncommon" : "Packs4_Reveal_1_Common";
        /// <summary>The daily-login chime of a streak day 1-7 (clamped).</summary>
        public static string LoginClip(int day) => "Packs4_Login_Day" + Mathf.Clamp(day, 1, 7);
        public static readonly string[] ApprovedUiGapClips =
        {
            "UI_VictorySting", "UI_Reveal_6Star", "UI_Reveal_7Star", "UI_StageClear",
            "UI_PopupOpen", "UI_PopupClose", "UI_TapTick", "UI_WarRoom_Clack_1",
            "UI_WarRoom_Clack_2", "UI_WarRoom_Open"
        };

        public static void PlayReveal(int rarity)
        {
            PlayUi("Packs4_CardFlip");
            if (rarity >= 7) PlayUi("UI_Reveal_7Star");
            else if (rarity == 6) PlayUi("UI_Reveal_6Star");
            else PlayUi(RevealClip(rarity));
        }
        public static void PlayVictorySting() => PlayUi("UI_VictorySting");
        public static void PlayStageClear() => PlayUi("UI_StageClear");
        public static void PlayPopupOpen() => PlayUi("UI_PopupOpen");
        public static void PlayPopupClose() => PlayUi("UI_PopupClose");
        public static void PlayTapTick() => PlayUi("UI_TapTick");
        public static void PlayWarRoomOpen() => PlayUi("UI_WarRoom_Open");
        public static void PlayWarRoomClack(int variant) => PlayUi(variant == 2 ? "UI_WarRoom_Clack_2" : "UI_WarRoom_Clack_1");
        public static float HomeIdleTarget(float music) => music * 0.3f;

        // ---- API ----------------------------------------------------------------------------------------------------------------------------------
        public static void PlayUi(string name)
        {
            if (_instance == null || _instance._sfx == null) return;
            AudioClip c = _instance.Clip(name);
            if (c != null) _instance._sfx.PlayOneShot(c, AudioLevels.Effects);
        }

        public static void PlayBattleClip(string name)
        {
            if (_instance == null || _instance._sfx == null) return;
            AudioClip c = _instance.Clip(name);
            if (c != null) _instance._sfx.PlayOneShot(c, AudioLevels.Effects);
        }

        public static void PlayCombatClip(string name)
        {
            if (_instance == null || _instance._sfx == null) return;
            AudioClip c = Resources.Load<AudioClip>("Audio/Combat/" + name);
            if (c != null) _instance._sfx.PlayOneShot(c, AudioLevels.Effects);
        }

        public static void DuckBattleMusic(float seconds)
        {
            _battleDuckUntil = Mathf.Max(_battleDuckUntil, Time.unscaledTime + Mathf.Max(0f, seconds));
        }

        public static void ClearBattleDuck() { _battleDuckUntil = 0f; }

        public static void PlayHomeTheme()
        {
            if (_instance == null || _instance._home == null || _instance._home.isPlaying) return;
            _instance._home.Play();
        }

        private AudioClip Clip(string name)
        {
            if (!_clips.TryGetValue(name, out AudioClip c)) _clips[name] = c = Resources.Load<AudioClip>((name.StartsWith("Battle4_") ? BattleRoot : name.StartsWith("Packs4_") ? PacksRoot : ClipRoot) + name);
            return c;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (_instance != null) return;
            var go = new GameObject("AudioService");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<AudioService>();
        }

        private void Awake()
        {
            _sfx = gameObject.AddComponent<AudioSource>(); _sfx.playOnAwake = false; _sfx.spatialBlend = 0f;
            _home = gameObject.AddComponent<AudioSource>(); _home.playOnAwake = false; _home.spatialBlend = 0f; _home.loop = true; _home.volume = 0f;
            _amb = gameObject.AddComponent<AudioSource>(); _amb.playOnAwake = false; _amb.spatialBlend = 0f; _amb.loop = true; _amb.volume = 0f;
            _idle = gameObject.AddComponent<AudioSource>(); _idle.playOnAwake = false; _idle.spatialBlend = 0f; _idle.loop = true; _idle.volume = 0f; _idle.clip = Resources.Load<AudioClip>(PacksRoot + "Packs4_Amb_HomeIdle");
            _home.clip = Resources.Load<AudioClip>(ClipRoot + HomeThemeClip);
            try { AudioLevels.Apply(); } catch (System.Exception) { /* the save is not loaded yet: Settings applies it when opened */ }
            if (_home.clip != null) _home.Play();
        }

        private void Update()
        {
            ClickHook();
            bool inBattle = GameBootstrap.Instance != null && GameBootstrap.Instance.BattleCanvasVisibleForTests;
            (float homeT, float battleT) = ThemeTargets(inBattle, AudioLevels.Music);
            if (Time.unscaledTime < _battleDuckUntil) battleT *= 0.707946f; // -3 dB for the 300 ms impact window
            if (_home != null) _home.volume = Fade(_home.volume, homeT, Time.unscaledDeltaTime);
            AudioSource battle = GameBootstrap.Instance != null ? GameBootstrap.Instance.MusicSourceForTests : null;
            if (battle != null) battle.volume = Fade(battle.volume, battleT, Time.unscaledDeltaTime);
            AmbienceTick(inBattle);
            if (_idle != null && _idle.clip != null)      // CR-321: the Home idle loop, low, only while the Home page is on screen
            {
                GameObject hp = GameObject.Find("HomePageCanvas"); bool onHome = hp != null && hp.activeInHierarchy && !inBattle && !_storyActive;
                _idle.volume = Fade(_idle.volume, onHome ? HomeIdleTarget(AudioLevels.Music) : 0f, Time.unscaledDeltaTime);
                if (_idle.volume > 0.001f && !_idle.isPlaying) _idle.Play(); else if (_idle.volume <= 0.001f && _idle.isPlaying) _idle.Stop();
            }
        }

        /// <summary>CR-306: the chapter ambience (chapters 3-10) loops under the Story and the Battle screens; it fades out before a different loop fades in, follows the Music slider and mute, and is ducked while Story dialogue is up.</summary>
        private void AmbienceTick(bool inBattle)
        {
            if (_amb == null) return;
            int ch = _storyActive ? _storyChapter : inBattle ? _battleChapter : 0;
            string want = AmbienceClipFor(ch);
            if (_ambName != want)
            {
                _amb.volume = Fade(_amb.volume, 0f, Time.unscaledDeltaTime);
                if (_amb.volume > 0.001f) return;
                _ambName = want; _amb.Stop(); _amb.clip = want != null ? Clip(want) : null;
                if (_amb.clip != null) _amb.Play();
                return;
            }
            _amb.volume = Fade(_amb.volume, want != null ? AmbienceTarget(AudioLevels.Music, _storyActive) : 0f, Time.unscaledDeltaTime);
        }

        /// <summary>A small tap_ripple under the pointer, on the button's root canvas (Reduced Motion plays nothing: the player returns null).</summary>
        private static void TapRipple(Button b, Vector2 screen)
        {
            Canvas root = b.GetComponentInParent<Canvas>();
            if (root != null) root = root.rootCanvas;
            if (root == null) return;
            var rt = (RectTransform)root.transform;
            Camera cam = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screen, cam, out Vector2 local)) return;
            An7bPlayer.PlayOnce(root.transform, local, new Vector2(150f, 84f), An7bEffects.TapRipple, 0.8f);
        }

        private void ClickHook()
        {
            bool released = Input.GetMouseButtonUp(0) || (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Ended);
            if (!released || EventSystem.current == null) return;
            var ped = new PointerEventData(EventSystem.current) { position = Input.touchCount > 0 ? (Vector2)Input.GetTouch(0).position : (Vector2)Input.mousePosition };
            _hits.Clear();
            EventSystem.current.RaycastAll(ped, _hits);
            if (_hits.Count == 0) return;
            Button b = _hits[0].gameObject.GetComponentInParent<Button>();
            if (b == null) return;
            UiSound over = b.GetComponent<UiSound>();      // CR-306: a button may carry its own sound (UNDO / CONFIRM)
            string clip = b.IsInteractable() ? (over != null && !string.IsNullOrEmpty(over.Clip) ? over.Clip : SoundFor(b.name)) : "UI_Error";
            // WH-226: the approved tap tick replaces the generic click, while named/custom
            // button sounds retain their existing routing.
            if (b.IsInteractable() && over == null && clip == "UI_Click") PlayTapTick();
            else PlayUi(clip);
            if (b.IsInteractable()) TapRipple(b, ped.position);      // CR-229 (1): the AN-7B tap ripple where the Click sound plays
        }
    }

    /// <summary>CR-306: names the sound a button plays when released (instead of the one derived from its name).</summary>
    public sealed class UiSound : MonoBehaviour { public string Clip; }

    /// <summary>Kept for the existing one-line calls: the reward sting (default Claim) and the named moments.</summary>
    public static class UiAudio
    {
        public static void PlaySting() => AudioService.PlayUi("UI_Claim");
        public static void PlayLevelUp() => AudioService.PlayUi("UI_LevelUp");
    }
}

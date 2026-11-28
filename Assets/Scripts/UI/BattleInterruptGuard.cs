using System;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>The few key-value calls the guard needs (PlayerPrefs in the game, a dictionary in tests).</summary>
    public interface IInterruptStore
    {
        string Get(string key);
        void Set(string key, string value);
        void Delete(string key);
    }

    public sealed class PlayerPrefsInterruptStore : IInterruptStore
    {
        public string Get(string key) => PlayerPrefs.GetString(key, string.Empty);
        public void Set(string key, string value) { PlayerPrefs.SetString(key, value); PlayerPrefs.Save(); }
        public void Delete(string key) { PlayerPrefs.DeleteKey(key); PlayerPrefs.Save(); }
    }

    /// <summary>
    /// CR-500: a battle the app is killed in is not lost for good. When a Campaign attempt spends Stamina the guard writes the PlayerPrefs flag <c>battle_in_progress</c> ("stageId|staminaSpent"); the result overlay and a confirmed LEAVE clear it.
    /// If it is still set at the next launch the app died mid-battle: the Stamina is given back ONCE (the flag is cleared before the refund, so a second launch can never refund again) and one toast line says so.
    /// The flag lives in PlayerPrefs, never in the save (PlayerProfile, SaveSystem and SaveMigration are untouched). Plain logic: the store and the refund are injected.
    /// </summary>
    public sealed class BattleInterruptGuard
    {
        public const string Key = "battle_in_progress";
        public const string MessageKey = "battleinterrupt.refunded", MessageDefault = "Your last battle was interrupted. Stamina refunded.";

        private static BattleInterruptGuard _current;
        public static BattleInterruptGuard Current => _current ?? (_current = new BattleInterruptGuard(new PlayerPrefsInterruptStore()));
        public static void ResetForTests(BattleInterruptGuard g) { _current = g; }

        private readonly IInterruptStore _store;
        public BattleInterruptGuard(IInterruptStore store) { _store = store; }

        public static string Message() => StringTable.T(MessageKey, MessageDefault);

        public bool IsSet => !string.IsNullOrEmpty(_store.Get(Key));

        /// <summary>A battle that cost <paramref name="staminaSpent"/> Stamina has started.</summary>
        public void MarkStarted(string stageId, int staminaSpent)
        {
            if (staminaSpent <= 0) { Clear(); return; }
            _store.Set(Key, (stageId ?? string.Empty).Replace("|", string.Empty) + "|" + staminaSpent);
        }

        /// <summary>The result showed, or the player left on purpose.</summary>
        public void Clear() { if (IsSet) _store.Delete(Key); }

        /// <summary>At startup: when the flag is set, clears it FIRST, then gives the Stamina back through <paramref name="refund"/> (false = nothing was restored). Returns the Stamina refunded, 0 when the flag was clear or unreadable.</summary>
        public int TryRefund(Func<int, bool> refund)
        {
            string raw = _store.Get(Key);
            if (string.IsNullOrEmpty(raw)) return 0;
            _store.Delete(Key);      // before the refund: never twice
            int bar = raw.LastIndexOf('|');
            if (bar < 0 || !int.TryParse(raw.Substring(bar + 1), out int spent) || spent <= 0) return 0;
            bool ok = false;
            try { ok = refund != null && refund(spent); } catch (Exception e) { Debug.LogWarning("[BattleInterrupt] refund failed: " + e.Message); }
            return ok ? spent : 0;
        }
    }

    /// <summary>One line on a plate over everything for a few seconds (a screen-space overlay of its own: no battle or Home canvas needs to exist). Created on demand, fades out, destroys itself.</summary>
    public sealed class BattleInterruptToast : MonoBehaviour
    {
        public const float Seconds = 4f;
        private CanvasGroup _group; private float _t;

        public static void Show(string text)
        {
            if (!Application.isPlaying || string.IsNullOrEmpty(text)) return;
            var go = new GameObject("BattleInterruptToast", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            DontDestroyOnLoad(go);
            Canvas c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 32000;
            CanvasScaler cs = go.GetComponent<CanvasScaler>(); cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; cs.referenceResolution = new Vector2(1920f, 1080f); cs.matchWidthOrHeight = 0.5f;
            var plate = new GameObject("Plate", typeof(RectTransform), typeof(Image)); plate.transform.SetParent(go.transform, false);
            RectTransform pr = (RectTransform)plate.transform; pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0f); pr.pivot = new Vector2(0.5f, 0f); pr.anchoredPosition = new Vector2(0f, 150f); pr.sizeDelta = new Vector2(1100f, 84f);
            Image pi = plate.GetComponent<Image>(); pi.sprite = EmpireSpriteLoader.Load("UI/Chrome3DV1/pieces/Toast_Plate"); pi.type = Image.Type.Simple; pi.preserveAspect = false; pi.raycastTarget = false;
            if (pi.sprite == null) pi.color = new Color(0.05f, 0.08f, 0.16f, 0.92f);
            Text t = LevelProgress.Label(plate.transform, "Text", text, new Rect(0f, 0f, 1f, 1f), 30, LevelProgress.Ivory, TextAnchor.MiddleCenter, 16);
            RectTransform tr = t.rectTransform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = new Vector2(48f, 12f); tr.offsetMax = new Vector2(-48f, -12f);      // 12 px clear of the plate edge
            BattleInterruptToast b = go.AddComponent<BattleInterruptToast>(); b._group = go.GetComponent<CanvasGroup>(); b._group.blocksRaycasts = false; b._group.interactable = false;
        }

        /// <summary>Opacity of the toast <paramref name="t"/> seconds in: full, then a half-second fade to 0 at <see cref="Seconds"/>.</summary>
        public static float AlphaAt(float t) => t <= 0f ? 1f : t >= Seconds ? 0f : Mathf.Clamp01((Seconds - t) / 0.5f);

        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            if (_group != null) _group.alpha = AlphaAt(_t);
            if (_t >= Seconds) Destroy(gameObject);
        }
    }
}

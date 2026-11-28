using System;
using System.Globalization;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    public enum WalletStripVariant
    {
        /// <summary>Gold, Gems, Stamina, Materials.</summary>
        Full,
        /// <summary>Gold and Stamina only (Campaign): never competes with the stage board.</summary>
        Compact,
        /// <summary>Gold and Gems only (Shop): stamina remains inside Supplies and materials are not shown here.</summary>
        Shop,
    }

    /// <summary>The ONE number format for wallet values on every screen: thousands separators below 10,000 ("9,310"); K / M with one
    /// decimal from 10,000 ("10.5K", "1.2M"). Stamina is always current/max. Home's baked HUD binds through the same helper.</summary>
    public static class WalletFormat
    {
        public const int AbbreviateFrom = 1000;

        public static string Number(int value)
        {
            int v = Math.Max(0, value);
            if (v < AbbreviateFrom) return v.ToString("N0", CultureInfo.InvariantCulture);
            double thousands = v / 1000.0;
            if (Math.Round(thousands, 1, MidpointRounding.AwayFromZero) < 1000.0)
                return thousands.ToString("0.#", CultureInfo.InvariantCulture) + "K";
            return (v / 1000000.0).ToString("0.#", CultureInfo.InvariantCulture) + "M";
        }

        public static string Stamina(int current, int max) =>
            Math.Max(0, current).ToString(CultureInfo.InvariantCulture) + "/" + Math.Max(0, max).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The four wallet values read once from the existing profile fields (no new field, no local math).</summary>
    public readonly struct WalletStripModel
    {
        public readonly int Gold, Gems, Stamina, MaxStamina, Materials;

        public WalletStripModel(int gold, int gems, int stamina, int maxStamina, int materials)
        {
            Gold = gold; Gems = gems; Stamina = stamina; MaxStamina = maxStamina; Materials = materials;
        }

        public static WalletStripModel FromProfile(PlayerProfile p) => p == null
            ? new WalletStripModel(0, 0, 0, 0, 0)
            : new WalletStripModel(p.gold, MyriadOfDragons.Purchasing.WalletServices.DisplayedWith(p.gems), p.stamina, p.maxStamina, p.constructionMaterials);
    }

    /// <summary>
    /// Shared persistent wallet strip: top-right, inside the safe area (48,32,1824,1016), decorative (non-raycast), no scrolling.
    /// Gold and Gems use their two distinct approved pills; Stamina uses the energy pill with a fill bar that plays a short flash ONLY
    /// when a real grant raises the value (no passive regeneration exists); Materials reuses the existing pill frame. Mount it on a
    /// screen's root canvas; call Refresh() from the screen's existing refresh points.
    /// </summary>
    public sealed class MetagameWalletStrip : MonoBehaviour
    {
        public const string ObjectName = "WalletStrip";
        public const float SafeLeft = 48f, SafeTop = 32f, SafeRight = 1856f, SafeWidth = 1824f;      // CR-603: right edge x 1856 (ScreenFrame.WalletRight)
        public const float StripHeight = 56f;
        private const float Spacing = 4f;
        /// <summary>CR-518: "100/100" wrapped to "100/1 / 00" in the 190 px Campaign pill: after the icon, the "Stamina" label and the padding only about 61 px were left for the value. 222 px leaves about 92 px, room for a three-digit current / max on one line at the 18 px floor.</summary>
        public const string StaminaPillLabel = "Stamina";
        public const float StaminaPillWidth = 222f;
        private const float FlashSeconds = 0.6f;

        private Text _gold, _gems, _stamina, _materials;
        private GameObject _gemsPill, _materialsPill;
        private RectTransform _staminaFill;
        private Image _staminaPlate;
        private WalletStripVariant _variant;
        private int _lastStamina = -1;
        private float _flashLeft;
        private bool _flashPending;
        private RectTransform _rootRect;
        private Func<PlayerProfile> _source = () => SaveSystem.CurrentProfile;

        public WalletStripVariant Variant => _variant;
        public Text GoldText => _gold;
        public Text GemsText => _gems;
        public Text StaminaText => _stamina;
        public Text MaterialsText => _materials;
        public RectTransform Root => _rootRect;
        public bool StaminaFlashPendingForTests => _flashPending;
        public float StaminaFillFractionForTests => _staminaFill == null ? 0f : _staminaFill.anchorMax.x;

        /// <summary>Mounts the strip under a screen's root canvas transform (replacing any strip already there) and fills it.</summary>
        public static MetagameWalletStrip Mount(Transform canvasRoot, WalletStripVariant variant, Func<PlayerProfile> source = null)
        {
            Transform old = canvasRoot.Find(ObjectName);
            if (old != null) { old.gameObject.SetActive(false); DestroyNow(old.gameObject); }

            var go = new GameObject(ObjectName, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            go.transform.SetParent(canvasRoot, false);
            var strip = go.AddComponent<MetagameWalletStrip>();
            if (source != null) strip._source = source;
            strip.Build(variant);
            strip.Refresh();
            return strip;
        }

        private static void DestroyNow(GameObject go)
        {
            if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
        }

        private void Build(WalletStripVariant variant)
        {
            _variant = variant;
            _rootRect = (RectTransform)transform;
            _rootRect.anchorMin = _rootRect.anchorMax = new Vector2(1f, 1f);
            _rootRect.pivot = new Vector2(1f, 1f);
            _rootRect.anchoredPosition = new Vector2(-(1920f - SafeRight), -SafeTop);
            _rootRect.sizeDelta = new Vector2(0f, StripHeight);

            var hlg = GetComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleRight;
            hlg.spacing = Spacing;
            hlg.childControlWidth = false; hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;
            var fitter = GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            if (variant == WalletStripVariant.Full)
            {
                _gold = Pill("home_resource_gold_pill_v3", "Gold", 184f, out _);      // CR-604: room for icon | label | "100.2K"
                _gems = Pill("home_resource_gems_pill_v3", "Gems", 152f, out _gemsPill);
                _stamina = Pill("home_resource_energy_pill_v3", StaminaPillLabel, StaminaPillWidth, out _);
                AddStaminaFill(_stamina);
                _materials = Pill("home_resource_gold_pill_v3", "Materials", 210f, out _materialsPill);
            }
            else if (variant == WalletStripVariant.Compact)
            {
                _gold = Pill("home_resource_gold_pill_v3", "Gold", 184f, out _);
                _stamina = Pill("home_resource_energy_pill_v3", StaminaPillLabel, StaminaPillWidth, out _);
                AddStaminaFill(_stamina);
            }
            else
            {
                _gold = Pill("home_resource_gold_pill_v3", "Gold", 184f, out _);
                _gems = Pill("home_resource_gems_pill_v3", "Gems", 168f, out _gemsPill);
            }
            FitToSafeArea();
        }

        private Text Pill(string sprite, string label, float width, out GameObject pillRoot)
        {
            Text value = HomeV3UiLibrary.CreateResourcePill(transform, "UI/Chrome3DV1/pieces/Wallet_Pill_Normal", label, "0", width, true);
            pillRoot = value.transform.parent.parent.gameObject;
            return value;
        }

        private void AddStaminaFill(Text staminaValue)
        {
            Transform pill = staminaValue.transform.parent.parent;
            var bar = new GameObject("StaminaFill", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(pill, false);
            _staminaFill = (RectTransform)bar.transform;
            _staminaFill.anchorMin = new Vector2(0.04f, 0f);
            _staminaFill.anchorMax = new Vector2(0.04f, 0f);
            _staminaFill.pivot = new Vector2(0f, 0f);
            _staminaFill.offsetMin = new Vector2(0f, 1f);
            _staminaFill.offsetMax = new Vector2(0f, 5f);
            var img = bar.GetComponent<Image>();
            img.color = new Color(0.45f, 0.82f, 0.95f, 0.95f);
            img.raycastTarget = false;
            _staminaPlate = staminaValue.transform.parent.GetComponent<Image>();
        }

        /// <summary>Never wider than the safe area: if the pills would not fit, Materials then Gems drop out (never scroll, never clip).</summary>
        private void FitToSafeArea()
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(_rootRect);
            if (_rootRect.rect.width > SafeWidth && _materialsPill != null)
            {
                _materialsPill.SetActive(false);
                LayoutRebuilder.ForceRebuildLayoutImmediate(_rootRect);
            }
            if (_rootRect.rect.width > SafeWidth && _gemsPill != null)
            {
                _gemsPill.SetActive(false);
                LayoutRebuilder.ForceRebuildLayoutImmediate(_rootRect);
            }
        }

        /// <summary>Re-reads the profile. A stamina value that rose since the last refresh (a real grant) starts the short flash.</summary>
        public void Refresh()
        {
            WalletStripModel m = WalletStripModel.FromProfile(_source());
            if (_gold != null) _gold.text = WalletFormat.Number(m.Gold);
            if (_gems != null) _gems.text = WalletFormat.Number(m.Gems);
            if (_materials != null) _materials.text = WalletFormat.Number(m.Materials);
            if (_stamina != null) _stamina.text = WalletFormat.Stamina(m.Stamina, m.MaxStamina);
            if (_staminaFill != null)
            {
                float frac = m.MaxStamina > 0 ? Mathf.Clamp01(m.Stamina / (float)m.MaxStamina) : 0f;
                const float fullWidthFraction = 0.92f;
                _staminaFill.anchorMax = new Vector2(0.04f + fullWidthFraction * frac, 0f);
            }
            if (_lastStamina >= 0 && m.Stamina > _lastStamina && !MotionPolicy.ReduceMotion)
            {
                _flashPending = true;
                _flashLeft = FlashSeconds;
            }
            _lastStamina = m.Stamina;
            if (_rootRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_rootRect);
        }

        private void LateUpdate()
        {
            if (_flashLeft <= 0f) { _flashPending = false; return; }
            _flashLeft -= Time.unscaledDeltaTime;
            if (_staminaPlate != null)
            {
                float t = Mathf.Clamp01(_flashLeft / FlashSeconds);
                _staminaPlate.color = Color.Lerp(Color.white, new Color(1.5f, 1.4f, 1f, 1f), t);
            }
            if (_flashLeft <= 0f && _staminaPlate != null) _staminaPlate.color = Color.white;
        }
    }
}

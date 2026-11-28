using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>FR-445 role data. Missing ids deliberately fall back to melee and the existing shared clips.</summary>
    public static class BattleFigureRoleConfig
    {
        [Serializable] private sealed class Entry { public string id; public string role; }
        [Serializable] private sealed class VariantEntry { public string role; public string[] idle; public string[] attack; public string[] hit; public string[] death; public string[] cast; public string[] victory; }
        [Serializable] private sealed class ClipWindow { public string name; public float startNorm = 0.2f, endNorm = 0.8f; }
        [Serializable] private sealed class WindowFile { public ClipWindow[] activeWindows; public ClipWindow[] windows; }
        [Serializable] private sealed class VariantFile { public string[] catalog; public VariantEntry[] entries; public ClipWindow[] activeWindows; }
        [Serializable] private sealed class File { public string defaultRole; public Entry[] entries; }
        [Serializable] private sealed class FigureProfile { public string id; public string[] idle; public string[] battleIdle; public string[] defend; public string[] dodge; public string[] lowHp; public string[] attack; public string[] cast; public string[] hit; public string[] death; public string[] victory; public string[] taunt; }
        [Serializable] private sealed class ProfileFile { public FigureProfile[] entries; }
        private static Dictionary<string, string> _roles;
        private static string _defaultRole = "melee";
        private static Dictionary<string, VariantEntry> _variants;
        private static string[] _catalog;
        private static AnimationClip[] _clips;
        private static Dictionary<string, ClipWindow> _windows;
        private static Dictionary<string, FigureProfile> _profiles;
        private static bool _profilesLoaded;
        private static readonly HashSet<string> Logged = new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<string> MissingLogged = new HashSet<string>(StringComparer.Ordinal);
        private static int _selectedCount, _fallbackCount;
        private static bool _resolvedLogged;
        private static int _currentClash;
        private static readonly HashSet<string> BattleAttacks = new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<string> BattleHits = new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<string> BattleDeaths = new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<string> BattleIdles = new HashSet<string>(StringComparer.Ordinal);
        private static readonly Dictionary<int, HashSet<string>> ClashAttacks = new Dictionary<int, HashSet<string>>();
        private static readonly Dictionary<int, HashSet<string>> ClashHits = new Dictionary<int, HashSet<string>>();
        private static readonly Dictionary<int, HashSet<string>> ClashDeaths = new Dictionary<int, HashSet<string>>();
        private static readonly HashSet<string> RootMotionWarnings = new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<string> ProfileLogged = new HashSet<string>(StringComparer.Ordinal);

        private static void ResetBattleTelemetry()
        {
            BattleAttacks.Clear(); BattleHits.Clear(); BattleDeaths.Clear(); BattleIdles.Clear();
            ClashAttacks.Clear(); ClashHits.Clear(); ClashDeaths.Clear();
        }

        public static string RoleOf(string id)
        {
            Ensure();
            string role;
            if (_roles != null && _roles.TryGetValue(id ?? string.Empty, out role)) return role;
            return _defaultRole;
        }

        public static int AvailableClipCount(string id, string role)
        {
            VariantEntry entry = Variant(role);
            if (entry == null) return 0;
            int count = 0;
            count += Available(entry.idle);
            count += Available(entry.attack);
            count += Available(entry.hit);
            count += Available(entry.death);
            count += Available(entry.cast);
            count += Available(entry.victory);
            return count;
        }

        private static int Available(string[] names)
        {
            if (names == null) return 0;
            int count = 0;
            foreach (string name in names) if (FindClip(name) != null) count++;
            return count;
        }

        public static void LogClips(string id)
        {
            FigureFacing.LogConfigured(id);
            if (!Logged.Add(id ?? string.Empty)) return;
            string role = RoleOf(id);
            int variants = AvailableClipCount(id, role);
            if (variants == 0) Debug.Log("[CLIPS] fallback=shared id=" + id + " role=" + role);
            else Debug.Log("[CLIPS] id=" + id + " role=" + role + " variants=" + variants);
        }

        public static AnimationClip PickAttack(string id, int seed)
        {
            string role = RoleOf(id);
            VariantEntry entry = Variant(role);
            return Pick(id, role, "attack", entry == null ? null : entry.attack, seed);
        }

        public static string AttackClipName(string id, int seed)
        {
            AnimationClip clip = PickAttack(id, seed);
            return clip != null ? clip.name : null;
        }

        public static AnimationClip PickStance(string id, string stance, int seed)
        {
            string role = RoleOf(id);
            VariantEntry entry = Variant(role);
            FigureProfile profile = null;
            EnsureProfiles();
            if (_profiles != null) _profiles.TryGetValue(id ?? string.Empty, out profile);
            string[] profileNames = ProfileSlot(profile, stance);
            string fallbackSlot = stance == "defend" ? "hit" : stance == "dodge" ? "attack" : "idle";
            string[] roleNames = entry == null ? null : RoleSlot(entry, fallbackSlot);
            return Pick(id, role, stance, profileNames != null && profileNames.Length > 0 ? profileNames : roleNames, seed);
        }

        public static bool ApplyStance(Animator animator, string id, string stance, int seed)
        {
            AnimationClip clip = PickStance(id, stance, seed);
            if (clip == null) return false;
            string controllerSlot = stance == "defend" ? "hit" : stance == "dodge" ? "attack" : "idle";
            return ApplyNamedClip(animator, controllerSlot, clip.name);
        }

        public static AnimationClip ResolveClip(string name) => FindClip(name);

        public static bool ApplyNamedClip(Animator animator, string slot, string clipName)
        {
            AnimationClip clip = FindClip(clipName);
            if (animator == null || animator.runtimeAnimatorController == null || clip == null) return false;
            AnimationClip baseClip = null;
            foreach (AnimationClip candidate in animator.runtimeAnimatorController.animationClips)
                if (candidate != null && string.Equals(candidate.name, slot, StringComparison.OrdinalIgnoreCase)) { baseClip = candidate; break; }
            if (baseClip == null) return false;
            AnimatorOverrideController overrides = animator.runtimeAnimatorController as AnimatorOverrideController;
            if (overrides == null) overrides = new AnimatorOverrideController(animator.runtimeAnimatorController);
            overrides[baseClip] = clip;
            animator.runtimeAnimatorController = overrides;
            animator.CrossFadeInFixedTime(slot, 0.12f, 0, 0f);
            return true;
        }

        public static bool IsOneShotHoldClip(string clipName)
        {
            return string.Equals(clipName, "clip_standing_aim_overdraw", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clipName, "clip_ducking", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clipName, "clip_great_sword_blocking", StringComparison.OrdinalIgnoreCase);
        }

        public static float AttackClipLength(string id, int seed)
        {
            AnimationClip clip = PickAttack(id, seed);
            return clip != null ? Mathf.Max(0.01f, clip.length) : 0f;
        }

        public static void ActiveWindow(string clipName, out float startNorm, out float endNorm)
        {
            // Profile clips do not need to be duplicated into clip_variants.json. Unknown
            // action clips use the conservative active portion so long Mixamo clips fit the
            // spotlight beat; idle clips are never passed through this method.
            startNorm = 0.2f; endNorm = 0.7f;
            EnsureVariants();
            ClipWindow window;
            if (_windows != null && _windows.TryGetValue(clipName ?? string.Empty, out window) && window != null)
            {
                startNorm = Mathf.Clamp01(window.startNorm); endNorm = Mathf.Clamp(window.endNorm, startNorm + 0.05f, 1f);
            }
        }

        /// <summary>Pure, deterministic choice used by runtime selection and EditMode callers.</summary>
        public static int VariantIndex(string cardId, int clashIndex, int variantCount)
        {
            if (variantCount <= 0) return -1;
            unchecked
            {
                int hash = unchecked((int)2166136261u ^ (clashIndex * 16777619));
                string id = cardId ?? string.Empty;
                for (int i = 0; i < id.Length; i++) hash = unchecked((hash ^ id[i]) * 16777619);
                hash = unchecked(hash ^ (clashIndex * 374761393));
                if (hash == int.MinValue) hash = 0;
                return Mathf.Abs(hash) % variantCount;
            }
        }

        public static float IdleSpeed(string cardId, int clashIndex)
        {
            int bucket = VariantIndex(cardId, clashIndex, 17);
            return 0.92f + bucket * (0.16f / 16f);
        }

        public static float IdleOffset(string cardId, int clashIndex)
        {
            return VariantIndex(cardId, clashIndex, 1000) / 1000f;
        }

        /// <summary>Pure seam for callers/tests: a profile wins only when it contains an available clip.</summary>
        public static string ResolveProfileSourceForTests(string[] profileNames, string[] roleNames, Func<string, bool> clipExists, out int availableCount)
        {
            availableCount = 0;
            if (clipExists != null && profileNames != null)
                foreach (string name in profileNames) if (!string.IsNullOrEmpty(name) && clipExists(name)) availableCount++;
            return availableCount > 0 ? "profile" : "role";
        }

        public static void BeginBattle()
        {
            BattleSpikeLogger.Mark("clip catalog/profile prewarm");
            _selectedCount = 0; _fallbackCount = 0;
            Logged.Clear(); MissingLogged.Clear();
            ProfileLogged.Clear();
            ResetBattleTelemetry();
            _currentClash = 0; RootMotionWarnings.Clear();
            PremiumPresenceConfig.ResetForBattle();
            EnsureVariants();
            int resolved = 0;
            if (_catalog != null) foreach (string name in _catalog) if (FindClip(name) != null) resolved++;
            Debug.Log("[CLIPS] resolved " + resolved + "/" + (_catalog == null ? 0 : _catalog.Length));
            EnsureProfiles();
            int profileResolved = 0;
            if (_profiles != null)
            {
                foreach (FigureProfile profile in _profiles.Values)
                {
                    if (profile != null && ProfileHasResolvedClip(profile)) profileResolved++;
                }
            }
            Debug.Log("[PROFILE] resolved=" + profileResolved + "/" + (_profiles == null ? 0 : _profiles.Count));
        }

        public static void PrepareBattle()
        {
            _resolvedLogged = false;
            BeginBattle();
        }

        public static void LogBattle()
        {
            Debug.Log("[CLIPVAR] selected=" + _selectedCount + " fallback=" + _fallbackCount);
            StringBuilder detail = new StringBuilder();
            foreach (KeyValuePair<int, HashSet<string>> pair in ClashAttacks)
            {
                if (detail.Length > 0) detail.Append(';');
                detail.Append("clash=").Append(pair.Key).Append(" attacks=").Append(pair.Value.Count);
                detail.Append(" hits=").Append(ClashHits.ContainsKey(pair.Key) ? ClashHits[pair.Key].Count : 0);
                detail.Append(" deaths=").Append(ClashDeaths.ContainsKey(pair.Key) ? ClashDeaths[pair.Key].Count : 0);
            }
            Debug.Log("[BATTLEFEEL] " + detail + " attackClips=" + string.Join(",", BattleAttacks) + " hitClips=" + string.Join(",", BattleHits) + " deathClips=" + string.Join(",", BattleDeaths) + " idleClips=" + string.Join(",", BattleIdles));
        }

        public static void BeginClash(int clashIndex) { _currentClash = clashIndex; }

        public static void ApplyAnimatorVariants(Animator animator, string cardId, int clashIndex)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            string role = RoleOf(cardId);
            VariantEntry entry = Variant(role);
            if (entry == null) return;
            AnimatorOverrideController overrideController = animator.runtimeAnimatorController as AnimatorOverrideController;
            if (overrideController == null) overrideController = new AnimatorOverrideController(animator.runtimeAnimatorController);
            List<KeyValuePair<AnimationClip, AnimationClip>> overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            AddOverride(overrides, overrideController, "idle", entry.idle, cardId, role, clashIndex);
            AddOverride(overrides, overrideController, "attack", entry.attack, cardId, role, clashIndex);
            AddOverride(overrides, overrideController, "hit", entry.hit, cardId, role, clashIndex);
            AddOverride(overrides, overrideController, "death", entry.death, cardId, role, clashIndex);
            AddOverride(overrides, overrideController, "cast", entry.cast, cardId, role, clashIndex);
            AddOverride(overrides, overrideController, "victory", entry.victory, cardId, role, clashIndex);
            if (overrides.Count > 0) { overrideController.ApplyOverrides(overrides); _selectedCount += overrides.Count; }
            else _fallbackCount++;
            animator.runtimeAnimatorController = overrideController;
            animator.speed = IdleSpeed(cardId, clashIndex);
        }

        public static void ApplyVictoryVariant(Animator animator, string cardId, int clashIndex)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            string role = RoleOf(cardId);
            VariantEntry entry = Variant(role);
            if (entry == null || entry.victory == null || entry.victory.Length == 0) return;
            AnimatorOverrideController overrideController = animator.runtimeAnimatorController as AnimatorOverrideController;
            if (overrideController == null) overrideController = new AnimatorOverrideController(animator.runtimeAnimatorController);
            List<KeyValuePair<AnimationClip, AnimationClip>> overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            AddOverride(overrides, overrideController, "idle", entry.victory, cardId, role, clashIndex);
            if (overrides.Count == 0) return;
            overrideController.ApplyOverrides(overrides);
            animator.runtimeAnimatorController = overrideController;
            animator.speed = IdleSpeed(cardId, clashIndex);
        }

        private static void AddOverride(List<KeyValuePair<AnimationClip, AnimationClip>> result, AnimatorOverrideController controller, string slot, string[] names, string cardId, string role, int clashIndex)
        {
            if (names == null || names.Length == 0) return;
            AnimationClip[] source = controller.runtimeAnimatorController.animationClips;
            AnimationClip replacement = Pick(cardId, role, slot, names, clashIndex);
            if (replacement == null) return;
            RecordClip(slot, replacement);
            foreach (AnimationClip clip in source)
                if (clip != null && SlotMatches(clip.name, slot)) { result.Add(new KeyValuePair<AnimationClip, AnimationClip>(clip, replacement)); break; }
        }

        private static void RecordClip(string slot, AnimationClip clip)
        {
            if (clip == null) return;
            if (slot == "idle")
            {
                BattleIdles.Add(clip.name);
                if (clip.hasRootCurves && RootMotionWarnings.Add(clip.name)) Debug.LogWarning("[FIGANIM] idle root motion not baked clip=" + clip.name);
                return;
            }
            if (slot == "attack") BattleAttacks.Add(clip.name);
            else if (slot == "hit") BattleHits.Add(clip.name);
            else if (slot == "death") BattleDeaths.Add(clip.name);
            Dictionary<int, HashSet<string>> byClash = slot == "attack" ? ClashAttacks : slot == "hit" ? ClashHits : ClashDeaths;
            if (!byClash.TryGetValue(_currentClash, out HashSet<string> set)) byClash[_currentClash] = set = new HashSet<string>(StringComparer.Ordinal);
            set.Add(clip.name);
        }

        private static bool SlotMatches(string name, string slot)
        {
            string n = (name ?? string.Empty).ToLowerInvariant();
            return slot == "idle" ? n.Contains("idle") : slot == "attack" ? (n.Contains("attack") || n.Contains("strike")) : n.Contains(slot);
        }

        private static AnimationClip Pick(string cardId, string role, string slot, string[] names, int clashIndex)
        {
            EnsureProfiles();
            FigureProfile profile = null;
            if (_profiles != null) _profiles.TryGetValue(cardId ?? string.Empty, out profile);
            string[] profileNames = ProfileSlot(profile, slot);
            if (profileNames != null && profileNames.Length > 0)
            {
                int profileAvailable;
                string source = ResolveProfileSourceForTests(profileNames, names, name => FindClip(name) != null, out profileAvailable);
                if (source == "profile")
                {
                    names = profileNames;
                    LogProfileSource(cardId, slot, "profile", profileAvailable);
                }
                else
                {
                    LogProfileSource(cardId, slot, "role", Available(names));
                }
            }
            else LogProfileSource(cardId, slot, "role", Available(names));
            if (names == null || names.Length == 0) return null;
            List<AnimationClip> available = new List<AnimationClip>();
            foreach (string name in names)
            {
                AnimationClip clip = FindClip(name);
                if (clip != null) available.Add(clip);
                else if (MissingLogged.Add(role + ":" + slot + ":" + name)) Debug.Log("[CLIPS] missing role=" + role + " slot=" + slot + " name=" + name);
            }
            if (available.Count == 0) return null;
            return available[VariantIndex(cardId, clashIndex, available.Count)];
        }

        private static void LogProfileSource(string id, string slot, string source, int count)
        {
            string key = (id ?? string.Empty) + ":" + slot + ":" + source;
            if (ProfileLogged.Add(key)) Debug.Log("[PROFILE] id=" + id + " source=" + source + " slot=" + slot + " count=" + count);
        }

        private static string[] ProfileSlot(FigureProfile profile, string slot)
        {
            if (profile == null) return null;
            return slot == "battleIdle" ? profile.battleIdle : slot == "defend" ? profile.defend : slot == "dodge" ? profile.dodge : slot == "lowHp" ? profile.lowHp
                : slot == "idle" ? profile.idle : slot == "attack" ? profile.attack : slot == "cast" ? profile.cast
                : slot == "hit" ? profile.hit : slot == "death" ? profile.death : slot == "victory" ? profile.victory : slot == "taunt" ? profile.taunt : null;
        }

        private static string[] RoleSlot(VariantEntry entry, string slot)
        {
            return slot == "idle" ? entry.idle : slot == "attack" ? entry.attack : slot == "cast" ? entry.cast
                : slot == "hit" ? entry.hit : slot == "death" ? entry.death : slot == "victory" ? entry.victory : null;
        }

        private static AnimationClip FindClip(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach (AnimationClip clip in Clips()) if (clip != null && string.Equals(clip.name, name, StringComparison.OrdinalIgnoreCase)) return clip;
            return null;
        }

        private static AnimationClip[] Clips()
        {
            if (_clips != null) return _clips;
            AnimationClip[] clips2 = Resources.LoadAll<AnimationClip>("BattleFigureSource/clips2");
            AnimationClip[] clips3 = Resources.LoadAll<AnimationClip>("BattleFigureSource/clips3");
            AnimationClip[] clips4 = Resources.LoadAll<AnimationClip>("BattleFigureSource/clips4");
            AnimationClip[] clips5 = Resources.LoadAll<AnimationClip>("BattleFigureSource/clips5");
            AnimationClip[] clips6 = Resources.LoadAll<AnimationClip>("BattleFigureSource/clips6");
            int a = clips2 == null ? 0 : clips2.Length, b = clips3 == null ? 0 : clips3.Length, c = clips4 == null ? 0 : clips4.Length, d = clips5 == null ? 0 : clips5.Length, e = clips6 == null ? 0 : clips6.Length;
            _clips = new AnimationClip[a + b + c + d + e];
            if (a > 0) Array.Copy(clips2, 0, _clips, 0, a);
            if (b > 0) Array.Copy(clips3, 0, _clips, a, b);
            if (c > 0) Array.Copy(clips4, 0, _clips, a + b, c);
            if (d > 0) Array.Copy(clips5, 0, _clips, a + b + c, d);
            if (e > 0) Array.Copy(clips6, 0, _clips, a + b + c + d, e);
            return _clips;
        }

        private static bool ProfileHasResolvedClip(FigureProfile profile)
        {
            return Available(ProfileSlot(profile, "idle")) > 0 || Available(ProfileSlot(profile, "attack")) > 0
                || Available(ProfileSlot(profile, "cast")) > 0 || Available(ProfileSlot(profile, "hit")) > 0
                || Available(ProfileSlot(profile, "death")) > 0 || Available(ProfileSlot(profile, "victory")) > 0
                || Available(ProfileSlot(profile, "taunt")) > 0;
        }

        private static VariantEntry Variant(string role)
        {
            EnsureVariants();
            VariantEntry value;
            return _variants.TryGetValue(role ?? "melee", out value) ? value : null;
        }

        private static void EnsureVariants()
        {
            if (_variants != null) return;
            _variants = new Dictionary<string, VariantEntry>(StringComparer.OrdinalIgnoreCase);
            TextAsset asset = Resources.Load<TextAsset>("Config/clip_variants");
            if (asset == null) return;
            VariantFile file = null;
            try { file = JsonUtility.FromJson<VariantFile>(asset.text); } catch (Exception) { file = null; }
            if (file == null || file.entries == null) return;
            _catalog = file.catalog ?? new string[0];
            _windows = new Dictionary<string, ClipWindow>(StringComparer.OrdinalIgnoreCase);
            TextAsset windowAsset = Resources.Load<TextAsset>("Config/clip_windows_v3") ?? Resources.Load<TextAsset>("Config/clip_windows_v2");
            ClipWindow[] preferredWindows = null;
            if (windowAsset != null) try { WindowFile preferred = JsonUtility.FromJson<WindowFile>(windowAsset.text); preferredWindows = preferred != null ? (preferred.activeWindows ?? preferred.windows) : null; } catch (Exception) { preferredWindows = null; }
            ClipWindow[] sourceWindows = preferredWindows ?? file.activeWindows;
            if (sourceWindows != null) foreach (ClipWindow window in sourceWindows)
                if (window != null && !string.IsNullOrEmpty(window.name) && !_windows.ContainsKey(window.name)) _windows.Add(window.name, window);
            foreach (VariantEntry entry in file.entries)
                if (entry != null && !string.IsNullOrEmpty(entry.role) && !_variants.ContainsKey(entry.role)) _variants.Add(entry.role, entry);
        }

        private static void EnsureProfiles()
        {
            if (_profilesLoaded) return;
            TextAsset asset = Resources.Load<TextAsset>("Config/figure_clip_profiles");
            if (asset == null) return;
            ProfileFile file = null;
            try { file = JsonUtility.FromJson<ProfileFile>(asset.text); } catch (Exception) { file = null; }
            if (file == null || file.entries == null) return;
            Dictionary<string, FigureProfile> parsed = new Dictionary<string, FigureProfile>(StringComparer.OrdinalIgnoreCase);
            foreach (FigureProfile entry in file.entries)
                if (entry != null && !string.IsNullOrEmpty(entry.id) && !parsed.ContainsKey(entry.id)) parsed.Add(entry.id, entry);
            if (parsed.Count == 0) return;
            _profiles = parsed;
            _profilesLoaded = true;
        }

        private static void Ensure()
        {
            if (_roles != null) return;
            TextAsset asset = Resources.Load<TextAsset>("Config/figure_roles");
            if (asset == null) return;
            File file = null;
            try { file = JsonUtility.FromJson<File>(asset.text); } catch (Exception) { file = null; }
            if (file == null || file.entries == null) return;
            Dictionary<string, string> parsed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Entry entry in file.entries)
                if (entry != null && !string.IsNullOrEmpty(entry.id) && !string.IsNullOrEmpty(entry.role) && !parsed.ContainsKey(entry.id))
                    parsed.Add(entry.id, entry.role);
            _defaultRole = string.IsNullOrEmpty(file.defaultRole) ? "melee" : file.defaultRole;
            _roles = parsed;
        }
    }
}

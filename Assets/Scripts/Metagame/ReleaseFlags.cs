using UnityEngine;

namespace MyriadOfDragons.Metagame
{
    /// <summary>MS-59 (D111) and MT-31: every release switch, read through this one class. <see cref="SocialAndNetworkEnabled"/> is the master switch for every social and network surface; the four Cloud Code module gates (<see cref="Module"/>: Realm, Wallet, Account, Telemetry)
    /// narrow it, so a module can be left dark while the rest of the network is on. <see cref="StoreIapAvailable"/> says whether real purchases can be offered; <see cref="ReviewBuild"/> says the build runs on fakes.
    /// Defaults: a review build or the editor has every gate ON and uses fakes; a real player build has every gate OFF unless Resources/Config/release_flags.json turns it on. Documented in docs/RELEASE_FLAGS.md.</summary>
    public static class ReleaseFlags
    {
        public const string ConfigResource = "Config/release_flags";
        public const string UnavailableCode = "NETWORK_DISABLED";

        public enum Module { Realm, Wallet, Account, Telemetry, Mail, Guild, Chat, Friends, Safety, DailyLogin, WorldMap }

        /// <summary>The parsed flags. Field names match the JSON keys.</summary>
        [System.Serializable]
        public sealed class Snapshot
        {
            public bool closed_test_sandbox;
            public bool social_network, realm, wallet, account, telemetry, store_iap;
            public bool mail, guild, chat, friends, safety, daily_login, world_map;
            public int max_chapter;
            public string ready_languages;      // MT-105: comma list of the new language codes (zh-Hans,id,th,vi,fr,it,nl,pl,ru,tr) that the picker may offer; empty = all hidden
            public string offered_languages;    // P2368: comma-separated resource-backed languages offered by the picker; empty preserves the legacy picker
            public bool battle_motion_v2;      // CR-446: the new battle motion (masked flash, recoil, anticipation-strike-recovery, dissolve); off = the earlier motion unchanged
            public bool battle_skeletal;      // CR-524: skeletal (Mixamo) clips on the figures that have a rig (attack / hit / death); off = every figure keeps the Phase-1 code motion on its static mesh
            public bool figure_asset_pack;   // FR-432: Android PAD figure pack, enabled only when the pack artifact is shipped
            public bool battle_3d_figures;      // CR-430: live 3D figures in battle (the kill switch); off = every unit keeps its 2D standee
            public bool ms_ready;      // MT-73: the Malay table is a draft until this is true (and its identical-to-English share is under 5 percent)
            public bool empire_defense;      // P2606: the Empire Defense mini-game (Activities hub tile); false = no tile, no click path
            public bool memory_expedition, vein_relay, preview;      // MT-59: the two mini-games without gameplay are hidden in the beta; preview shows them in a review build only      // MT-55: one flag per Cloud Code area; telemetry is the funnel/retention telemetry
            public bool hang_watchdog;
            public int beta_xp_multiplier = 1;      // CR-1800: integer, default 1; multiplies ALL card XP sources (win, daily training, duplicate burn) for a compressed-progression beta; 1 = nothing changes
            public bool building_ladders_v2;      // CR-1757: the Materials upgrade ladder for Academy, Storage, Training Grounds, Quarry, Tree of Knowledge, Prison and Embassy in a real build; default false = they stay disabled
            public bool tutorial_encounters_v2;      // CR-1988 (P2041): the tutorial encounters come from Config/beta_stage_data.json (1-1, 1-2, 1-3: verified Avatar HP, integer seeds, the reserve in 1-3); default false = the original guided tutorial encounter
            public bool card_skills;      // CR-1700: card skills, skill levels and their unlock levels (Config/card_skills.json); default false = the four abilities keep their fixed magnitude 1
            public bool battle_v2;      // P2410: Battle V2 for normal and campaign battles (40 clashes, windows 4/12/20/28/36, 4.5 s clash). true in the shipped file; the EDITOR ignores it unless forced (SetBattleV2ForTests, -battle-v2 on, or PlayerPrefs mod.battle_v2) so the existing tests keep the classic rules
            public bool adaptive_enemy_hp;      // CR-1650: the enemy Avatar HP is set per battle from a dry run (adaptive length rules, cap 28); default false = every battle as before
            public bool avatar_3d_hero;      // P2506: the 3D hero (Lady, card turntable) on the Avatar screen; default false = the approved painted 2D figure only (the 3D models have no readable textures yet)
            public bool beta_unlock_all;      // P2506: closed-beta testing: every gate reads as open at RUNTIME (stages, spell slots, research prerequisites, building requirements, the first-session home locks); grants no currency or card and writes nothing to the save
            public bool battle_last_stand_visual; // FR-1799: visual-only Avatar last stand and visible Avatar strikes; default false preserves today's presentation
            public bool research_sandbox;       // WH-1710: the local personal-research sandbox (Academy nodes, Gold cost)
            public bool guild_research_sandbox; // P1781: guild research rules/data; hidden unless explicitly enabled
            public bool sandbox_emergency_off; // CC14: strongest closed-test sandbox kill switch
            public bool battle_pass;      // CR-1520 (P1520 E): the Battle Pass entry on the Events screen (its values there are samples; the register keeps the pass hidden / unclaimable in the closed beta). Absent = false = hidden

            public bool Gate(Module m)
            {
                if (sandbox_emergency_off || !social_network) return false;
                bool liveEnabled = social_network;
                bool sandboxEnabled = closed_test_sandbox;
                if (!liveEnabled && !sandboxEnabled) return false;
                bool moduleEnabled;
                switch (m)
                {
                    case Module.Realm: moduleEnabled = realm; break;
                    case Module.Wallet: moduleEnabled = wallet; break;
                    case Module.Account: moduleEnabled = account; break;
                    case Module.Mail: moduleEnabled = mail; break;
                    case Module.Guild: moduleEnabled = guild; break;
                    case Module.Chat: moduleEnabled = chat; break;
                    case Module.Friends: moduleEnabled = friends; break;
                    case Module.Safety: moduleEnabled = safety; break;
                    case Module.DailyLogin: moduleEnabled = daily_login; break;
                    case Module.WorldMap: moduleEnabled = world_map; break;
                    default: moduleEnabled = telemetry; break;
                }
                return moduleEnabled && (liveEnabled || sandboxEnabled);
            }
        }

        /// <summary>The default for a review build (every gate and the fake store ON) or a real build (everything OFF).</summary>
        public static Snapshot Defaults(bool reviewBuild) => new Snapshot { social_network = reviewBuild, realm = reviewBuild, wallet = reviewBuild, account = reviewBuild, telemetry = reviewBuild, store_iap = reviewBuild, mail = reviewBuild, guild = reviewBuild, chat = reviewBuild, friends = reviewBuild, safety = reviewBuild, daily_login = reviewBuild, world_map = reviewBuild, memory_expedition = reviewBuild, vein_relay = reviewBuild, empire_defense = reviewBuild, preview = reviewBuild, ms_ready = reviewBuild, battle_3d_figures = reviewBuild, battle_motion_v2 = reviewBuild, battle_skeletal = reviewBuild, hang_watchdog = reviewBuild };

        /// <summary>A real build's flags from the JSON text: a missing or unreadable file is all OFF; a key that is absent reads false.</summary>
        public static Snapshot Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return Defaults(false);
            try { return JsonUtility.FromJson<Snapshot>(json) ?? Defaults(false); } catch (System.Exception) { return Defaults(false); }
        }

        /// <summary>CR-1988 (P2004): a safe return to Home: re-reads the kill-switch cache and recomputes the flags so a newly fetched restriction applies. Never call it in an active battle.</summary>
        public static void RefreshRemoteOverlay() { KillSwitch.ReloadActive(); _cached = null; }

        private static bool? _override;
        private static Snapshot _snapshotOverride;
        private static Snapshot _cached;

        private static Snapshot Current
        {
            get
            {
                if (_snapshotOverride != null) return _snapshotOverride;
                if (_override.HasValue) return Defaults(_override.Value);
                if (_cached != null) return _cached;
#if MOD_DEMO_DATA || UNITY_EDITOR
                _cached = Defaults(true);
#else
                TextAsset asset = Resources.Load<TextAsset>(ConfigResource);
                _cached = Parse(asset == null ? null : asset.text);
#endif
                _cached = KillSwitch.ApplyActive(_cached);      // CR-1988 (P2004): bundled flags, then the cached kill-switch overlay (restrictive only; a player build only)
                return _cached;
            }
        }

        /// <summary>The master switch: false means no social or network surface appears and no gateway is called.</summary>
        /// <summary>CR-430: the battle 3D figures kill switch. Independent of the network flags.</summary>
        public static bool Battle3dFiguresEnabled => Current.battle_3d_figures || DevPilotRequested(Debug.isDebugBuild, PlayerPrefsPilot(), System.Environment.GetCommandLineArgs());

        /// <summary>CR-453: DEV-ONLY override for the skeletal pilot build. Never read from the shipped config: it needs a development build AND either the launch argument -battle3d or PlayerPrefs int "dev_battle_3d_figures" = 1.</summary>
        public static bool DevPilotRequested(bool developmentBuild, int pref, string[] args)
        {
            if (!developmentBuild) return false;
            if (pref == 1) return true;
            if (args != null) foreach (string a in args) if (string.Equals(a, "-battle3d", System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static int PlayerPrefsPilot() { try { return PlayerPrefs.GetInt("dev_battle_3d_figures", 0); } catch (System.Exception) { return 0; } }

        /// <summary>CR-446: the battle motion kill switch (independent of the network flags).</summary>
        public static bool BattleMotionV2Enabled => Current.battle_motion_v2;
        /// <summary>CR-524: the owner decision of 2026-11-03: the closed beta ships skeletal-animated battle figures. A figure without a rig is unaffected.</summary>
        public static bool BattleSkeletalEnabled => Current.battle_skeletal;
        public static bool FigureAssetPackEnabled => Current.figure_asset_pack;
        public static bool HangWatchdogEnabled => Current.hang_watchdog && ReviewBuild.IsOn;

        public static bool SocialAndNetworkEnabled => Current.social_network;
        public static bool ClosedTestSandboxEnabled => Current.closed_test_sandbox;
        public static bool MalayReady => Current.ms_ready;      // MT-73

        /// <summary>MT-105: true when the language code is in the ready list. The ten new languages are hidden until their code is listed (and their table is translated).</summary>
        public static bool LanguageReady(string code)
        {
            string list = Current.ready_languages;
            if (string.IsNullOrEmpty(list) || string.IsNullOrEmpty(code)) return false;
            foreach (string part in list.Split(',')) if (string.Equals(part.Trim(), code, System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static bool LanguageOffered(string code)
        {
            string list = Current.offered_languages;
            if (string.IsNullOrWhiteSpace(list)) return true;
            if (string.IsNullOrEmpty(code)) return false;
            foreach (string part in list.Split(',')) if (string.Equals(part.Trim(), code, System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>One Cloud Code module gate (master switch AND the module's own flag).</summary>
        public static bool ModuleEnabled(Module m) => Current.Gate(m);

        /// <summary>Closed-test content ceiling. Missing or non-positive config keeps the safe default of chapters 1-3.</summary>
        public static int MaxCampaignChapter => Current.max_chapter > 0 ? Mathf.Clamp(Current.max_chapter, 1, 18) : 3;

        /// <summary>Real purchases can be offered: the Wallet gate is on, the flag is on, and the build has a store (Unity IAP behind MOD_STORE_IAP, or the review build's fake).</summary>
        public static bool StoreIapAvailable
        {
            get
            {
                if (!Current.Gate(Module.Wallet) || !Current.store_iap) return false;
#if MOD_STORE_IAP
                return true;
#else
                return ReviewBuild.IsOn;
#endif
            }
        }

        /// <summary>MT-59: Memory Expedition is shown when its flag is on, or in a review build (MOD_DEMO_DATA) with the preview flag set. Off in the beta defaults: no tile, no route.</summary>
        public static bool MemoryExpeditionVisible => Current.memory_expedition || (ReviewBuild.IsOn && Current.preview);

        /// <summary>CR-1520: the Battle Pass block on the Events screen. Off by default (a missing key reads false), review build or not.</summary>
        public static bool BattlePassVisible => Current.battle_pass;

        /// <summary>CR-1650: adaptive enemy HP and the adaptive-length battle rules. Off unless the key is true.</summary>
        private static int? _betaXpOverrideForTests;
        public const int MaxBetaXpMultiplier = 100;
        /// <summary>CR-1800: the card XP multiplier of a beta build (1 to 100; a missing, zero or negative value reads as 1).</summary>
        public static int BetaXpMultiplier { get { int v = _betaXpOverrideForTests ?? Current.beta_xp_multiplier; return v < 1 ? 1 : v > MaxBetaXpMultiplier ? MaxBetaXpMultiplier : v; } }
        public static void SetBetaXpMultiplierForTests(int? value) { _betaXpOverrideForTests = value; }

        private static bool? _ladders2OverrideForTests;
        /// <summary>CR-1757: the upgrade ladder of the seven Materials-only buildings in a real build. Off unless the key is true.</summary>
        public static bool BuildingLaddersV2Enabled => _ladders2OverrideForTests ?? Current.building_ladders_v2;
        public static void SetBuildingLaddersV2ForTests(bool? value) { _ladders2OverrideForTests = value; }

        private static bool? _tutorialV2OverrideForTests;
        /// <summary>CR-1988 (P2041): the data-driven tutorial encounters. Off unless the key is true.</summary>
        public static bool TutorialEncountersV2Enabled => _tutorialV2OverrideForTests ?? Current.tutorial_encounters_v2;
        public static void SetTutorialEncountersV2ForTests(bool? value) { _tutorialV2OverrideForTests = value; }

        private static bool? _cardSkillsOverrideForTests;
        /// <summary>CR-1700: card skills and skill levels. Off unless the key is true.</summary>
        public static bool CardSkillsEnabled => _cardSkillsOverrideForTests ?? Current.card_skills;
        public static void SetCardSkillsForTests(bool? value) { _cardSkillsOverrideForTests = value; }

        public static bool AdaptiveEnemyHpEnabled => ResolveAdaptive().on;

        public const string BattleV2Pref = "mod.battle_v2", BattleV2Arg = "-battle-v2";
        private static bool? _battleV2OverrideForTests;
        public static void SetBattleV2ForTests(bool? value) { _battleV2OverrideForTests = value; }
        /// <summary>P2410: Battle V2 on. Order: test hook, command line "-battle-v2 on|off", PlayerPrefs mod.battle_v2 (1 or 0), then Config/release_flags.json; in the Unity EDITOR the file value is ignored (false) so the existing tests and the editor keep the old rules until VS and CR move them.</summary>
        public static bool BattleV2Enabled
        {
            get
            {
                if (_battleV2OverrideForTests.HasValue) return _battleV2OverrideForTests.Value;
                string[] args = System.Environment.GetCommandLineArgs();
                for (int i = 0; i + 1 < args.Length; i++)
                    if (string.Equals(args[i], BattleV2Arg, System.StringComparison.OrdinalIgnoreCase)) { string v = args[i + 1]; if (v == "on" || v == "1" || v == "true") return true; if (v == "off" || v == "0" || v == "false") return false; }
                int pref = -1; try { pref = PlayerPrefs.GetInt(BattleV2Pref, -1); } catch (System.Exception) { }
                if (pref == 0 || pref == 1) return pref == 1;
                return !Application.isEditor && Current.battle_v2;
            }
        }
        public static bool BattleLastStandVisualEnabled => Current.battle_last_stand_visual;

        private static bool? _avatar3dOverrideForTests, _betaUnlockAllOverrideForTests;
        public static void SetAvatar3dHeroForTests(bool? value) { _avatar3dOverrideForTests = value; }
        public static void SetBetaUnlockAllForTests(bool? value) { _betaUnlockAllOverrideForTests = value; }
        /// <summary>P2506: the 3D hero on the Avatar screen. Default false (also when the file is missing): the painted 2D figure is shown.</summary>
        public static bool Avatar3dHeroEnabled => _avatar3dOverrideForTests ?? Current.avatar_3d_hero;
        /// <summary>P2506: closed-beta unlock-all for testing (Config/release_flags.json beta_unlock_all, true in the beta file). Like battle_v2 the EDITOR ignores the file value (the test overrides and "-beta-unlock-all on" still apply), so no existing EditMode test sees the gates open.</summary>
        public const string BetaUnlockAllArg = "-beta-unlock-all";
        public static bool BetaUnlockAllEnabled
        {
            get
            {
                if (_betaUnlockAllOverrideForTests.HasValue) return _betaUnlockAllOverrideForTests.Value;
                string[] args = System.Environment.GetCommandLineArgs();
                for (int i = 0; i + 1 < args.Length; i++)
                    if (string.Equals(args[i], BetaUnlockAllArg, System.StringComparison.OrdinalIgnoreCase)) { string v = args[i + 1]; return v == "on" || v == "1" || v == "true"; }
                return !Application.isEditor && Current.beta_unlock_all;
            }
        }
        public static bool ResearchSandboxEnabled => Current.research_sandbox;
        public static bool GuildResearchSandboxEnabled => Current.guild_research_sandbox;

        public const string AdaptiveHpPref = "mod.adaptive_hp", AdaptiveHpArg = "-adaptive-hp";
        private static bool _adaptiveLogged;
        /// <summary>CR-1690 (P1688 item 2): the resolved value and where it came from. Order: test hook, command line ("-adaptive-hp on" or "off", works in a built player), PlayerPrefs mod.adaptive_hp (1 or 0), then Config/release_flags.json (the built copy is the file under Resources, read at startup; it ships false). Logged once as "[FLAG] adaptive_enemy_hp=... source=...".</summary>
        public static (bool on, string source) ResolveAdaptive()
        {
            bool on; string source;
            if (_adaptiveOverrideForTests.HasValue) { on = _adaptiveOverrideForTests.Value; source = "test hook"; }
            else if (KillSwitch.RemoteRestricts("adaptive_enemy_hp")) { on = false; source = "kill-switch " + KillSwitch.ActiveSource; }      // CR-1988 (P2004): in a release build the remote restriction beats the command line and PlayerPrefs
            else if (TryAdaptiveArg(System.Environment.GetCommandLineArgs(), out bool arg)) { on = arg; source = "command line " + AdaptiveHpArg; }
            else
            {
                int pref = -1; try { pref = PlayerPrefs.GetInt(AdaptiveHpPref, -1); } catch (System.Exception) { }
                if (pref == 0 || pref == 1) { on = pref == 1; source = "PlayerPrefs " + AdaptiveHpPref; }
                else { on = Current.adaptive_enemy_hp; source = "Config/release_flags.json"; }
            }
            if (!_adaptiveLogged) { _adaptiveLogged = true; Debug.Log("[FLAG] adaptive_enemy_hp=" + on + " source=" + source); }
            return (on, source);
        }

        /// <summary>Reads "-adaptive-hp on|off|1|0|true|false" from an argument list (pure, testable).</summary>
        public static bool TryAdaptiveArg(string[] args, out bool value)
        {
            value = false;
            if (args == null) return false;
            for (int i = 0; i + 1 < args.Length; i++)
                if (string.Equals(args[i], AdaptiveHpArg, System.StringComparison.OrdinalIgnoreCase))
                {
                    string v = args[i + 1].ToLowerInvariant();
                    if (v == "on" || v == "1" || v == "true") { value = true; return true; }
                    if (v == "off" || v == "0" || v == "false") { value = false; return true; }
                }
            return false;
        }
        private static bool? _adaptiveOverrideForTests;
        /// <summary>CR-1655: test hook, forces only the adaptive_enemy_hp flag (null = follow the config again).</summary>
        public static void SetAdaptiveEnemyHpForTests(bool? value) { _adaptiveOverrideForTests = value; }

        /// <summary>MT-59: the same for Vein Relay.</summary>
        public static bool EmpireDefenseVisible => Current.empire_defense;
        public static bool VeinRelayVisible => Current.vein_relay || (ReviewBuild.IsOn && Current.preview);

        /// <summary>The build runs on fakes (MOD_DEMO_DATA). Compile-time: it cannot be turned on from the JSON.</summary>
        public static bool IsReviewBuild => ReviewBuild.IsOn;

        /// <summary>Tests only: force the master switch and the defaults that follow from it (null restores the default).</summary>
        public static void SetOverrideForTests(bool? value) { _override = value; _cached = null; _snapshotOverride = null; }

        /// <summary>Tests only: force an exact set of flags (null restores the default).</summary>
        public static void SetSnapshotForTests(Snapshot value) { _snapshotOverride = value; _cached = null; }
    }
}

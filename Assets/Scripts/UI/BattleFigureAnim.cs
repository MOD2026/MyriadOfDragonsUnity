using System;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>The combat events a skeletal battle figure reacts to (docs/SKELETAL_ANIMATION_PLAN_2026-10-24.md section 3).</summary>
    public enum BattleFigureEvent { Attack, Hit, Die }

    /// <summary>The four clips and the controller they live in. Plain names and plain functions so EditMode can test them (it cannot run an Animator).</summary>
    public static class BattleFigureAnim
    {
        public const string ControllerResource = "BattleFigures/BattleFigure";      // Resources/BattleFigures/BattleFigure.controller, built by the editor script
        // states
        public const string StateIdle = "Idle", StateAttack = "Attack", StateHit = "Hit", StateDeath = "Death";
        // parameters
        public const string ParamAttack = "Attack", ParamHit = "Hit", ParamDie = "Die", ParamSpeed = "Speed", ParamFeatured = "Featured";
        /// <summary>The animation event the Attack clip carries at the strike contact (the figure relays it to <see cref="BattleFigureEvents"/>).</summary>
        public const string ContactEventName = "Contact";

        public static readonly string[] StateNames = { StateIdle, StateAttack, StateHit, StateDeath };

        /// <summary>The Animator trigger a combat event sets.</summary>
        public static string TriggerFor(BattleFigureEvent ev)
        {
            switch (ev)
            {
                case BattleFigureEvent.Attack: return ParamAttack;
                case BattleFigureEvent.Hit: return ParamHit;
                default: return ParamDie;
            }
        }

        /// <summary>The state a clip role belongs to (the clip role names are the state names).</summary>
        public static string StateForRole(string role) => string.IsNullOrEmpty(role) ? null : Array.Find(StateNames, s => string.Equals(s, role, StringComparison.OrdinalIgnoreCase));

        /// <summary>The Animator speed for a battle speed multiplier (x1 / x2): the clips follow the battle speed, never below a floor.</summary>
        public static float AnimatorSpeed(float battleSpeedMultiplier) => Mathf.Clamp(battleSpeedMultiplier, 0.25f, 4f);

        /// <summary>A unit animates only when it is the featured attacker or target (BS-92); everyone else has its Animator switched off.</summary>
        public static bool AnimatorShouldRun(bool featured, bool reducedMotion) => featured && !reducedMotion;

        // ------------------------------------------------------------------ import rules (used by the editor postprocessor, kept here so they are testable)
        public const string SourceFolder = "Assets/BattleFigureSource/";

        public static bool IsFigureSourcePath(string assetPath)
        {
            return !string.IsNullOrEmpty(assetPath) && assetPath.Replace('\\', '/').StartsWith(SourceFolder, StringComparison.OrdinalIgnoreCase)
                && assetPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>CR-540: the card id of a per-figure clip file Assets/BattleFigureSource/&lt;card&gt;/&lt;file&gt;.fbx, or null for a file directly in the source folder (the shared clips).</summary>
        public static string CardOfClipFolder(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return null;
            string p = assetPath.Replace('\\', '/');
            if (!p.StartsWith(SourceFolder, StringComparison.OrdinalIgnoreCase)) return null;
            string rest = p.Substring(SourceFolder.Length);
            int slash = rest.IndexOf('/');
            return slash > 0 ? rest.Substring(0, slash).ToLowerInvariant() : null;
        }

        /// <summary>CR-529: the drop-in name of a skinned Mixamo body: Assets/BattleFigureSource/&lt;cardId&gt;_rigged.fbx.</summary>
        public const string RiggedSuffix = "_rigged";
        /// <summary>The card id of a "&lt;card&gt;_rigged.fbx" path, or null when the file is not a rigged body.</summary>
        public static string CardIdOfRigged(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return null;
            string s = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            return s.EndsWith(RiggedSuffix, StringComparison.OrdinalIgnoreCase) && s.Length > RiggedSuffix.Length ? s.Substring(0, s.Length - RiggedSuffix.Length).ToLowerInvariant() : null;
        }

        /// <summary>The role of a clip from its file name, or null: "undead_pirate_Idle.fbx", "Idle.fbx", "idle" all give Idle; "Attack", "Hit" (also "HitReaction"), "Death" likewise.</summary>
        public static string RoleOf(string fileNameOrStem)
        {
            if (string.IsNullOrEmpty(fileNameOrStem)) return null;
            string s = System.IO.Path.GetFileNameWithoutExtension(fileNameOrStem).ToLowerInvariant();
            if (s.EndsWith(RiggedSuffix)) return null;      // CR-529: "<card>_rigged.fbx" is a skinned body, never a clip ("cursed_soldier" would read as "die", "white_..." as "hit")
            if (s.Contains("idle")) return StateIdle;
            if (s.Contains("attack") || s.Contains("strike") || s.Contains("slash")) return StateAttack;
            if (s.Contains("death") || s.Contains("die") || s.Contains("dying")) return StateDeath;
            if (s.Contains("hit") || s.Contains("react")) return StateHit;
            return null;
        }

        /// <summary>Idle loops; Attack, Hit and Death play once.</summary>
        public static bool LoopsFor(string role) => string.Equals(role, StateIdle, StringComparison.OrdinalIgnoreCase);

        // ------------------------------------------------------------------ CR-450: the Mixamo clip timing (numbers live in Config/battle_motion.json, "figure")
        /// <summary>The frame at a time (rounded half up, so 0.55 s at 30 fps is frame 17, not banker's 16).</summary>
        public static int FrameAt(float seconds, float fps) => Mathf.FloorToInt(seconds * fps + 0.5f);

        /// <summary>The contact as a normalized time inside the TRIMMED clip [firstFrame, lastFrame] (importer events use normalized clip time, before any Animator speed).</summary>
        public static float TrimmedContactNormalized(float contactSourceSeconds, int firstFrame, int lastFrame, float fps)
        {
            float length = (lastFrame - firstFrame) / fps;
            return ContactNormalized(contactSourceSeconds - firstFrame / fps, length);
        }

        /// <summary>Real seconds from the start of the trimmed Attack clip to the contact at the Animator speed of the state.</summary>
        public static float ContactRealSeconds(float contactSourceSeconds, int firstFrame, int lastFrame, float fps, float stateSpeed)
        {
            float inClip = TrimmedContactNormalized(contactSourceSeconds, firstFrame, lastFrame, fps) * ((lastFrame - firstFrame) / fps);
            return inClip / Mathf.Max(0.01f, stateSpeed);
        }

        /// <summary>Real seconds a whole clip of <paramref name="sourceSeconds"/> takes at <paramref name="stateSpeed"/>.</summary>
        public static float PlayedSeconds(float sourceSeconds, float stateSpeed) => sourceSeconds / Mathf.Max(0.01f, stateSpeed);

        /// <summary>Imported clip events use NORMALIZED time: the contact second divided by the clip length (clamped to 0..1).</summary>
        public static float ContactNormalized(float contactSeconds, float clipLengthSeconds) => clipLengthSeconds <= 0.0001f ? 0f : Mathf.Clamp01(contactSeconds / clipLengthSeconds);
    }

}

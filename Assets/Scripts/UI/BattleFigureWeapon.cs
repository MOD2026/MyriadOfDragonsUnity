using System;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-451: weapon sockets for skeletal battle figures. The body is rigged WITHOUT its weapon (AN-32); the weapon is a separate static mesh parented to the hand bone, its file origin being the grip.
    /// Data: Config/battle_motion.json, block "weapons" (figureId, handSide, localPos, localEuler, scale). Prefab: Resources/BattleFigures/Weapons/&lt;figureId&gt;, loaded like the figure prefabs (never copied into Assets here).
    /// Everything is a no-op without an Animator, a data entry, a hand bone or a weapon prefab. Used only by skeletal figures, which sit behind battle_3d_figures (OFF).
    /// Note: with "Optimize Game Objects" the hand bone may be stripped from the hierarchy; if GetBoneTransform then returns null the weapon is simply not attached (check on the real rig).
    /// </summary>
    public static class BattleFigureWeapon
    {
        public const string ResourceRoot = "BattleFigures/Weapons/";
        public const string SocketName = "WeaponSocket";

        /// <summary>Test seam: how a weapon prefab is loaded.</summary>
        public static Func<string, GameObject> Loader = id => Resources.Load<GameObject>(ResourceRoot + id);

        public static BattleMotionData.Weapon EntryFor(string figureId)
        {
            BattleMotionData.Weapon[] all = BattleMotion.Data.weapons;
            if (string.IsNullOrEmpty(figureId) || all == null) return null;
            foreach (BattleMotionData.Weapon w in all) if (w != null && string.Equals(w.figureId, figureId, StringComparison.OrdinalIgnoreCase)) return w;
            return null;
        }

        /// <summary>The humanoid hand bone for a side ("left" selects the left hand, anything else the right).</summary>
        public static HumanBodyBones BoneFor(string handSide) => string.Equals(handSide, "left", StringComparison.OrdinalIgnoreCase) ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand;

        /// <summary>Parents the weapon to the bone and applies the data offsets (local position, rotation, uniform scale).</summary>
        public static void Place(Transform weapon, Transform bone, BattleMotionData.Weapon e)
        {
            if (weapon == null || bone == null || e == null) return;
            weapon.SetParent(bone, false);
            weapon.localPosition = e.localPos; weapon.localRotation = Quaternion.Euler(e.localEuler); weapon.localScale = Vector3.one * (e.scale <= 0f ? 1f : e.scale);
        }

        /// <summary>Attaches the weapon of <paramref name="figureId"/> through <paramref name="boneOf"/>; returns the weapon instance or null when anything is missing.</summary>
        public static Transform Attach(string figureId, Func<HumanBodyBones, Transform> boneOf)
        {
            BattleMotionData.Weapon e = EntryFor(figureId);
            if (e == null || boneOf == null) return null;
            Transform bone = boneOf(BoneFor(e.handSide));
            if (bone == null) return null;
            GameObject prefab = Loader != null ? Loader(figureId) : null;
            if (prefab == null) return null;
            GameObject w = UnityEngine.Object.Instantiate(prefab); w.name = SocketName;
            foreach (Animator a in w.GetComponentsInChildren<Animator>(true)) a.enabled = false;      // a static mesh: nothing animates it
            Place(w.transform, bone, e);
            return w.transform;
        }

        /// <summary>The Animator overload: the bone comes from the humanoid avatar. A null Animator (static baked figure) is a no-op.</summary>
        public static Transform Attach(string figureId, Animator anim) => anim == null || anim.avatar == null || !anim.avatar.isHuman ? null : Attach(figureId, anim.GetBoneTransform);      // CR-521: GetBoneTransform on an Animator with no humanoid Avatar logs the error "Avatar is null"; there is no hand bone to find, so no weapon
    }
}

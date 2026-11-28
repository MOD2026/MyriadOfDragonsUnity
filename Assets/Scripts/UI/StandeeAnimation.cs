using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-105: the sidecar JSON of one AN sprite sheet (Assets/Resources/UI/Standees/Anim/Standee_Anim_{clip}_{id}.json). Only the fields the player needs.</summary>
    [System.Serializable]
    public sealed class StandeeSheetInfo
    {
        public float fps = 12f;
        public int frames = 1, cols = 1, rows = 1, cellW = 1, cellH = 1;
        public bool loop = true;
    }

    /// <summary>CR-105: plain frame arithmetic for the grid sheets (no Unity objects). Frame 0 is the TOP-LEFT cell; frames run left to right, then down.</summary>
    public static class StandeeAnimMath
    {
        /// <summary>The frame shown at <paramref name="time"/> seconds: loops, or holds the last frame when not looping. Never outside 0..frames-1.</summary>
        public static int FrameIndex(float time, float fps, int frames, bool loop)
        {
            if (frames <= 1 || fps <= 0f || time <= 0f) return 0;
            int raw = Mathf.FloorToInt(time * fps);
            return loop ? raw % frames : Mathf.Min(raw, frames - 1);
        }

        public static float Duration(int frames, float fps) => fps > 0f ? frames / fps : 0f;

        /// <summary>CC12 2026-10-15: whole-pixel rect for a normalised cell, clamped INSIDE the texture. A sheet whose height does not divide by its rows (2048x917 / 3 rows) made the float rect end at 917.0001, so Sprite.Create threw ArgumentException from battle refresh and broke every battle that showed such a standee.</summary>
        public static Rect PixelRect(Rect uv, int texWidth, int texHeight)
        {
            float x = Mathf.Clamp(Mathf.Round(uv.x * texWidth), 0f, texWidth - 1f);
            float y = Mathf.Clamp(Mathf.Round(uv.y * texHeight), 0f, texHeight - 1f);
            float w = Mathf.Clamp(Mathf.Round(uv.width * texWidth), 1f, texWidth - x);
            float h = Mathf.Clamp(Mathf.Round(uv.height * texHeight), 1f, texHeight - y);
            return new Rect(x, y, w, h);
        }

        /// <summary>The cell of <paramref name="index"/> in normalised texture space (0..1, y up), so it is correct whatever size the texture was imported at.</summary>
        public static Rect FrameUv(int index, int cols, int rows)
        {
            int c = index % Mathf.Max(1, cols), r = index / Mathf.Max(1, cols);
            return new Rect(c / (float)cols, 1f - (r + 1) / (float)rows, 1f / cols, 1f / rows);
        }
    }

    public enum StandeeClip { Idle, Reaction }

    /// <summary>
    /// CR-105: the figure's animation state machine, plain and testable: Idle (loops) -> Reaction (plays once) -> Idle. <see cref="Trigger"/> starts the reaction (ignored while one is playing, ignored without a
    /// reaction clip); <see cref="Advance"/> moves time. Reduced Motion: the machine stays in Idle at time 0, which is the first idle frame.
    /// </summary>
    public sealed class StandeeAnimState
    {
        public readonly int IdleFrames, ReactionFrames;
        public readonly float IdleFps, ReactionFps;
        public StandeeClip Clip { get; private set; } = StandeeClip.Idle;
        public float Time { get; private set; }
        public bool ReducedMotion;

        public StandeeAnimState(int idleFrames, float idleFps, int reactionFrames, float reactionFps)
        {
            IdleFrames = idleFrames; IdleFps = idleFps; ReactionFrames = reactionFrames; ReactionFps = reactionFps;
        }

        public bool HasReaction => ReactionFrames > 0;

        public bool Trigger()
        {
            if (ReducedMotion || !HasReaction || Clip == StandeeClip.Reaction) return false;
            Clip = StandeeClip.Reaction; Time = 0f; return true;
        }

        public void Advance(float dt)
        {
            if (ReducedMotion) { Clip = StandeeClip.Idle; Time = 0f; return; }
            Time += dt;
            if (Clip == StandeeClip.Reaction && Time >= StandeeAnimMath.Duration(ReactionFrames, ReactionFps))
            {
                Clip = StandeeClip.Idle; Time = 0f;                                          // chain straight back to the idle loop (a small snap is acceptable)
            }
        }

        /// <summary>The frame index inside the CURRENT clip's sheet.</summary>
        public int Frame => Clip == StandeeClip.Reaction
            ? StandeeAnimMath.FrameIndex(Time, ReactionFps, ReactionFrames, false)
            : StandeeAnimMath.FrameIndex(Time, IdleFps, IdleFrames, true);
    }

    /// <summary>CR-105: the sliced sprites of one card's idle + (optional) reaction sheets, plus the state machine that picks the frame.</summary>
    public sealed class StandeeAnimPlayer
    {
        public readonly Sprite[] Idle, Reaction;
        public readonly Vector2 CellSize;
        public readonly StandeeAnimState State;
        private readonly int _generation;

        /// <summary>CR-107: true once <see cref="StandeeAnimLibrary.ReleaseAll"/> has unloaded the sheets this player points at (the figure must stop using them).</summary>
        public bool Stale => _generation != StandeeAnimLibrary.Generation;

        public StandeeAnimPlayer(Sprite[] idle, StandeeSheetInfo idleInfo, Sprite[] reaction, StandeeSheetInfo reactionInfo)
        {
            _generation = StandeeAnimLibrary.Generation;
            Idle = idle; Reaction = reaction;
            CellSize = new Vector2(idleInfo.cellW, idleInfo.cellH);
            State = new StandeeAnimState(idle.Length, idleInfo.fps, reaction != null ? reaction.Length : 0, reactionInfo != null ? reactionInfo.fps : 0f);
        }

        public Sprite Current => State.Clip == StandeeClip.Reaction && Reaction != null ? Reaction[Mathf.Min(State.Frame, Reaction.Length - 1)] : Idle[Mathf.Min(State.Frame, Idle.Length - 1)];
    }

    /// <summary>
    /// CR-105: loads the AN sheets of a card (cached). A figure gets an animation only when its IDLE sheet exists and is marked looping (the goblin idle is "held", so goblins keep the code-only idle);
    /// the select/reaction sheet is optional. Sprites are sliced from normalised cell rectangles of the loaded texture (so a downscaled import still slices correctly), pivot bottom-centre.
    /// </summary>
    public static class StandeeAnimLibrary
    {
        public const string Root = "UI/Standees/Anim/Standee_Anim_";
        private static readonly Dictionary<string, StandeeAnimPlayer> Cache = new Dictionary<string, StandeeAnimPlayer>();
        private static readonly HashSet<string> Missing = new HashSet<string>();
        private static readonly List<Texture2D> LoadedTextures = new List<Texture2D>();
        private static readonly List<Sprite> LoadedSprites = new List<Sprite>();

        /// <summary>Bumped by <see cref="ReleaseAll"/>; a player built before the bump is <see cref="StandeeAnimPlayer.Stale"/>.</summary>
        public static int Generation { get; private set; }

        /// <summary>How many sheet textures are currently loaded (a test / diagnostic reads it).</summary>
        public static int LoadedSheetCount => LoadedTextures.Count;

        /// <summary>
        /// CR-107: sheets are loaded lazily, when the first figure of a card is built on the board, and stay loaded for the whole battle (rebuilding the tiles every tick must not reload 20 MB sheets).
        /// Called when the Battle canvas is hidden (the battle is over): destroys the sliced sprites and unloads every sheet texture, so the sheets cost no memory outside a battle.
        /// </summary>
        public static void ReleaseAll()
        {
            if (LoadedTextures.Count == 0 && LoadedSprites.Count == 0) { Cache.Clear(); return; }
            Generation++;
            foreach (Sprite s in LoadedSprites)
            {
                if (s == null) continue;
                if (Application.isPlaying) Object.Destroy(s); else Object.DestroyImmediate(s);   // EditMode forbids Destroy (CC12 2026-10-15: FR-66b, ~40 battle tests logged this as an unhandled error)
            }
            foreach (Texture2D tex in LoadedTextures) if (tex != null) Resources.UnloadAsset(tex);
            LoadedSprites.Clear(); LoadedTextures.Clear(); Cache.Clear();
        }

        /// <summary>
        /// CR-495: the 2D animation sheets are no longer packed in the build (they moved to Assets/_ArchiveNotInBuild/StandeeAnim, 5.75 MB). True and a player when the card still has a packed idle sheet; otherwise false and the caller keeps the static standee image
        /// (the animation was only a nicety; 76 cards have a baked 3D figure and the rest keep the code-only idle). Never throws.
        /// </summary>
        public static bool TryGet(string cardId, out StandeeAnimPlayer player)
        {
            player = null;
            try { player = Create(cardId); } catch (System.Exception) { player = null; }
            return player != null;
        }

        /// <summary>A NEW player (own state) for the card, or null when it has no usable idle sheet. Sprites are shared between players; the state machine is per figure.</summary>
        public static StandeeAnimPlayer Create(string cardId)
        {
            if (string.IsNullOrEmpty(cardId) || Missing.Contains(cardId)) return null;
            if (!Cache.TryGetValue(cardId, out StandeeAnimPlayer proto))
            {
                proto = Load(cardId);
                if (proto == null) { Missing.Add(cardId); return null; }
                Cache[cardId] = proto;
            }
            StandeeSheetInfo idleInfo = new StandeeSheetInfo { fps = proto.State.IdleFps, cellW = (int)proto.CellSize.x, cellH = (int)proto.CellSize.y };
            StandeeSheetInfo reactInfo = proto.Reaction != null ? new StandeeSheetInfo { fps = proto.State.ReactionFps } : null;
            return new StandeeAnimPlayer(proto.Idle, idleInfo, proto.Reaction, reactInfo);
        }

        private static StandeeAnimPlayer Load(string cardId)
        {
            Sprite[] idle = LoadClip("idle", cardId, requireLoop: true, out StandeeSheetInfo idleInfo) ?? LoadClip("walk", cardId, requireLoop: true, out idleInfo);      // CR-177: the AN walk strips (archer_elf, goblin_caster, necromancer) play as the figure's loop
            if (idle == null) return null;
            Sprite[] reaction = LoadClip("select", cardId, requireLoop: false, out StandeeSheetInfo reactInfo);
            return new StandeeAnimPlayer(idle, idleInfo, reaction, reactInfo);
        }

        private static Sprite[] LoadClip(string clip, string cardId, bool requireLoop, out StandeeSheetInfo info)
        {
            info = null;
            string path = Root + clip + "_" + cardId;
            TextAsset json = Resources.Load<TextAsset>(path);
            Texture2D tex = Resources.Load<Texture2D>(path);
            if (json == null || tex == null) return null;
            info = JsonUtility.FromJson<StandeeSheetInfo>(json.text);
            if (info == null || info.frames < 1 || info.cols < 1 || info.rows < 1 || (requireLoop && !info.loop))
            {
                Resources.UnloadAsset(tex);                                           // a sheet we will not play must not stay in memory
                return null;
            }
            LoadedTextures.Add(tex);
            var sprites = new Sprite[info.frames];
            for (int i = 0; i < sprites.Length; i++)
            {
                Rect uv = StandeeAnimMath.FrameUv(i, info.cols, info.rows);
                Rect px = StandeeAnimMath.PixelRect(uv, tex.width, tex.height);
                sprites[i] = Sprite.Create(tex, px, new Vector2(0.5f, 0f), 100f, 0u, SpriteMeshType.FullRect);
                sprites[i].name = clip + "_" + cardId + "_" + i;
                LoadedSprites.Add(sprites[i]);
            }
            return sprites;
        }
    }
}

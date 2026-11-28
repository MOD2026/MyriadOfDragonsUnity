using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;

namespace MyriadOfDragons.UI
{
    public enum ChapterCinematicKind
    {
        Opening,
        Closing,
    }

    [Serializable]
    public sealed class ChapterCinematicManifestEntry
    {
        public int Chapter;
        public ChapterCinematicKind Kind;
        public string ClipResourcePath;
        public string StillKeyArtResourcePath;

        public ChapterCinematicManifestEntry(int chapter, ChapterCinematicKind kind,
            string clipResourcePath, string stillKeyArtResourcePath)
        {
            Chapter = chapter;
            Kind = kind;
            ClipResourcePath = clipResourcePath;
            StillKeyArtResourcePath = stillKeyArtResourcePath;
        }
    }

    /// <summary>One data source for optional chapter opening/closing clips. Missing clips are
    /// intentional: callers use StillKeyArtResourcePath and then the existing completion gate. The
    /// four Chapter 1 MP4s are optional repository sidecars outside Resources; a null loader result
    /// is therefore a normal skip, never a failed Story state.</summary>
    public static class ChapterCinematicManifest
    {
        private static readonly List<ChapterCinematicManifestEntry> Entries = BuildEntries();

        public static IReadOnlyList<ChapterCinematicManifestEntry> All => Entries;

        public static bool TryGet(int chapter, ChapterCinematicKind kind,
            out ChapterCinematicManifestEntry entry)
        {
            entry = null;
            for (int i = 0; i < Entries.Count; i++)
            {
                if (Entries[i].Chapter != chapter || Entries[i].Kind != kind) continue;
                entry = Entries[i];
                return true;
            }
            return false;
        }

        private static List<ChapterCinematicManifestEntry> BuildEntries()
        {
            var entries = new List<ChapterCinematicManifestEntry>(34);
            for (int chapter = 2; chapter <= 18; chapter++)
            {
                string root = "Cinematics/Chapter" + chapter;
                entries.Add(new ChapterCinematicManifestEntry(
                    chapter, ChapterCinematicKind.Opening,
                    root + "/Opening/Chapter" + chapter + "Opening",
                    root + "/Opening/Chapter" + chapter + "OpeningStill"));
                entries.Add(new ChapterCinematicManifestEntry(
                    chapter, ChapterCinematicKind.Closing,
                    root + "/Closing/Chapter" + chapter + "Closing",
                    root + "/Closing/Chapter" + chapter + "ClosingStill"));
            }
            return entries;
        }
    }

    /// <summary>One playable cinematic: either an imported VideoClip (Resources) or a URL/path to an
    /// .mp4 under StreamingAssets. Null from <see cref="ChapterCinematicSidecar.Load"/> means "not shipped".</summary>
    public sealed class ChapterCinematicSource
    {
        /// <summary>Nominal length used only when the source is a URL (a URL has no known length). Completion
        /// is always driven by the player's real loopPointReached callback, never by this value.</summary>
        public const float UnknownDurationSeconds = 8f;

        public VideoClip Clip;
        public string Url;

        public float DurationSeconds => Clip != null ? (float)Clip.length : UnknownDurationSeconds;

        public void ApplyTo(VideoPlayer player)
        {
            if (Clip != null)
            {
                player.source = VideoSource.VideoClip;
                player.clip = Clip;
            }
            else
            {
                player.source = VideoSource.Url;
                player.url = Url;
            }
        }
    }

    /// <summary>Finds the four Chapter 1 opening MP4s. They ship as raw files under
    /// Assets/StreamingAssets/Cinematics/... (not as Resources VideoClips), so every platform (Windows,
    /// Android, Editor) resolves them the same way: Application.streamingAssetsPath + key + ".mp4".
    /// A VideoClip in Resources with the same key still wins if one is ever added.</summary>
    public static class ChapterCinematicSidecar
    {
        public const string Extension = ".mp4";

        public static ChapterCinematicSource Load(string resourcePath, IChapterCinematicClipLoader loader = null)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            VideoClip clip = (loader ?? new ResourcesChapterCinematicClipLoader()).Load(resourcePath);
            if (clip != null) return new ChapterCinematicSource { Clip = clip };
            string url = ResolveUrl(resourcePath);
            return url != null ? new ChapterCinematicSource { Url = url } : null;
        }

        /// <summary>Android StreamingAssets live inside the APK (a jar: URL), so File.Exists cannot see
        /// them; the path is returned unchecked there and a missing file surfaces through
        /// VideoPlayer.errorReceived, which callers treat as "clip finished". Everywhere else the
        /// file must exist.</summary>
        public static string ResolveUrl(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            string root = Application.streamingAssetsPath;
            if (string.IsNullOrEmpty(root)) return null;
            string url = root + "/" + resourcePath + Extension;
            if (Application.platform == RuntimePlatform.Android) return url;
            try { return System.IO.File.Exists(url) ? url : null; }
            catch (Exception) { return null; }
        }
    }

    public interface IChapterCinematicClipLoader
    {
        VideoClip Load(string clipResourcePath);
    }

    /// <summary>Current Resources implementation. D6 can replace this one class with an
    /// asset-pack/Addressables implementation without changing the player or manifest.</summary>
    public sealed class ResourcesChapterCinematicClipLoader : IChapterCinematicClipLoader
    {
        public VideoClip Load(string clipResourcePath)
        {
            if (string.IsNullOrEmpty(clipResourcePath)) return null;
            return Resources.Load<VideoClip>(clipResourcePath);
        }
    }
}

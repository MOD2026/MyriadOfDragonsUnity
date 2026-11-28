using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace MyriadOfDragons.Metagame
{
    /// <summary>
    /// CR-1988 (P2004): the client side of the closed-beta kill-switch channel (MT contract v1): the last-good cache (atomic file, never overwritten by anything invalid), the processing of one fetch result, the startup overlay on the bundled flags, the log lines, and the background fetch.
    /// The decisions live in <see cref="KillSwitchCore"/>; this class adds files and the network. A remote document can only RESTRICT; a failed fetch can never turn anything on; the last-good cache does not expire; a valid new document is applied at the NEXT launch or on a safe return to Home (<see cref="ReleaseFlags.RefreshRemoteOverlay"/>), never in an active battle.
    /// </summary>
    public static class KillSwitch
    {
        public enum Outcome { Accepted, Unchanged, NotModified, RejectedInvalid, RejectedOlder, RejectedReusedGeneration, TransportFailed }

        public readonly struct TransportResult
        {
            public readonly int Status; public readonly string Body, ETag;
            public TransportResult(int status, string body, string etag) { Status = status; Body = body; ETag = etag; }
            /// <summary>A timeout, a connection error, or a redirect to another host.</summary>
            public static TransportResult Failed => new TransportResult(0, null, null);
        }

        public sealed class Cached { public KillSwitchCore.Document Doc; public string Raw, Hash, ETag; public long Generation => Doc != null ? Doc.Generation : 0; }

        private static string _dirOverride;
        public static void OverrideDirectoryForTests(string dir) { _dirOverride = dir; _active = null; _activeLoaded = false; _activeSource = "bundled"; }
        private static string Dir => _dirOverride ?? Application.persistentDataPath;
        public static string CachePath => Path.Combine(Dir, KillSwitchCore.CacheFileName);
        private static string EtagPath => CachePath + ".etag";

        /// <summary>The build channel of the document to read: a development build or the editor reads staging, a player release build reads release.</summary>
        public static string Channel => Application.isEditor || Debug.isDebugBuild ? KillSwitchCore.Staging : KillSwitchCore.Release;

        // ---------------- the cache (atomic, last-good) ----------------

        /// <summary>Writes the text atomically: a temporary file in the same folder, flushed, then replaced over the target (or moved into place). A failure leaves the previous file untouched and returns false.</summary>
        public static bool WriteAtomic(string path, string text)
        {
            string tmp = path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None)) { byte[] b = new UTF8Encoding(false).GetBytes(text ?? string.Empty); fs.Write(b, 0, b.Length); fs.Flush(true); }
                if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
                return true;
            }
            catch (Exception) { try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { } return false; }
        }

        /// <summary>The last-good cache for a channel, or null when there is none or it does not validate (a corrupt or foreign file is never trusted).</summary>
        public static Cached ReadCache(string channel)
        {
            try
            {
                if (!File.Exists(CachePath)) return null;
                string raw = File.ReadAllText(CachePath, Encoding.UTF8);
                if (!KillSwitchCore.TryParse(raw, channel, out KillSwitchCore.Document doc, out _)) return null;
                string etag = File.Exists(EtagPath) ? File.ReadAllText(EtagPath, Encoding.UTF8).Trim() : null;
                return new Cached { Doc = doc, Raw = raw, Hash = KillSwitchCore.HashOf(raw), ETag = string.IsNullOrEmpty(etag) ? null : etag };
            }
            catch (Exception) { return null; }
        }

        // ---------------- one fetch result ----------------

        /// <summary>
        /// Handles one transport result. 200 with a valid document is judged by the generation rule and persisted atomically when accepted; 304 keeps the current document; a timeout, any other status, an invalid body, a rollback or a reused generation keep the good cache untouched.
        /// </summary>
        public static Outcome Process(TransportResult r, string channel)
        {
            if (r.Status == 304) return Outcome.NotModified;
            if (r.Status != 200 || r.Body == null) return Outcome.TransportFailed;
            if (!KillSwitchCore.TryParse(r.Body, channel, out KillSwitchCore.Document doc, out _)) return Outcome.RejectedInvalid;
            Cached cached = ReadCache(channel);
            string hash = KillSwitchCore.HashOf(r.Body);
            switch (KillSwitchCore.Decide(cached != null ? cached.Generation : 0, cached != null ? cached.Hash : null, doc.Generation, hash))
            {
                case KillSwitchCore.Decision.RejectOlder: return Outcome.RejectedOlder;
                case KillSwitchCore.Decision.RejectReusedGeneration: return Outcome.RejectedReusedGeneration;
                case KillSwitchCore.Decision.KeepSame: return Outcome.Unchanged;
                default:
                    if (!WriteAtomic(CachePath, r.Body)) return Outcome.TransportFailed;
                    if (!string.IsNullOrEmpty(r.ETag)) WriteAtomic(EtagPath, r.ETag); else { try { if (File.Exists(EtagPath)) File.Delete(EtagPath); } catch (Exception) { } }
                    _fetchedThisSession = doc; return Outcome.Accepted;
            }
        }

        // ---------------- the active overlay (startup resolution) ----------------

        private static KillSwitchCore.Document _active, _fetchedThisSession; private static bool _activeLoaded; private static string _activeSource = "bundled";

        /// <summary>The document in force: loaded ONCE from the cache at startup (the last-good cache never expires). A document fetched later is applied by <see cref="ReloadActive"/>.</summary>
        public static KillSwitchCore.Document ActiveDocument
        {
            get
            {
                if (_activeLoaded) return _active;
                _activeLoaded = true;
                Cached c = ReadCache(Channel);
                _active = c != null ? c.Doc : null; _activeSource = c != null ? "cache" : "bundled";
                return _active;
            }
        }

        /// <summary>Re-reads the cache (a safe return to Home): the newly accepted document, if any, starts to apply; the source is reported as remote when it was fetched in this session.</summary>
        public static void ReloadActive()
        {
            Cached c = ReadCache(Channel);
            _active = c != null ? c.Doc : null; _activeLoaded = true;
            _activeSource = c == null ? "bundled" : (_fetchedThisSession != null && _fetchedThisSession.Generation == c.Generation ? "remote" : "cache");
        }

        /// <summary>The flags with the document in force applied. A player build only: in the editor and in EditMode tests the overlay is not read (a leftover cache file must never change a test); tests call <see cref="KillSwitchCore.Apply"/> directly.</summary>
        public static ReleaseFlags.Snapshot ApplyActive(ReleaseFlags.Snapshot bundled)
        {
            if (Application.isEditor) return bundled;
            KillSwitchCore.Document doc = ActiveDocument;
            ReleaseFlags.Snapshot resolved = KillSwitchCore.Apply(bundled, doc);
            Debug.Log(string.Join("\n", FlagLogLines(resolved, doc, _activeSource)));
            return resolved;
        }

        /// <summary>True when the document in force restricts the key and this is not a development build: in a release build the remote restriction beats every local override (command line, PlayerPrefs).</summary>
        public static bool RemoteRestricts(string key) => !Application.isEditor && !Debug.isDebugBuild && KillSwitchCore.Restricts(ActiveDocument, key);

        public static string ActiveSource => _activeSource;

        /// <summary>One non-sensitive line per resolved key: "[FLAG] name=value source=remote|cache|bundled" (pure).</summary>
        public static IReadOnlyList<string> FlagLogLines(ReleaseFlags.Snapshot resolved, KillSwitchCore.Document doc, string docSource)
        {
            var lines = new List<string>();
            foreach (string key in KillSwitchCore.Whitelist.Keys)
            {
                object v = typeof(ReleaseFlags.Snapshot).GetField(key)?.GetValue(resolved);
                string value = v is bool b ? (b ? "true" : "false") : Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
                string source = KillSwitchCore.Restricts(doc, key) ? (docSource == "remote" ? "remote" : "cache") : "bundled";
                lines.Add("[FLAG] " + key + "=" + value + " source=" + source);
            }
            return lines;
        }

        public static void ResetForTests() { _active = null; _fetchedThisSession = null; _activeLoaded = false; _activeSource = "bundled"; _dirOverride = null; }

        // ---------------- the background fetch ----------------

        public interface ITransport { IEnumerator Fetch(string url, string etag, int timeoutSeconds, Action<TransportResult> done); }

        /// <summary>UnityWebRequest GET with the 4 second timeout and If-None-Match; a redirect to another host is a failure.</summary>
        public sealed class UnityTransport : ITransport
        {
            public IEnumerator Fetch(string url, string etag, int timeoutSeconds, Action<TransportResult> done)
            {
                using (UnityWebRequest req = UnityWebRequest.Get(url))
                {
                    req.timeout = timeoutSeconds;
                    if (!string.IsNullOrEmpty(etag)) req.SetRequestHeader("If-None-Match", etag);
                    yield return req.SendWebRequest();
                    bool sameHost = true; try { sameHost = new Uri(req.url).Host == new Uri(url).Host; } catch (Exception) { sameHost = false; }
                    if (!sameHost || (req.result != UnityWebRequest.Result.Success && req.responseCode != 304)) { done(TransportResult.Failed); yield break; }
                    done(new TransportResult((int)req.responseCode, req.responseCode == 304 ? null : req.downloadHandler.text, req.GetResponseHeader("ETag")));
                }
            }
        }

        private static bool _fetchStarted;

        /// <summary>Starts ONE background fetch per launch, outside the SocialAndNetworkEnabled gate (a kill decision must not depend on the network switch). No-op in the editor and in tests. A failure changes nothing.</summary>
        public static void StartBackgroundFetch(MonoBehaviour host, ITransport transport = null)
        {
            if (host == null || _fetchStarted || Application.isEditor || !Application.isPlaying) return;
            _fetchStarted = true; host.StartCoroutine(FetchOnce(transport ?? new UnityTransport()));
        }

        public static IEnumerator FetchOnce(ITransport transport, Action<Outcome> finished = null)
        {
            string channel = Channel; Cached cached = ReadCache(channel); TransportResult result = TransportResult.Failed;
            yield return transport.Fetch(KillSwitchCore.UrlFor(channel), cached != null ? cached.ETag : null, KillSwitchCore.TimeoutSeconds, r => result = r);
            Outcome outcome = Process(result, channel);
            Debug.Log("[FLAG] kill-switch fetch " + outcome + " channel=" + channel);
            finished?.Invoke(outcome);
        }
    }
}

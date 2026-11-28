using System;
using System.Security.Cryptography;
using System.Text;
using System.IO;
using MyriadOfDragons.UI;
using Unity.Services.Authentication;
using UnityEngine;

namespace MyriadOfDragons.Metagame
{
    public static class ExternalLink
    {
        // EditMode coverage seam; the production default goes through ShowDefaultToast below.
        public static Action<string> DefaultToastForTests;

        public static bool Open(string url, Func<ApplicationNetworkReachability> reachability = null, Action<string> opener = null, Action<string> toast = null)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            ApplicationNetworkReachability state = reachability != null ? reachability() : (ApplicationNetworkReachability)Application.internetReachability;
            if (state == ApplicationNetworkReachability.NotReachable)
            {
                string message = StringTable.T("link.offline", "No internet connection. Please try again later.");
                if (toast != null) toast(message); else ShowDefaultToast("link.offline", message);
                return false;
            }
            if (opener != null) opener(url); else Application.OpenURL(url);
            return true;
        }

        public static void ShowDefaultToast(string key, string message)      // P536: public so other screens (the Embassy donate) reuse the one toast
        {
            if (DefaultToastForTests != null)
            {
                DefaultToastForTests(key);
                return;
            }

            Canvas top = null;
            foreach (Canvas candidate in UnityEngine.Object.FindObjectsOfType<Canvas>())
            {
                if (candidate == null || !candidate.isActiveAndEnabled) continue;
                if (top == null || candidate.sortingOrder >= top.sortingOrder) top = candidate;
            }
            if (top == null || string.IsNullOrEmpty(message)) return;

            Transform old = top.transform.Find("ExternalLinkToast");
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            GameObject go = new GameObject("ExternalLinkToast", typeof(RectTransform), typeof(ExternalLinkToastLifetime));
            go.transform.SetParent(top.transform, false);
            go.transform.SetAsLastSibling();
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -96f);
            rect.sizeDelta = new Vector2(1100f, 88f);

            UnityEngine.UI.Image plate = go.AddComponent<UnityEngine.UI.Image>();
            plate.sprite = Resources.Load<Sprite>("UI/Chrome3DV1/pieces/Toast_Plate");
            plate.color = Color.white;
            plate.preserveAspect = false;
            plate.raycastTarget = false;
            plate.enabled = plate.sprite != null;

            UnityEngine.UI.Text label = UISharedFoundation.CreateText(go.transform, "Message", message, UITextRole.Body,
                TextAnchor.MiddleCenter, new Color(0.98f, 0.94f, 0.84f, 1f), true, new Vector2(1040f, 64f));
            label.fontSize = 24;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 18;
            label.resizeTextMaxSize = 24;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.raycastTarget = false;
            UISharedFoundation.StretchFull(label.rectTransform);
        }

        private sealed class ExternalLinkToastLifetime : MonoBehaviour
        {
            private float _until;
            private void Awake() => _until = Time.unscaledTime + 4f;
            private void Update() { if (Time.unscaledTime >= _until) Destroy(gameObject); }
        }
    }

    public enum ApplicationNetworkReachability { NotReachable = 0, ReachableViaCarrierDataNetwork = 1, ReachableViaLocalAreaNetwork = 2 }

    /// <summary>MT-100: the closed-test feedback link. Settings > Send feedback opens the tester form URL (Resources/Config/feedback_url.json) with the app version, device model, OS version, language and a hash of the player id as query parameters;
    /// Copy diagnostics puts the same facts on the clipboard. An empty or invalid URL hides the button. No personal data: the player id is only ever sent as a salted hash, and this class makes no network call of its own.</summary>
    /// <summary>
    /// CR-608 (P608): after the feedback form was opened, the first time the app is focused again shows ONE toast "Thank you for your feedback" (key feedback.thanks), then disarms. It only arms from
    /// <see cref="FeedbackLink.OpenForm"/> (so never with an empty URL) and only counts a return after the app really lost focus / paused.
    /// </summary>
    public sealed class FeedbackReturnWatcher : MonoBehaviour
    {
        private static FeedbackReturnWatcher _instance;
        private bool _armed, _left;

        /// <summary>Test seam: what the toast does (default: the shared ExternalLink toast).</summary>
        public static System.Action<string, string> ToastForTests;

        public static void Arm()
        {
            if (!Application.isPlaying) return;
            if (_instance == null) { var go = new GameObject("FeedbackReturnWatcher"); DontDestroyOnLoad(go); _instance = go.AddComponent<FeedbackReturnWatcher>(); }
            _instance._armed = true; _instance._left = false;
        }

        /// <summary>Plain rule: the focus / pause change that decides the toast. Returns true exactly once per arm, on the return.</summary>
        public bool OnFocusChange(bool hasFocus)
        {
            if (!_armed) return false;
            if (!hasFocus) { _left = true; return false; }
            if (!_left) return false;
            _armed = false; _left = false;
            string msg = StringTable.T("feedback.thanks", "Thank you for your feedback");
            if (ToastForTests != null) ToastForTests("feedback.thanks", msg); else ExternalLink.ShowDefaultToast("feedback.thanks", msg);
            return true;
        }

        private void OnApplicationFocus(bool hasFocus) { OnFocusChange(hasFocus); }
        private void OnApplicationPause(bool paused) { OnFocusChange(!paused); }
    }

    public static class FeedbackLink
    {
        public const string ConfigResource = "Config/feedback_url";
        public const string HashSalt = "myriad-feedback-v1";
        public const int HashLength = 12;

        [Serializable] private sealed class Config { public string url; }

        public sealed class Facts
        {
            public string AppVersion = string.Empty, Device = string.Empty, Os = string.Empty, Language = string.Empty, PlayerHash = string.Empty;
        }

        /// <summary>The URL from the config text, or empty when the text is missing, unreadable, or not an http(s) address.</summary>
        public static string UrlFromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return string.Empty;
            string url;
            try { url = JsonUtility.FromJson<Config>(json)?.url; } catch (Exception) { return string.Empty; }
            return IsWebAddress(url) ? url.Trim() : string.Empty;
        }

        /// <summary>CR-435: tests set this to stand in for the config file (null = read the real config).</summary>
        public static string UrlOverrideForTests;

        public static string ConfiguredUrl()
        {
            if (UrlOverrideForTests != null) return IsWebAddress(UrlOverrideForTests) ? UrlOverrideForTests.Trim() : string.Empty;
            TextAsset asset = Resources.Load<TextAsset>(ConfigResource);
            return asset == null ? string.Empty : UrlFromJson(asset.text);
        }

        /// <summary>The Send feedback button is drawn only when this is true.</summary>
        public static bool Available(string url) => IsWebAddress(url);

        private static bool IsWebAddress(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            return Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp);
        }

        /// <summary>A short, salted hash of the player id so reports from one tester can be grouped without naming them. Empty id gives an empty hash.</summary>
        public static string HashPlayerId(string playerId)
        {
            if (string.IsNullOrEmpty(playerId)) return string.Empty;
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(HashSalt + "|" + playerId));
                var text = new StringBuilder();
                foreach (byte b in bytes) text.Append(b.ToString("x2"));
                return text.ToString().Substring(0, HashLength);
            }
        }

        /// <summary>The base URL with the facts appended as query parameters (app, device, os, lang, player). Existing query text is kept.</summary>
        public static string Build(string baseUrl, Facts facts)
        {
            if (!Available(baseUrl)) return string.Empty;
            facts = facts ?? new Facts();
            string url = baseUrl.Trim();
            string joiner = url.Contains("?") ? (url.EndsWith("?") || url.EndsWith("&") ? string.Empty : "&") : "?";
            return url + joiner
                + "app=" + Uri.EscapeDataString(facts.AppVersion ?? string.Empty)
                + "&device=" + Uri.EscapeDataString(facts.Device ?? string.Empty)
                + "&os=" + Uri.EscapeDataString(facts.Os ?? string.Empty)
                + "&lang=" + Uri.EscapeDataString(facts.Language ?? string.Empty)
                + "&player=" + Uri.EscapeDataString(facts.PlayerHash ?? string.Empty);
        }

        /// <summary>The same facts as plain lines for the clipboard.</summary>
        public static string DiagnosticsText(Facts facts)
        {
            facts = facts ?? new Facts();
            return "App version: " + facts.AppVersion + "\n"
                + "Device: " + facts.Device + "\n"
                + "OS: " + facts.Os + "\n"
                + "Language: " + facts.Language + "\n"
                + "Player: " + facts.PlayerHash;
        }

        public static string ClosedTestDiagnosticsText(Facts facts)
        {
            facts = facts ?? new Facts();
            string log = string.Empty;
            try
            {
                string path = Application.consoleLogPath;
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    string[] lines = File.ReadAllLines(path);
                    int start = Math.Max(0, lines.Length - 40);
                    log = string.Join("\n", lines, start, lines.Length - start);
                }
            }
            catch (Exception) { log = string.Empty; }
            long saveBytes = 0L;
            try
            {
                string[] saves = Directory.Exists(Application.persistentDataPath) ? Directory.GetFiles(Application.persistentDataPath, "*.json", SearchOption.TopDirectoryOnly) : new string[0];
                foreach (string save in saves) saveBytes += new FileInfo(save).Length;
            }
            catch (Exception) { }
            return "App version: " + facts.AppVersion + "\n"
                + "Device: " + facts.Device + "\n"
                + "OS: " + facts.Os + "\n"
                + "Language: " + facts.Language + "\n"
                + "Save size: " + saveBytes + " bytes\n"
                + "Frame-time stats: not captured\n"
                + "Last 40 log lines:\n" + log + "\n\n" + FunnelTelemetryServices.LocalSummaryForDiagnostics();
        }

        /// <summary>The facts of this device and session. The player id is hashed here and never leaves in clear.</summary>
        public static Facts Collect(string playerId)
        {
            return new Facts
            {
                AppVersion = Application.version,
                Device = SystemInfo.deviceModel,
                Os = SystemInfo.operatingSystem,
                Language = StringTable.Current,
                PlayerHash = HashPlayerId(playerId),
            };
        }

        /// <summary>The signed-in player id, or empty when there is none yet. Only ever passed on as a hash.</summary>
        private static string CurrentPlayerId()
        {
            try { return AuthenticationService.Instance.IsSignedIn ? AuthenticationService.Instance.PlayerId : string.Empty; }
            catch (Exception) { return string.Empty; }
        }

        public static void OpenForm()
        {
            GUIUtility.systemCopyBuffer = ClosedTestDiagnosticsText(Collect(string.Empty));
            string url = Build(ConfiguredUrl(), Collect(CurrentPlayerId()));
            if (!string.IsNullOrEmpty(url) && ExternalLink.Open(url)) FeedbackReturnWatcher.Arm();      // CR-608 (P608): one thank-you toast when the app regains focus after the form was opened
        }

        public static void CopyDiagnostics()
        {
            GUIUtility.systemCopyBuffer = ClosedTestDiagnosticsText(Collect(string.Empty));
        }
    }
}

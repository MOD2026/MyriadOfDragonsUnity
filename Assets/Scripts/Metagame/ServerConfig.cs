using System;
using UnityEngine;

namespace MyriadOfDragons.Metagame
{
    /// <summary>MT-55: the server endpoints and environment ids, read from Resources/Config/server_config.json and nowhere else. FAILS CLOSED: a missing, unreadable or empty file gives environment "none" and no values, and <see cref="CloudRunConfigured"/> is false, so no call is built from a guess.
    /// The file holds placeholders only; it never holds a secret.</summary>
    public static class ServerConfig
    {
        public const string ConfigResource = "Config/server_config";

        [Serializable]
        public sealed class Values
        {
            public string environment, unityProjectId, unityEnvironmentId, unityEnvironmentName, cloudRunBaseUrl;
        }

        private static Values _cached;

        /// <summary>The fail-closed default: nothing configured.</summary>
        public static Values Closed() => new Values { environment = "none", unityProjectId = string.Empty, unityEnvironmentId = string.Empty, unityEnvironmentName = string.Empty, cloudRunBaseUrl = string.Empty };

        public static Values Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return Closed();
            try
            {
                Values v = JsonUtility.FromJson<Values>(json);
                if (v == null) return Closed();
                v.environment = string.IsNullOrWhiteSpace(v.environment) ? "none" : v.environment.Trim();
                v.unityProjectId = (v.unityProjectId ?? string.Empty).Trim();
                v.unityEnvironmentId = (v.unityEnvironmentId ?? string.Empty).Trim();
                v.unityEnvironmentName = (v.unityEnvironmentName ?? string.Empty).Trim();
                v.cloudRunBaseUrl = (v.cloudRunBaseUrl ?? string.Empty).Trim().TrimEnd('/');
                if (v.cloudRunBaseUrl.Length > 0 && !v.cloudRunBaseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) v.cloudRunBaseUrl = string.Empty;      // only an https address is ever used
                return v;
            }
            catch (Exception) { return Closed(); }
        }

        public static Values Current
        {
            get
            {
                if (_cached != null) return _cached;
                TextAsset asset = Resources.Load<TextAsset>(ConfigResource);
                _cached = Parse(asset == null ? null : asset.text);
                return _cached;
            }
        }

        public static bool CloudRunConfigured => Current.cloudRunBaseUrl.Length > 0;
        public static bool UnityEnvironmentConfigured => Current.unityProjectId.Length > 0 && Current.unityEnvironmentId.Length > 0;

        public static void SetForTests(Values v) { _cached = v; }
    }
}

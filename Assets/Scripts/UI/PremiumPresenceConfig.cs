using System;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    internal static class PremiumPresenceConfig
    {
        [Serializable] internal sealed class FileData
        {
            public bool enabled = true;
            public float introSeconds = 0.6f;
            public float pulseSeconds = 2.4f;
            public float ringAlpha = 0.42f;
        }

        private static FileData _current;
        private static readonly FileData Default = new FileData();
        internal static void ResetForBattle() { _current = null; }
        internal static FileData Current
        {
            get
            {
                if (_current != null) return _current;
                TextAsset asset = Resources.Load<TextAsset>("Config/premium_presence");
                if (asset == null || string.IsNullOrWhiteSpace(asset.text)) return Default;
                try
                {
                    FileData parsed = JsonUtility.FromJson<FileData>(asset.text);
                    if (parsed != null) _current = parsed;
                }
                catch (Exception) { return Default; }
                if (_current == null) return Default;
                return _current;
            }
        }
    }
}

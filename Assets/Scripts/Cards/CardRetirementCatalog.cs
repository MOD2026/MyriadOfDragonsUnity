using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.Cards
{
    /// <summary>
    /// Data-only retirement list. Retired cards remain in CardDatabase so existing ownership,
    /// saves and battle routing continue to resolve them, while new grant pools can exclude them.
    /// </summary>
    public static class CardRetirementCatalog
    {
        [Serializable]
        private sealed class RetirementFile
        {
            public string[] ids;
        }

        private static HashSet<string> _retiredIds;

        public static bool IsRetired(string cardId)
        {
            EnsureLoaded();
            return !string.IsNullOrEmpty(cardId) && _retiredIds.Contains(cardId);
        }

        private static void EnsureLoaded()
        {
            if (_retiredIds != null) return;

            _retiredIds = new HashSet<string>(StringComparer.Ordinal);
            TextAsset asset = Resources.Load<TextAsset>("Config/retired_cards");
            if (asset == null) return;

            RetirementFile parsed = JsonUtility.FromJson<RetirementFile>(asset.text);
            if (parsed?.ids == null) return;
            foreach (string id in parsed.ids)
            {
                if (!string.IsNullOrEmpty(id)) _retiredIds.Add(id);
            }
        }
    }
}

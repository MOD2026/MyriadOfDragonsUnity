using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>Small versioned local persistence for the formation handoff. This is deliberately separate from the frozen player profile.</summary>
    internal static class FormationSessionPersistence
    {
        private const int CurrentVersion = 1;
        private const string FileName = "formation_session.json";

        /// <summary>CC13 2026-11-08: JsonUtility cannot serialise an array of lists (it writes empty objects), so each lane is a wrapper object with its own list.</summary>
        [System.Serializable]
        private sealed class LaneData
        {
            public System.Collections.Generic.List<string> ids = new System.Collections.Generic.List<string>();
        }

        [System.Serializable]
        private sealed class SaveData
        {
            public int version;
            public LaneData[] lanes;
        }

        public static void Save(System.Collections.Generic.List<string>[] lanes)
        {
            try
            {
                SaveData data = new SaveData
                {
                    version = CurrentVersion,
                    lanes = new LaneData[3]
                };
                for (int i = 0; i < data.lanes.Length; i++)
                {
                    data.lanes[i] = new LaneData();
                    if (lanes != null && i < lanes.Length && lanes[i] != null) data.lanes[i].ids.AddRange(lanes[i]);
                }
                string path = System.IO.Path.Combine(Application.persistentDataPath, FileName);
                System.IO.File.WriteAllText(path, JsonUtility.ToJson(data));
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("Formation session persistence save failed: " + exception.Message);
            }
        }

        public static void Load(System.Collections.Generic.List<string>[] lanes, System.Func<string, bool> owns)
        {
            try
            {
                string path = System.IO.Path.Combine(Application.persistentDataPath, FileName);
                if (!System.IO.File.Exists(path)) return;
                SaveData data = JsonUtility.FromJson<SaveData>(System.IO.File.ReadAllText(path));
                if (data == null || data.version != CurrentVersion || data.lanes == null) return;
                for (int lane = 0; lane < lanes.Length && lane < data.lanes.Length; lane++)
                {
                    if (data.lanes[lane] == null || data.lanes[lane].ids == null) continue;
                    foreach (string id in data.lanes[lane].ids)
                        if (owns != null && owns(id) && !lanes[lane].Contains(id)) lanes[lane].Add(id);
                }
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("Formation session persistence load failed: " + exception.Message);
            }
        }
    }
}

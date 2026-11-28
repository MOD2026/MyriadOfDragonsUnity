using System;
using System.IO;
using UnityEngine;

namespace MyriadOfDragons.Account
{
    /// <summary>MT-43 step 2: where the downloaded account data is saved. One JSON file per export request, in the app's private data folder (the player copies or shares it from the Download my data screen). Nothing is written for an empty answer.</summary>
    public static class DataExportFiles
    {
        private static string _dirOverride;
        public static void OverrideDirectoryForTests(string dir) { _dirOverride = dir; }

        public static string Folder => _dirOverride ?? Application.persistentDataPath;

        /// <summary>Saves the JSON as <c>my_data_&lt;reference&gt;.json</c> and returns the path; null when there is nothing to save or the write fails.</summary>
        public static string Save(string json, string reference)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            string safe = string.IsNullOrEmpty(reference) ? DateTime.UtcNow.ToString("yyyyMMddHHmmss") : new string(Array.FindAll(reference.ToCharArray(), c => char.IsLetterOrDigit(c) || c == '-' || c == '_'));
            if (safe.Length == 0) safe = "export";
            try
            {
                Directory.CreateDirectory(Folder);
                string path = Path.Combine(Folder, "my_data_" + safe + ".json");
                File.WriteAllText(path, json);
                return path;
            }
            catch (Exception) { return null; }
        }
    }
}

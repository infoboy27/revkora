using System;
using System.Collections.Generic;
using System.IO;
using Revkora.Economy;
using UnityEngine;

namespace Revkora.Persistence
{
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 1;
        public int version = CurrentVersion;
        public List<LedgerEntry> ledger = new List<LedgerEntry>();
        public List<string> ownedParts = new List<string>();
        public string equippedTire = "";
        public float finalDriveScale = 1f;
        public bool automaticShift;
        public bool spanish = true;
        public double bestElapsedSeconds;
    }

    /// <summary>Local JSON save, written through a temporary file with a backup for recovery.</summary>
    public sealed class SaveStore
    {
        private readonly string _path;

        public SaveStore(string path) => _path = path;
        public static string DefaultPath => Path.Combine(Application.persistentDataPath, "garage.json");
        private string Backup => _path + ".bak";

        public SaveData Load() => Read(_path) ?? Read(Backup) ?? new SaveData();

        public void Save(SaveData data)
        {
            string temp = _path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(data, true));
            // Keep the last readable save as backup; never let a corrupt file replace it.
            if (Read(_path) != null) File.Copy(_path, Backup, true);
            if (File.Exists(_path)) File.Delete(_path);
            File.Move(temp, _path);
        }

        private static SaveData Read(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                return data != null && data.version == SaveData.CurrentVersion ? data : null;
            }
            catch (Exception e) when (e is IOException || e is ArgumentException)
            {
                Debug.LogWarning($"Save file unreadable ({Path.GetFileName(path)}): {e.Message}");
                return null;
            }
        }
    }
}

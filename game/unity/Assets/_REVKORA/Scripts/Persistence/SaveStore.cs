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
        public List<string> equippedParts = new List<string>();
        /// <summary>Saves made before the part catalog; moved to equippedParts when loaded.</summary>
        public string equippedTire = "";
        public float finalDriveScale = 1f;
        public bool automaticShift;
        public bool spanish = true;
        public double bestElapsedSeconds;
        public float volume = 0.7f;
        public bool tutorialDone;
    }

    /// <summary>Local JSON save, replaced atomically where the platform allows, with a backup for recovery.</summary>
    public sealed class SaveStore
    {
        private readonly string _path;

        public SaveStore(string path) => _path = path;
        public static string DefaultPath => Path.Combine(Application.persistentDataPath, "garage.json");
        private string Backup => _path + ".bak";

        private string Temp => _path + ".tmp";

        /// <summary>Main file, then a completed temporary file from an interrupted save, then the backup.</summary>
        public SaveData Load() => Read(_path) ?? Read(Temp) ?? Read(Backup) ?? new SaveData();

        public void Save(SaveData data)
        {
            using (var stream = new FileStream(Temp, FileMode.Create, FileAccess.Write))
            {
                byte[] bytes = new System.Text.UTF8Encoding(false).GetBytes(JsonUtility.ToJson(data, true));
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            if (!File.Exists(_path)) { File.Move(Temp, _path); return; }

            // Keep the last readable save as backup; never let a corrupt file replace it.
            bool readable = Read(_path) != null;
            try { File.Replace(Temp, _path, readable ? Backup : null); }
            catch (Exception e) when (e is PlatformNotSupportedException || e is IOException)
            {
                // No atomic replace here: Load can still recover the finished temporary file or the backup.
                if (readable) File.Copy(_path, Backup, true);
                File.Delete(_path);
                File.Move(Temp, _path);
            }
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

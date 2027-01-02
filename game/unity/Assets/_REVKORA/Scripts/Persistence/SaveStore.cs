using System;
using System.Collections.Generic;
using System.IO;
using Revkora.Economy;
using UnityEngine;

namespace Revkora.Persistence
{
    /// <summary>Setup and records of one car. Parts are bought per car.</summary>
    [Serializable]
    public class CarSave
    {
        public string id;
        public List<string> equippedParts = new List<string>();
        public float finalDriveScale = 1f;
        public double bestElapsedSeconds;
        /// <summary>Best time with exactly the setup named by setupKey; it sets the time category.</summary>
        public string setupKey = "";
        public double setupBestSeconds;
        /// <summary>Seconds the driver adds to the predicted time in bracket racing.</summary>
        public float dialOffset;
        public int wins;

        // Looks. Empty values keep what the car left the factory with.
        public string paint = "", wheels = "", rimColor = "", plate = "";
        public int finish;
        public List<TrophySave> trophies = new List<TrophySave>();
    }

    /// <summary>Titles of one class and time category; they stay with the car that won them.</summary>
    [Serializable]
    public class TrophySave
    {
        public int raceClass, tier, count;
        /// <summary>Local date of the last title, yyyy-MM-dd.</summary>
        public string lastWon = "";
    }

    /// <summary>The cup being raced. Without a car there is none. Class, time and seed rebuild the same bracket.</summary>
    [Serializable]
    public class CupSave
    {
        public string carId = "", id = "";
        public int raceClass, tier, round, seed;
        public double seconds;
    }

    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 1;
        public int version = CurrentVersion;
        public List<LedgerEntry> ledger = new List<LedgerEntry>();
        public List<string> ownedParts = new List<string>();
        public List<CarSave> cars = new List<CarSave>();
        public List<string> ownedCars = new List<string>();
        public List<string> ownedWheels = new List<string>();
        /// <summary>Driver's flag, shown on every owned car.</summary>
        public string flag = "";
        public CupSave cup = new CupSave();
        public string selectedCar = "";
        public int raceClass;
        public bool automaticShift;
        public bool spanish = true;
        public float volume = 0.7f;
        public bool tutorialDone;

        // Fields of single-car saves; moved into cars when loaded.
        public List<string> equippedParts = new List<string>();
        public string equippedTire = "";
        public float finalDriveScale = 1f;
        public double bestElapsedSeconds;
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

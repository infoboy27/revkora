using System;
using Revkora.Economy;
using Revkora.Persistence;
using Revkora.Tuning;

namespace Revkora.Garage
{
    /// <summary>Inventory boundary used by the game. Implementations may be local, server-side or chain-backed.</summary>
    public interface IPartInventory
    {
        bool Owns(string partId);
        void Grant(string partId);
    }

    public sealed class LocalPartInventory : IPartInventory
    {
        private readonly SaveData _data;
        public LocalPartInventory(SaveData data) => _data = data;
        public bool Owns(string partId) => _data.ownedParts.Contains(partId);
        public void Grant(string partId) { if (!Owns(partId)) _data.ownedParts.Add(partId); }
    }

    /// <summary>Local sandbox garage: credits, one tire upgrade, final drive and best time.</summary>
    public sealed class GarageService
    {
        public const long StartingCredits = 5000;
        public const long ValidRunReward = 100;
        public const long WinReward = 150;

        private readonly SaveStore _store;
        private readonly CreditsLedger _ledger;
        private readonly IPartInventory _inventory;

        public GarageService(SaveStore store, Func<SaveData, IPartInventory> inventory = null)
        {
            _store = store;
            Data = store.Load();
            _ledger = new CreditsLedger(Data.ledger);
            _inventory = inventory != null ? inventory(Data) : new LocalPartInventory(Data);
            if (_ledger.TryApply("starting-balance", StartingCredits, "sandbox start")) Save();
        }

        public SaveData Data { get; }
        public long Credits => _ledger.Balance;
        public bool Owns(string partId) => _inventory.Owns(partId);

        public bool TryBuyTire(string partId, long price)
        {
            if (price < 0) throw new ArgumentOutOfRangeException(nameof(price));
            if (Owns(partId) || !_ledger.TryApply("buy:" + partId, -price, "part purchase")) return false;
            _inventory.Grant(partId);
            Data.equippedTire = partId;
            Save();
            return true;
        }

        /// <summary>Empty id equips the stock tire.</summary>
        public bool EquipTire(string partId)
        {
            if (!string.IsNullOrEmpty(partId) && !Owns(partId)) return false;
            Data.equippedTire = partId ?? "";
            Save();
            return true;
        }

        public void SetFinalDrive(double scale)
        {
            Data.finalDriveScale = (float)TuningSetup.ClampFinalDrive(scale);
            Save();
        }

        /// <summary>Records a valid run once per run id. Returns true when it is a new best.</summary>
        public bool RecordRun(string runId, double elapsedSeconds, bool won = false)
        {
            if (!(elapsedSeconds > 0) || !_ledger.TryApply("run:" + runId, won ? WinReward : ValidRunReward, won ? "win" : "valid run")) return false;
            bool best = Data.bestElapsedSeconds <= 0 || elapsedSeconds < Data.bestElapsedSeconds;
            if (best) Data.bestElapsedSeconds = elapsedSeconds;
            Save();
            return best;
        }

        public void Save() => _store.Save(Data);
    }
}

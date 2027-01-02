using System;
using System.Collections.Generic;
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

    /// <summary>Local sandbox garage: credits, upgrades, final drive and best time.</summary>
    public sealed class GarageService
    {
        public const long StartingCredits = 5000;
        public const long ValidRunReward = 100;
        public const long WinReward = 150;

        private readonly SaveStore _store;
        private readonly CreditsLedger _ledger;
        private readonly IPartInventory _inventory;
        private readonly IReadOnlyList<PartSpec> _catalog;

        public GarageService(SaveStore store, IReadOnlyList<PartSpec> catalog, Func<SaveData, IPartInventory> inventory = null)
        {
            _store = store;
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            Data = store.Load();
            _ledger = new CreditsLedger(Data.ledger);
            _inventory = inventory != null ? inventory(Data) : new LocalPartInventory(Data);
            if (!string.IsNullOrEmpty(Data.equippedTire))
            {
                Data.equippedParts.Add(Data.equippedTire);
                Data.equippedTire = "";
                Save();
            }
            if (_ledger.TryApply("starting-balance", StartingCredits, "sandbox start")) Save();
        }

        public SaveData Data { get; }
        public long Credits => _ledger.Balance;
        public bool Owns(string partId) => _inventory.Owns(partId);

        /// <summary>The installed part, or null for the stock component.</summary>
        public PartSpec Equipped(UpgradeSlot slot)
        {
            foreach (var p in _catalog) if (p.slot == slot && Data.equippedParts.Contains(p.id)) return p;
            return null;
        }

        public List<PartSpec> Installed()
        {
            var parts = new List<PartSpec>();
            foreach (UpgradeSlot slot in Enum.GetValues(typeof(UpgradeSlot)))
                if (Equipped(slot) is { } part) parts.Add(part);
            return parts;
        }

        /// <summary>Buys and installs. Each part is paid once, even if the call repeats.</summary>
        public bool TryBuy(PartSpec part)
        {
            if (part.priceCredits < 0) throw new ArgumentOutOfRangeException(nameof(part));
            if (Owns(part.id) || !_ledger.TryApply("buy:" + part.id, -part.priceCredits, "part purchase")) return false;
            _inventory.Grant(part.id);
            return Equip(part);
        }

        public bool Equip(PartSpec part)
        {
            if (!Owns(part.id)) return false;
            Remove(part.slot);
            Data.equippedParts.Add(part.id);
            Save();
            return true;
        }

        /// <summary>Back to the stock component. The part stays owned.</summary>
        public void Unequip(UpgradeSlot slot)
        {
            Remove(slot);
            Save();
        }

        private void Remove(UpgradeSlot slot)
        {
            foreach (var p in _catalog) if (p.slot == slot) Data.equippedParts.Remove(p.id);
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

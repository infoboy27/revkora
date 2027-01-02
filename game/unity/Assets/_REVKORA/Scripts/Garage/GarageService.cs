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
        public const string StarterCar = "kairo_c1";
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
            if (!string.IsNullOrEmpty(Data.equippedTire)) Data.equippedParts.Add(Data.equippedTire);
            if (Data.cars.Count == 0)
                Data.cars.Add(new CarSave
                {
                    id = StarterCar, equippedParts = new List<string>(Data.equippedParts),
                    finalDriveScale = Data.finalDriveScale, bestElapsedSeconds = Data.bestElapsedSeconds
                });
            Data.equippedTire = "";
            Data.equippedParts.Clear();
            SelectCar(string.IsNullOrEmpty(Data.selectedCar) ? StarterCar : Data.selectedCar);
            if (_ledger.TryApply("starting-balance", StartingCredits, "sandbox start")) Save();
        }

        public SaveData Data { get; }
        public long Credits => _ledger.Balance;
        /// <summary>Setup of the selected car.</summary>
        public CarSave Car { get; private set; }
        public bool OwnsCar(string carId) => carId == StarterCar || Data.ownedCars.Contains(carId);
        public bool OwnsSelected => OwnsCar(Car.id);
        /// <summary>The selected car owns this part. The starter keeps the plain ids of earlier saves.</summary>
        public bool Owns(string partId) => _inventory.Owns(Key(partId));
        private string Key(string partId) => Car.id == StarterCar ? partId : Car.id + ":" + partId;

        /// <summary>Shows a car. One that is not owned can be test driven, without upgrades, rewards or records.</summary>
        public void SelectCar(string carId)
        {
            Car = Data.cars.Find(c => c.id == carId);
            if (Car == null) Data.cars.Add(Car = new CarSave { id = carId });
            Data.selectedCar = carId;
            Save();
        }

        public bool TryBuyCar(string carId, long price)
        {
            if (price < 0) throw new ArgumentOutOfRangeException(nameof(price));
            if (OwnsCar(carId) || !_ledger.TryApply("car:" + carId, -price, "car purchase")) return false;
            Data.ownedCars.Add(carId);
            Save();
            return true;
        }

        private string SetupKey()
        {
            var ids = new List<string>(Car.equippedParts);
            ids.Sort(StringComparer.Ordinal);
            return string.Join(",", ids) + "@" + Car.finalDriveScale.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>Best time recorded with the current parts and gearing, or zero.</summary>
        public double SetupBestSeconds => Car.setupKey == SetupKey() ? Car.setupBestSeconds : 0;

        /// <summary>The installed part, or null for the stock component.</summary>
        public PartSpec Equipped(UpgradeSlot slot)
        {
            foreach (var p in _catalog) if (p.slot == slot && Car.equippedParts.Contains(p.id)) return p;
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
            if (!OwnsSelected || SetupLocked || Owns(part.id) || !_ledger.TryApply("buy:" + Key(part.id), -part.priceCredits, "part purchase")) return false;
            _inventory.Grant(Key(part.id));
            return Equip(part);
        }

        public bool Equip(PartSpec part)
        {
            if (SetupLocked || !Owns(part.id)) return false;
            Remove(part.slot);
            Car.equippedParts.Add(part.id);
            Save();
            return true;
        }

        /// <summary>Back to the stock component. The part stays owned.</summary>
        public void Unequip(UpgradeSlot slot)
        {
            if (SetupLocked) return;
            Remove(slot);
            Save();
        }

        private void Remove(UpgradeSlot slot)
        {
            foreach (var p in _catalog) if (p.slot == slot) Car.equippedParts.Remove(p.id);
        }

        /// <summary>Changes paint, wheels or plate of an owned car. Looks never affect times.</summary>
        public void EditStyle(Action<CarSave> change)
        {
            if (!OwnsSelected) return;
            change(Car);
            Save();
        }

        public void SetFlag(string id)
        {
            Data.flag = id;
            Save();
        }

        /// <summary>Wheel designs are bought once and fit every car. The empty id is the factory wheel.</summary>
        public bool OwnsWheels(string id) => string.IsNullOrEmpty(id) || Data.ownedWheels.Contains(id);

        public bool TryBuyWheels(string id, long price)
        {
            if (price < 0) throw new ArgumentOutOfRangeException(nameof(price));
            if (OwnsWheels(id) || !_ledger.TryApply("wheels:" + id, -price, "wheel purchase")) return false;
            Data.ownedWheels.Add(id);
            Save();
            return true;
        }

        public void SetFinalDrive(double scale)
        {
            if (SetupLocked) return;
            Car.finalDriveScale = (float)TuningSetup.ClampFinalDrive(scale);
            Save();
        }

        public bool InCup => Data.cup.carId != "";
        /// <summary>A car keeps the same parts and gearing for the whole cup.</summary>
        public bool SetupLocked => InCup && Data.cup.carId == Car.id;

        /// <summary>Enters the selected car. Entry is free; there is one cup at a time.</summary>
        public bool EnterCup(int raceClass, int tier, double seconds, int seed)
        {
            if (!OwnsSelected || InCup) return false;
            Data.cup = new CupSave { carId = Car.id, id = Guid.NewGuid().ToString("N"), raceClass = raceClass, tier = tier, seconds = seconds, seed = seed };
            Save();
            return true;
        }

        public void LeaveCup()
        {
            Data.cup = new CupSave();
            Save();
        }

        /// <summary>Any car has won this cup before.</summary>
        public bool WonCup(int raceClass, int tier) => Data.cars.Exists(c => c.trophies.Exists(t => t.raceClass == raceClass && t.tier == tier));

        /// <summary>Settles one round. A loss ends the cup; the last win gives the car its trophy. Repeated calls change nothing.</summary>
        public bool FinishCupRound(string cupId, int round, bool won, int rounds, long prize)
        {
            var cup = Data.cup;
            if (!InCup || cup.id != cupId || cup.round != round) return false;
            if (won && ++cup.round < rounds) { Save(); return false; }
            Data.cup = new CupSave();
            if (won)
            {
                _ledger.TryApply("cup:" + cupId, prize, "cup title");
                var trophies = Data.cars.Find(c => c.id == cup.carId).trophies;
                var trophy = trophies.Find(t => t.raceClass == cup.raceClass && t.tier == cup.tier) ?? new TrophySave { raceClass = cup.raceClass, tier = cup.tier };
                trophy.count++;
                trophy.lastWon = DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                // Newest last.
                trophies.Remove(trophy);
                trophies.Add(trophy);
            }
            Save();
            return won;
        }

        /// <summary>Records a valid run once per run id. Returns true when it is a new best.</summary>
        public bool RecordRun(string runId, double elapsedSeconds, bool won = false, long winReward = WinReward)
        {
            if (!OwnsSelected || !(elapsedSeconds > 0) || !_ledger.TryApply("run:" + runId, won ? winReward : ValidRunReward, won ? "win" : "valid run")) return false;
            if (won) Car.wins++;
            string setup = SetupKey();
            if (Car.setupKey != setup || Car.setupBestSeconds <= 0 || elapsedSeconds < Car.setupBestSeconds)
            {
                Car.setupKey = setup;
                Car.setupBestSeconds = elapsedSeconds;
            }
            bool best = Car.bestElapsedSeconds <= 0 || elapsedSeconds < Car.bestElapsedSeconds;
            if (best) Car.bestElapsedSeconds = elapsedSeconds;
            Save();
            return best;
        }

        public void Save() => _store.Save(Data);
    }
}

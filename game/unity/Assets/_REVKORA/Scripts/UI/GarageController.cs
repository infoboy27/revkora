using Revkora.Core;
using Revkora.Tuning;
using Revkora.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Revkora.UI
{
    public sealed class GarageController : MonoBehaviour
    {
        private const float FinalDriveStep = 0.05f;

        [SerializeField] private VehicleDefinition vehicle;
        [SerializeField] private Transform turntable;
        [SerializeField] private Sprite logo;

        private TextMeshProUGUI _title, _credits, _best, _specs, _drive, _upgrades, _shift, _language, _volume, _race, _tutorial;

        private GameObject _menu;

        public UpgradePanel Upgrades { get; private set; }

        private void Start()
        {
            var visual = Instantiate(vehicle.prefab, turntable, false).GetComponent<VehicleVisual>();
            var ui = UiFactory.Canvas("GarageUI");
            var mark = UiFactory.Panel(ui, "Logo", new Rect(0.03f, 0.87f, 0.24f, 0.09f), Color.white);
            mark.sprite = logo;
            mark.preserveAspect = true;
            _credits = UiFactory.Text(ui, "Credits", new Rect(0.72f, 0.88f, 0.25f, 0.07f), 40, Brand.Ice, TextAlignmentOptions.MidlineRight, FontStyles.Bold);

            var panel = UiFactory.Card(ui, "Panel", new Rect(0.68f, 0.06f, 0.29f, 0.78f)).transform;
            _menu = panel.gameObject;
            _title = UiFactory.Text(panel, "Title", new Rect(0.06f, 0.89f, 0.88f, 0.09f), 44, Brand.Ice, style: FontStyles.Bold);
            _specs = UiFactory.Text(panel, "Specs", new Rect(0.06f, 0.82f, 0.88f, 0.06f), 24, Brand.Ice);
            _best = UiFactory.Text(panel, "Best", new Rect(0.06f, 0.74f, 0.88f, 0.07f), 30, Brand.Green);
            _drive = UiFactory.Text(panel, "FinalDrive", new Rect(0.24f, 0.61f, 0.52f, 0.1f), 28, Brand.Ice, TextAlignmentOptions.Center);
            UiFactory.Button(panel, "DriveDown", new Rect(0.06f, 0.61f, 0.16f, 0.1f), () => StepDrive(-1)).text = "-";
            UiFactory.Button(panel, "DriveUp", new Rect(0.78f, 0.61f, 0.16f, 0.1f), () => StepDrive(1)).text = "+";
            _upgrades = UiFactory.Button(panel, "OpenUpgrades", new Rect(0.06f, 0.48f, 0.88f, 0.1f), () => ShowUpgrades(true));
            _upgrades.color = Brand.Orange;
            _upgrades.fontStyle = FontStyles.Bold;
            _shift = UiFactory.Button(panel, "Shift", new Rect(0.06f, 0.36f, 0.88f, 0.1f), ToggleShift);
            _language = UiFactory.Button(panel, "Language", new Rect(0.06f, 0.24f, 0.42f, 0.1f), ToggleLanguage);
            _volume = UiFactory.Button(panel, "Volume", new Rect(0.52f, 0.24f, 0.42f, 0.1f), CycleVolume);
            _race = UiFactory.Button(panel, "Race", new Rect(0.06f, 0.04f, 0.56f, 0.16f),
                () => OpenStrip(!GameSession.Garage.Data.tutorialDone && GameSession.Garage.Data.bestElapsedSeconds <= 0), true);
            _tutorial = UiFactory.Button(panel, "Tutorial", new Rect(0.65f, 0.04f, 0.29f, 0.16f), () => OpenStrip(true));
            Upgrades = UpgradePanel.Create(ui, vehicle, visual, Refresh, () => ShowUpgrades(false));
            Refresh();
        }

        public void ShowUpgrades(bool open)
        {
            _menu.SetActive(!open);
            Upgrades.gameObject.SetActive(open);
            if (open) Upgrades.Select(Upgrades.Slot);
            else Refresh();
        }

        private void Update() => turntable.Rotate(0, 12f * Time.deltaTime, 0);

        /// <summary>A player with no recorded run starts with the tutorial.</summary>
        private static void OpenStrip(bool tutorial)
        {
            GameSession.TutorialRequested = tutorial;
            SceneManager.LoadScene(SceneNames.Strip);
        }

        private void StepDrive(int direction)
        {
            GameSession.Garage.SetFinalDrive(GameSession.Garage.Data.finalDriveScale + direction * FinalDriveStep);
            Refresh();
        }

        private void ToggleShift()
        {
            GameSession.Garage.Data.automaticShift = !GameSession.Garage.Data.automaticShift;
            GameSession.Garage.Save();
            Refresh();
        }

        private void ToggleLanguage()
        {
            Strings.Spanish = GameSession.Garage.Data.spanish = !GameSession.Garage.Data.spanish;
            GameSession.Garage.Save();
            Refresh();
        }

        private void CycleVolume()
        {
            var d = GameSession.Garage.Data;
            d.volume = d.volume > 0.9f ? 0 : d.volume > 0.6f ? 1 : d.volume > 0.1f ? 0.7f : 0.35f;
            GameSession.Garage.Save();
            Refresh();
        }

        private void Refresh()
        {
            var g = GameSession.Garage;
            _title.text = Strings.Get("garage") + "  /  " + vehicle.displayName;
            _credits.text = Strings.Get("credits", g.Credits);
            _best.text = Strings.Get("best", Strings.Time(g.Data.bestElapsedSeconds));
            var spec = GameSession.TunedSpec(vehicle);
            _specs.text = Strings.Get("specs", spec.Torque.Peaks(spec.IdleRpm, spec.RedlineRpm).hp, spec.MassKg, spec.GearRatios.Length);
            _drive.text = Strings.Get("final_drive", vehicle.finalDrive * TuningSetup.ClampFinalDrive(g.Data.finalDriveScale));
            _upgrades.text = Strings.Get("open_upgrades");
            _shift.text = Strings.Get(g.Data.automaticShift ? "auto" : "manual");
            _language.text = Strings.Get("language");
            _volume.text = Strings.Get("volume", Mathf.RoundToInt(g.Data.volume * 100));
            _race.text = Strings.Get("race");
            _tutorial.text = Strings.Get("tutorial");
        }
    }
}

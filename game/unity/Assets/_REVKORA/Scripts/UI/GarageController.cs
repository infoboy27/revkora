using Revkora.Core;
using Revkora.Racing;
using Revkora.Tuning;
using Revkora.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Revkora.UI
{
    public sealed class GarageController : MonoBehaviour
    {
        private const float FinalDriveStep = 0.05f, DialStep = 0.05f, MaxDialOffset = 0.5f, UpgradeViewYaw = 6f, WheelsFacing = 80f, PlateFacing = 142f;
        private static readonly RaceClass[] Classes = (RaceClass[])System.Enum.GetValues(typeof(RaceClass));

        [SerializeField] private Transform turntable;
        [SerializeField] private Sprite logo;
        [SerializeField] private DynoBay dyno;
        [SerializeField] private Renderer banner;
        [SerializeField] private TrophyShelf trophies;

        private TextMeshProUGUI _car, _credits, _best, _specs, _drive, _upgrades, _shift, _language, _volume, _graphics, _race, _tutorial, _buy, _class, _rules, _category, _openStyle, _cup;
        private GameObject _menu, _cars, _dialDown, _dialUp;
        private Button _driveDown, _driveUp;
        private VehicleVisual _visual;
        private Transform _camera;
        private Quaternion _menuView;
        private bool _wasMounted;
        private static readonly Vector3 DynoTarget = new Vector3(-2.1f, 0.75f, 0.6f);

        public UpgradePanel Upgrades { get; private set; }
        public StylePanel Style { get; private set; }
        public CupPanel Cups { get; private set; }
        private static VehicleDefinition Vehicle => GameSession.Vehicle;

        private void Start()
        {
            _camera = Camera.main.transform;
            _menuView = _camera.rotation;
            var ui = UiFactory.Canvas("GarageUI");
            var mark = UiFactory.Panel(ui, "Logo", new Rect(0.03f, 0.87f, 0.24f, 0.09f), Color.white);
            mark.sprite = logo;
            mark.preserveAspect = true;
            _credits = UiFactory.Text(ui, "Credits", new Rect(0.72f, 0.9f, 0.25f, 0.07f), 40, Brand.Ice, TextAlignmentOptions.MidlineRight, FontStyles.Bold);

            var cars = UiFactory.Card(ui, "Cars", new Rect(0.03f, 0.04f, 0.6f, 0.15f)).transform;
            _cars = cars.gameObject;
            UiFactory.Button(cars, "CarPrev", new Rect(0.015f, 0.14f, 0.07f, 0.72f), () => StepCar(-1)).text = "<";
            _car = UiFactory.Text(cars, "CarName", new Rect(0.11f, 0.5f, 0.4f, 0.42f), 44, Brand.Ice, style: FontStyles.Bold);
            _specs = UiFactory.Text(cars, "Specs", new Rect(0.11f, 0.1f, 0.5f, 0.36f), 24, Brand.Ice);
            _best = UiFactory.Text(cars, "Best", new Rect(0.5f, 0.5f, 0.38f, 0.42f), 28, Brand.Green, TextAlignmentOptions.MidlineRight);
            _buy = UiFactory.Button(cars, "BuyCar", new Rect(0.62f, 0.14f, 0.27f, 0.72f), BuyCar, true);
            UiFactory.Button(cars, "CarNext", new Rect(0.915f, 0.14f, 0.07f, 0.72f), () => StepCar(1)).text = ">";

            var panel = UiFactory.Card(ui, "Panel", new Rect(0.69f, 0.04f, 0.28f, 0.84f)).transform;
            _menu = panel.gameObject;
            UiFactory.Button(panel, "ClassPrev", new Rect(0.05f, 0.885f, 0.14f, 0.09f), () => StepClass(-1)).text = "<";
            _class = UiFactory.Text(panel, "Class", new Rect(0.2f, 0.885f, 0.6f, 0.09f), 38, Brand.Orange, TextAlignmentOptions.Center, FontStyles.Bold);
            UiFactory.Button(panel, "ClassNext", new Rect(0.81f, 0.885f, 0.14f, 0.09f), () => StepClass(1)).text = ">";
            _rules = UiFactory.Text(panel, "Rules", new Rect(0.06f, 0.735f, 0.88f, 0.14f), 25, Brand.Ice, TextAlignmentOptions.Center);
            _dialDown = UiFactory.Button(panel, "DialDown", new Rect(0.05f, 0.635f, 0.14f, 0.085f), () => StepDial(-1)).transform.parent.gameObject;
            _dialUp = UiFactory.Button(panel, "DialUp", new Rect(0.81f, 0.635f, 0.14f, 0.085f), () => StepDial(1)).transform.parent.gameObject;
            _dialDown.GetComponentInChildren<TextMeshProUGUI>().text = "-";
            _dialUp.GetComponentInChildren<TextMeshProUGUI>().text = "+";
            _category = UiFactory.Text(panel, "Category", new Rect(0.2f, 0.625f, 0.6f, 0.105f), 28, Brand.Green, TextAlignmentOptions.Center, FontStyles.Bold);
            var down = UiFactory.Button(panel, "DriveDown", new Rect(0.05f, 0.525f, 0.14f, 0.085f), () => StepDrive(-1));
            down.text = "-";
            _driveDown = down.GetComponentInParent<Button>();
            _drive = UiFactory.Text(panel, "FinalDrive", new Rect(0.2f, 0.525f, 0.6f, 0.085f), 27, Brand.Ice, TextAlignmentOptions.Center);
            var up = UiFactory.Button(panel, "DriveUp", new Rect(0.81f, 0.525f, 0.14f, 0.085f), () => StepDrive(1));
            up.text = "+";
            _driveUp = up.GetComponentInParent<Button>();
            _upgrades = UiFactory.Button(panel, "OpenUpgrades", new Rect(0.05f, 0.415f, 0.44f, 0.09f), () => ShowUpgrades(true));
            _openStyle = UiFactory.Button(panel, "OpenStyle", new Rect(0.51f, 0.415f, 0.44f, 0.09f), () => ShowStyle(true));
            _openStyle.color = Brand.Orange;
            _openStyle.font = UiFactory.Font(UiFactory.Weight.Bold);
            _upgrades.color = Brand.Orange;
            _upgrades.font = UiFactory.Font(UiFactory.Weight.Bold);
            _shift = UiFactory.Button(panel, "Shift", new Rect(0.05f, 0.31f, 0.44f, 0.085f), ToggleShift);
            _graphics = UiFactory.Button(panel, "Graphics", new Rect(0.51f, 0.31f, 0.44f, 0.085f), () => { PerformanceProfile.StepChoice(); Refresh(); });
            UiFactory.Icon(_upgrades, "wrench", Brand.Orange);
            UiFactory.Icon(_openStyle, "drop", Brand.Orange);
            _language = UiFactory.Button(panel, "Language", new Rect(0.05f, 0.21f, 0.27f, 0.085f), ToggleLanguage);
            _volume = UiFactory.Button(panel, "Volume", new Rect(0.335f, 0.21f, 0.33f, 0.085f), CycleVolume);
            _race = UiFactory.Button(panel, "Race", new Rect(0.05f, 0.03f, 0.5f, 0.155f),
                () => OpenStrip(!GameSession.Garage.Data.tutorialDone && GameSession.Garage.Data.cars.TrueForAll(c => c.bestElapsedSeconds <= 0)), true);
            _tutorial = UiFactory.Button(panel, "Tutorial", new Rect(0.68f, 0.21f, 0.27f, 0.085f), () => OpenStrip(true));
            _cup = UiFactory.Button(panel, "OpenCup", new Rect(0.57f, 0.03f, 0.38f, 0.155f), () => ShowCup(true));
            _cup.color = Brand.Orange;
            UiFactory.Icon(_cup, "trophy", Brand.Orange);
            _cup.font = UiFactory.Font(UiFactory.Weight.Bold);
            Upgrades = UpgradePanel.Create(ui, dyno, Refresh, () => ShowUpgrades(false));
            Style = StylePanel.Create(ui, Refresh, () => ShowStyle(false));
            Cups = CupPanel.Create(ui, RaceCup, () => ShowCup(false));
            ShowCar();
        }

        public void ShowCup(bool open)
        {
            _menu.SetActive(!open);
            _cars.SetActive(!open);
            Cups.gameObject.SetActive(open);
            if (open) Cups.Refresh();
            else Refresh();
        }

        private static void RaceCup()
        {
            GameSession.CupRequested = true;
            OpenStrip(false);
        }

        public void ShowUpgrades(bool open)
        {
            _menu.SetActive(!open);
            _cars.SetActive(!open);
            Upgrades.gameObject.SetActive(open);
            if (open) Upgrades.Select(Upgrades.Slot);
            else Refresh();
        }

        public void ShowStyle(bool open)
        {
            _menu.SetActive(!open);
            _cars.SetActive(!open);
            Style.gameObject.SetActive(open);
            // Opening or closing also drops a wheel design that was only being looked at.
            Style.Open(Style.Page);
            if (!open) Refresh();
        }

        private void Update()
        {
            if (Style.gameObject.activeSelf && Style.Page != StylePanel.Tab.Paint)
            {
                // Hold the side for wheels, and the rear corner for plate and flag.
                float facing = Style.Page == StylePanel.Tab.Wheels ? WheelsFacing : PlateFacing;
                turntable.rotation = Quaternion.RotateTowards(turntable.rotation, Quaternion.Euler(0, facing, 0), 140 * Time.deltaTime);
            }
            else turntable.Rotate(0, 12f * Time.deltaTime, 0);
            bool mounted = Upgrades.OnDyno;
            if (mounted != _wasMounted)
            {
                // Cut while the screen is dark.
                _wasMounted = mounted;
                _camera.rotation = View(mounted);
            }
            _camera.rotation = Quaternion.Slerp(_camera.rotation, View(mounted), 1 - Mathf.Exp(-7 * Time.deltaTime));
        }

        /// <summary>The upgrade panel covers the right side, so the view turns until the car sits on the left.</summary>
        private Quaternion View(bool mounted) => mounted
            ? Quaternion.LookRotation(dyno.transform.position + DynoTarget - _camera.position)
            : Quaternion.Euler(0, Upgrades.gameObject.activeSelf || Style.gameObject.activeSelf ? UpgradeViewYaw : 0, 0) * _menuView;

        /// <summary>A player with no recorded run starts with the tutorial.</summary>
        private static void OpenStrip(bool tutorial)
        {
            GameSession.TutorialRequested = tutorial;
            SceneManager.LoadScene(SceneNames.Strip);
        }

        private void ShowCar()
        {
            if (_visual != null) Destroy(_visual.gameObject);
            _visual = Instantiate(Vehicle.prefab, turntable, false).GetComponent<VehicleVisual>();
            Upgrades.SetCar(Vehicle, _visual);
            Style.SetCar(_visual.GetComponent<VehicleStyle>());
            Refresh();
        }

        public void StepCar(int direction)
        {
            var all = VehicleCatalog.Default.vehicles;
            int i = System.Array.IndexOf(all, Vehicle);
            GameSession.Garage.SelectCar(all[(i + direction + all.Length) % all.Length].id);
            ShowCar();
        }

        private void BuyCar()
        {
            GameSession.Garage.TryBuyCar(Vehicle.id, Vehicle.priceCredits);
            Style.SetCar(_visual.GetComponent<VehicleStyle>());
            Refresh();
        }

        public void StepClass(int direction)
        {
            var d = GameSession.Garage.Data;
            d.raceClass = (d.raceClass + direction + Classes.Length) % Classes.Length;
            GameSession.Garage.Save();
            Refresh();
        }

        private void StepDial(int direction)
        {
            var car = GameSession.Garage.Car;
            car.dialOffset = Mathf.Clamp(Mathf.Round((car.dialOffset + direction * DialStep) * 100) / 100, -MaxDialOffset, MaxDialOffset);
            GameSession.Garage.Save();
            Refresh();
        }

        private void StepDrive(int direction)
        {
            GameSession.Garage.SetFinalDrive(GameSession.Garage.Car.finalDriveScale + direction * FinalDriveStep);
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
            bool owned = g.OwnsSelected;
            _car.text = Vehicle.displayName;
            _credits.text = Strings.Get("credits", g.Credits);
            _best.text = Strings.Get("best", Strings.Time(g.Car.bestElapsedSeconds), g.Car.wins);
            var flag = StyleOptions.Flag(g.Data.flag);
            banner.gameObject.SetActive(flag != null);
            if (flag != null) banner.material.SetTexture("_BaseMap", flag);
            _best.gameObject.SetActive(owned);
            var spec = GameSession.TunedSpec(Vehicle);
            _specs.text = Strings.Get("specs", spec.Torque.Peaks(spec.IdleRpm, spec.RedlineRpm).hp, spec.MassKg, spec.GearRatios.Length, Strings.Get("drive_" + Vehicle.layout));
            long missing = Vehicle.priceCredits - g.Credits;
            _buy.text = missing > 0 ? Strings.Get("missing", missing) : Strings.Get("buy", Vehicle.priceCredits);
            _buy.GetComponentInParent<Button>(true).interactable = missing <= 0;
            _buy.transform.parent.gameObject.SetActive(!owned);

            trophies.Show(g.Car.trophies);
            var c = GameSession.ChosenClass;
            bool allowed = GameSession.Allowed(c);
            double time = GameSession.MatchSeconds();
            _class.text = Strings.Get("class_" + c);
            _rules.text = Strings.Get((allowed ? "rules_" : "reject_") + c);
            _rules.color = allowed ? Brand.Ice : Brand.Red;
            _category.text = c == RaceClass.Index ? Strings.Get("index_line", RaceRules.IndexFor(time), time)
                : c == RaceClass.Bracket ? Strings.Get("dial_line", GameSession.DialIn(time), time)
                : Strings.Get("category_line", Strings.Get("tier_" + TimeCategory.For(time)), Range(TimeCategory.For(time)), time);
            _category.rectTransform.anchorMin = new Vector2(c == RaceClass.Bracket ? 0.2f : 0.03f, _category.rectTransform.anchorMin.y);
            _category.rectTransform.anchorMax = new Vector2(c == RaceClass.Bracket ? 0.8f : 0.97f, _category.rectTransform.anchorMax.y);
            _dialDown.SetActive(c == RaceClass.Bracket);
            _dialUp.SetActive(c == RaceClass.Bracket);
            _race.GetComponentInParent<Button>(true).interactable = allowed;

            _drive.text = Strings.Get("final_drive", Vehicle.finalDrive * TuningSetup.ClampFinalDrive(g.Car.finalDriveScale));
            _upgrades.text = Strings.Get(!owned ? "buy_first" : g.SetupLocked ? "cup_lock_short" : "open_upgrades");
            _upgrades.GetComponentInParent<Button>(true).interactable = owned && !g.SetupLocked;
            _driveDown.interactable = _driveUp.interactable = !g.SetupLocked;
            _cup.text = g.InCup ? Strings.Get("cup_resume", Strings.Get("round_" + g.Data.cup.round)) : Strings.Get("cup");
            _openStyle.text = Strings.Get("style");
            _openStyle.GetComponentInParent<Button>(true).interactable = owned;
            _shift.text = Strings.Get(g.Data.automaticShift ? "auto" : "manual");
            _language.text = Strings.Get("language");
            _volume.text = Strings.Get("volume", Mathf.RoundToInt(g.Data.volume * 100));
            string level = Strings.Get("graphics_" + PerformanceProfile.Level);
            _graphics.text = Strings.Get("graphics", PerformanceProfile.Choice == PerformanceProfile.Auto ? Strings.Get("graphics_auto", level) : level);
            _race.text = Strings.Get(owned ? "race" : "test_drive");
            _tutorial.text = Strings.Get("tutorial");
        }

        private static string Range(int tier) => tier == 0 ? Strings.Get("range_slow", TimeCategory.Quick(0))
            : tier == TimeCategory.Count - 1 ? Strings.Get("range_quick", TimeCategory.Slow(tier))
            : Strings.Get("range", TimeCategory.Quick(tier), TimeCategory.Slow(tier));
    }
}

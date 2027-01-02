using System;
using Revkora.Core;
using Revkora.Garage;
using Revkora.Persistence;
using Revkora.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Revkora.UI
{
    /// <summary>Paint, wheels, plate and flag for the selected car. Everything is free except wheel designs, which are bought once for all cars.</summary>
    public sealed class StylePanel : MonoBehaviour
    {
        public enum Tab { Paint, Wheels, Plate }

        private static readonly Color Chosen = Brand.Orange, Idle = new Color(1, 1, 1, 0.18f);

        private VehicleStyle _style;
        private Action _changed;
        private string _previewWheels;
        private readonly TextMeshProUGUI[] _tabs = new TextMeshProUGUI[3], _finishes = new TextMeshProUGUI[3];
        private readonly GameObject[] _pages = new GameObject[3];
        private readonly Image[] _paints = new Image[StyleOptions.Paints.Length], _rims = new Image[StyleOptions.Rims.Length];
        private TextMeshProUGUI[] _wheels;
        private TextMeshProUGUI _title, _back, _buy, _wheelNote, _paintNote, _rimNote, _plateNote, _flagName, _plateTitle, _flagTitle;
        private TMP_InputField _plate;
        private RawImage _flag;

        public Tab Page { get; private set; }
        private static GarageService G => GameSession.Garage;

        public static StylePanel Create(Transform ui, Action changed, Action close)
        {
            var card = UiFactory.Card(ui, "Style", new Rect(0.63f, 0.03f, 0.35f, 0.84f));
            var panel = card.gameObject.AddComponent<StylePanel>();
            panel._changed = changed;
            panel.Build(close);
            card.gameObject.SetActive(false);
            return panel;
        }

        public void SetCar(VehicleStyle style)
        {
            _style = style;
            _previewWheels = G.Car.wheels;
            Refresh();
        }

        private void Build(Action close)
        {
            var t = transform;
            _title = UiFactory.Text(t, "Title", new Rect(0.04f, 0.915f, 0.6f, 0.07f), 40, Brand.Ice, style: FontStyles.Bold);
            _back = UiFactory.Button(t, "CloseStyle", new Rect(0.72f, 0.91f, 0.24f, 0.075f), () => close());
            for (int i = 0; i < 3; i++)
            {
                var tab = (Tab)i;
                _tabs[i] = UiFactory.Button(t, "Tab" + tab, new Rect(0.04f + i * 0.31f, 0.8f, 0.3f, 0.09f), () => Open(tab));
                _pages[i] = UiFactory.Child(t, "Page" + tab, new Rect(0.04f, 0.03f, 0.92f, 0.75f)).gameObject;
            }

            var paint = _pages[0].transform;
            _paintNote = UiFactory.Text(paint, "Note", new Rect(0, 0.9f, 1, 0.08f), 28, Brand.Ice);
            for (int i = 0; i < _paints.Length; i++)
            {
                int k = i;
                _paints[i] = Swatch(paint, "Paint" + i, new Rect(i % 4 * 0.255f, 0.67f - i / 4 * 0.23f, 0.235f, 0.21f), StyleOptions.Paints[i], () => Edit(c => c.paint = StyleOptions.Paints[k]));
            }
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                _finishes[i] = UiFactory.Button(paint, "Finish" + i, new Rect(i * 0.34f, 0.03f, 0.32f, 0.14f), () => Edit(c => c.finish = k));
            }

            var wheels = _pages[1].transform;
            var styles = WheelCatalog.Default.styles;
            _wheels = new TextMeshProUGUI[styles.Length + 1];
            for (int i = 0; i < _wheels.Length; i++)
            {
                string id = i == 0 ? "" : styles[i - 1].id;
                _wheels[i] = UiFactory.Button(wheels, "Wheel" + i, new Rect(i % 3 * 0.34f, 0.8f - i / 3 * 0.2f, 0.32f, 0.18f), () => PreviewWheels(id));
            }
            _rimNote = UiFactory.Text(wheels, "Note", new Rect(0, 0.49f, 1, 0.08f), 28, Brand.Ice);
            for (int i = 0; i < _rims.Length; i++)
            {
                int k = i;
                _rims[i] = Swatch(wheels, "Rim" + i, new Rect(i * 0.17f, 0.31f, 0.15f, 0.16f), StyleOptions.Rims[i], () => Edit(c => c.rimColor = StyleOptions.Rims[k]));
            }
            _wheelNote = UiFactory.Text(wheels, "Price", new Rect(0, 0.03f, 0.44f, 0.18f), 28, Brand.Ice);
            _buy = UiFactory.Button(wheels, "BuyWheels", new Rect(0.46f, 0.03f, 0.54f, 0.18f), BuyWheels, true);

            var plate = _pages[2].transform;
            _plateTitle = UiFactory.Text(plate, "PlateTitle", new Rect(0, 0.88f, 1, 0.1f), 30, Brand.Orange, style: FontStyles.Bold);
            _plate = UiFactory.Input(plate, "PlateInput", new Rect(0, 0.69f, 1, 0.18f), PlateText.MaxLength);
            _plate.onValidateInput = (text, at, c) => char.ToUpperInvariant(c) is var u && (u >= 'A' && u <= 'Z' || u >= '0' && u <= '9' || u == ' ' || u == '-') ? u : '\0';
            _plate.onEndEdit.AddListener(text => Edit(c => c.plate = PlateText.Clean(text)));
            _plateNote = UiFactory.Text(plate, "Note", new Rect(0, 0.57f, 1, 0.11f), 24, Brand.Ice);
            _flagTitle = UiFactory.Text(plate, "FlagTitle", new Rect(0, 0.45f, 1, 0.1f), 30, Brand.Orange, style: FontStyles.Bold);
            UiFactory.Button(plate, "FlagPrev", new Rect(0, 0.14f, 0.16f, 0.28f), () => StepFlag(-1)).text = "<";
            UiFactory.Button(plate, "FlagNext", new Rect(0.84f, 0.14f, 0.16f, 0.28f), () => StepFlag(1)).text = ">";
            _flag = UiFactory.Child(plate, "Flag", new Rect(0.27f, 0.14f, 0.46f, 0.28f)).gameObject.AddComponent<RawImage>();
            _flag.raycastTarget = false;
            _flagName = UiFactory.Text(plate, "FlagName", new Rect(0.1f, 0.01f, 0.8f, 0.1f), 30, Brand.Ice, TextAlignmentOptions.Center);
        }

        private static Image Swatch(Transform parent, string name, Rect r, string hex, UnityEngine.Events.UnityAction pick)
        {
            var label = UiFactory.Button(parent, name, r, pick);
            var edge = label.transform.parent.GetComponent<Image>();
            var fill = UiFactory.Skin(UiFactory.Panel(edge.transform, "Colour", new Rect(0.07f, 0.09f, 0.86f, 0.82f), StyleOptions.Color(hex) ?? Brand.Asphalt), "button");
            fill.raycastTarget = false;
            label.transform.SetAsLastSibling();
            return edge;
        }

        public void Open(Tab page)
        {
            Page = page;
            // Leaving the wheels page drops a design that was only being looked at.
            _previewWheels = G.Car.wheels;
            Refresh();
        }

        private void Edit(Action<CarSave> change)
        {
            G.EditStyle(change);
            Refresh();
        }

        /// <summary>An owned design is fitted at once; any other is only shown on the car.</summary>
        public void PreviewWheels(string id)
        {
            _previewWheels = id;
            if (G.OwnsWheels(id)) G.EditStyle(c => c.wheels = id);
            Refresh();
        }

        private void BuyWheels()
        {
            var style = WheelCatalog.Default.Find(_previewWheels);
            if (style == null || !G.TryBuyWheels(style.id, style.priceCredits)) return;
            PreviewWheels(style.id);
            _changed();
        }

        public void StepFlag(int direction)
        {
            int n = StyleOptions.Flags.Length, i = Mathf.Max(0, Array.IndexOf(StyleOptions.Flags, G.Data.flag));
            G.SetFlag(StyleOptions.Flags[(i + direction + n) % n]);
            Refresh();
            _changed();
        }

        private void Refresh()
        {
            if (_style == null) return;
            var car = G.Car;
            var look = StyleOptions.Player();
            if (G.OwnsSelected) look.Wheels = WheelCatalog.Default.Find(_previewWheels);
            _style.Apply(look);

            _title.text = Strings.Get("style");
            _back.text = Strings.Get("close");
            for (int i = 0; i < 3; i++)
            {
                _tabs[i].text = Strings.Get("style_" + (Tab)i);
                UiFactory.Select(_tabs[i], i == (int)Page);
                _pages[i].SetActive(i == (int)Page);
                _finishes[i].text = Strings.Get("finish_" + (PaintFinish)i);
                UiFactory.Select(_finishes[i], i == car.finish);
            }
            _paintNote.text = Strings.Get("paint_note");
            _rimNote.text = Strings.Get("rim_note");
            Mark(_paints, StyleOptions.Paints, car.paint);
            Mark(_rims, StyleOptions.Rims, car.rimColor);

            var styles = WheelCatalog.Default.styles;
            for (int i = 0; i < _wheels.Length; i++)
            {
                string id = i == 0 ? "" : styles[i - 1].id;
                string state = id == car.wheels ? Strings.Get("installed") : G.OwnsWheels(id) ? Strings.Get("owned") : Strings.Get("credits", styles[i - 1].priceCredits);
                _wheels[i].text = Strings.Get("wheel_" + id) + "\n<size=65%>" + state + "</size>";
                UiFactory.Select(_wheels[i], id == _previewWheels);
            }
            var shown = styles[0];
            bool sale = !G.OwnsWheels(_previewWheels) && (shown = WheelCatalog.Default.Find(_previewWheels)) != null;
            _buy.transform.parent.gameObject.SetActive(sale);
            _wheelNote.text = Strings.Get(sale ? "wheel_preview" : "wheel_all");
            if (sale)
            {
                long missing = shown.priceCredits - G.Credits;
                _buy.text = missing > 0 ? Strings.Get("missing", missing) : Strings.Get("buy", shown.priceCredits);
                _buy.GetComponentInParent<Button>(true).interactable = missing <= 0;
            }

            _plateTitle.text = Strings.Get("plate_title");
            _plateNote.text = Strings.Get("plate_note");
            _plate.SetTextWithoutNotify(car.plate);
            _flagTitle.text = Strings.Get("flag_title");
            _flag.texture = StyleOptions.Flag(G.Data.flag);
            _flag.enabled = _flag.texture != null;
            _flagName.text = Strings.Get("flag_" + G.Data.flag);
        }

        private static void Mark(Image[] swatches, string[] values, string current)
        {
            for (int i = 0; i < swatches.Length; i++)
            {
                swatches[i].color = values[i] == current ? Chosen : Idle;
                swatches[i].GetComponentInChildren<TextMeshProUGUI>(true).text = i == 0 ? Strings.Get("factory") : "";
            }
        }
    }
}

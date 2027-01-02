using System;
using System.Collections;
using System.Collections.Generic;
using Revkora.Audio;
using Revkora.Core;
using Revkora.Physics;
using Revkora.Racing;
using Revkora.Tuning;
using Revkora.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Revkora.UI
{
    /// <summary>Upgrade shop with a dynamometer. Selecting a part previews it; nothing changes until it is bought or installed.</summary>
    public sealed class UpgradePanel : MonoBehaviour
    {
        private const float PullSeconds = 4.5f, CoastSeconds = 0.9f;
        private static readonly UpgradeSlot[] Slots = (UpgradeSlot[])Enum.GetValues(typeof(UpgradeSlot));

        private VehicleDefinition _vehicle;
        private VehicleVisual _visual;
        private Action _changed;
        private DynoChart _chart, _screen;
        private CarAudio _audio;
        private TextMeshProUGUI _title, _peaks, _compare, _time, _action, _dyno, _back, _legend, _screenText;
        private readonly TextMeshProUGUI[] _slots = new TextMeshProUGUI[Slots.Length];
        private readonly TextMeshProUGUI[] _options = new TextMeshProUGUI[3];
        private float _wheelTravel;

        public UpgradeSlot Slot { get; private set; }
        public int Level { get; private set; }
        public bool Pulling { get; private set; }

        public static UpgradePanel Create(Transform ui, VehicleDefinition vehicle, VehicleVisual visual, Action changed, Action close)
        {
            var card = UiFactory.Card(ui, "Upgrades", new Rect(0.55f, 0.03f, 0.43f, 0.84f));
            var panel = card.gameObject.AddComponent<UpgradePanel>();
            panel._vehicle = vehicle;
            panel._visual = visual;
            panel._changed = changed;
            panel.Build(close);
            panel.BuildScreen();
            panel.Select(UpgradeSlot.Engine);
            card.gameObject.SetActive(false);
            return panel;
        }

        private void Build(Action close)
        {
            var t = transform;
            _title = UiFactory.Text(t, "Title", new Rect(0.04f, 0.915f, 0.5f, 0.07f), 40, Brand.Ice, style: FontStyles.Bold);
            _back = UiFactory.Button(t, "CloseUpgrades", new Rect(0.72f, 0.91f, 0.24f, 0.075f), () => close());

            _peaks = UiFactory.Text(t, "Peaks", new Rect(0.1f, 0.85f, 0.45f, 0.05f), 30, Brand.Ice, style: FontStyles.Bold);
            _legend = UiFactory.Text(t, "Legend", new Rect(0.52f, 0.85f, 0.44f, 0.05f), 22, Brand.Ice, TextAlignmentOptions.MidlineRight);
            var plot = UiFactory.Child(t, "Plot", new Rect(0.1f, 0.575f, 0.86f, 0.265f));
            _chart = plot.gameObject.AddComponent<DynoChart>();
            _chart.raycastTarget = false;
            for (int v = 60; v <= 180; v += 60)
                UiFactory.Text(t, "Y" + v, new Rect(0.02f, 0.575f + 0.265f * v / DynoChart.Top - 0.015f, 0.07f, 0.03f), 20, Brand.Ice, TextAlignmentOptions.MidlineRight).text = v.ToString();
            for (int k = 1; k <= 7; k++)
                UiFactory.Text(t, "X" + k, new Rect(0.06f + 0.86f * (k - 1) / 6, 0.54f, 0.08f, 0.03f), 20, Brand.Ice, TextAlignmentOptions.Center).text = k + "k";

            for (int i = 0; i < Slots.Length; i++)
            {
                var slot = Slots[i];
                _slots[i] = UiFactory.Button(t, "Slot" + slot, new Rect(0.04f + i % 4 * 0.2325f, 0.445f - i / 4 * 0.095f, 0.2225f, 0.085f), () => Select(slot));
            }
            _dyno = UiFactory.Button(t, "Dyno", new Rect(0.04f + 3 * 0.2325f, 0.35f, 0.2225f, 0.085f), StartPull);
            for (int i = 0; i < _options.Length; i++)
            {
                int level = i;
                _options[i] = UiFactory.Button(t, "Level" + i, new Rect(0.04f + i * 0.31f, 0.225f, 0.3f, 0.105f), () => Preview(level));
            }
            _compare = UiFactory.Text(t, "Compare", new Rect(0.04f, 0.165f, 0.92f, 0.05f), 26, Brand.Ice);
            _time = UiFactory.Text(t, "Time", new Rect(0.04f, 0.03f, 0.48f, 0.12f), 34, Brand.Green, style: FontStyles.Bold);
            _action = UiFactory.Button(t, "Action", new Rect(0.54f, 0.03f, 0.42f, 0.12f), Apply, true);
        }

        /// <summary>Live picture over the baked monitor of the workshop dynamometer.</summary>
        private void BuildScreen()
        {
            var go = new GameObject("Dyno Screen", typeof(Canvas));
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(640, 414);
            rt.localScale = Vector3.one * (1.02f / 640);
            rt.SetPositionAndRotation(new Vector3(2.55f, 1.45f, -2.31f), Quaternion.Euler(0, 180, 0));
            UiFactory.Panel(rt, "Glass", new Rect(0, 0, 1, 1), new Color(0.03f, 0.05f, 0.08f));
            _screenText = UiFactory.Text(rt, "Values", new Rect(0.05f, 0.76f, 0.9f, 0.2f), 62, Brand.Ice, style: FontStyles.Bold);
            _screen = UiFactory.Child(rt, "Plot", new Rect(0.05f, 0.06f, 0.9f, 0.68f)).gameObject.AddComponent<DynoChart>();
            _screen.Thickness = 9;
            _screen.raycastTarget = false;
        }

        private static Garage.GarageService G => GameSession.Garage;

        private PartSpec Selected => Level == 0 ? null : PartCatalog.Default.Find(Slot, Level);

        public void Select(UpgradeSlot slot)
        {
            Slot = slot;
            Preview(G.Equipped(slot)?.level ?? 0);
        }

        public void Preview(int level)
        {
            StopPull();
            Level = level;
            Refresh();
        }

        /// <summary>Buys, installs or removes the previewed part.</summary>
        public void Apply()
        {
            StopPull();
            var part = Selected;
            if (part == null) G.Unequip(Slot);
            else if (!G.Owns(part.id)) G.TryBuy(part);
            else G.Equip(part);
            Refresh();
            _changed();
        }

        private VehicleSpec PreviewSpec()
        {
            var parts = new List<PartSpec>();
            foreach (var p in G.Installed()) if (p.slot != Slot) parts.Add(p);
            if (Selected != null) parts.Add(Selected);
            return GameSession.TunedSpec(_vehicle, parts);
        }

        public void Refresh()
        {
            var equipped = G.Equipped(Slot);
            bool installed = (equipped?.level ?? 0) == Level;
            var now = GameSession.TunedSpec(_vehicle);
            var next = PreviewSpec();
            var before = installed ? GameSession.TunedSpec(_vehicle, Array.Empty<PartSpec>()) : now;

            _title.text = Strings.Get("upgrades");
            _back.text = Strings.Get("close");
            _dyno.text = Strings.Get("dyno");
            _legend.text = Strings.Get(installed ? "dyno_stock" : "dyno_now");
            _chart.Show(before.Torque, next.Torque);
            _chart.Progress = 1;
            ShowPeaks(next, next.RedlineRpm);
            ShowScreen(now);

            for (int i = 0; i < Slots.Length; i++)
            {
                int level = G.Equipped(Slots[i])?.level ?? 0;
                _slots[i].text = Strings.Get("slot_" + Slots[i]) + "\n<size=70%>" + Strings.Get("level_" + level) + "</size>";
                _slots[i].color = Slots[i] == Slot ? Brand.Orange : Brand.Ice;
            }
            for (int i = 0; i < _options.Length; i++)
            {
                var part = i == 0 ? null : PartCatalog.Default.Find(Slot, i);
                string state = (equipped?.level ?? 0) == i ? Strings.Get("installed")
                    : part == null || G.Owns(part.id) ? Strings.Get("owned") : Strings.Get("credits", part.priceCredits);
                _options[i].text = Strings.Get("level_" + i) + "\n<size=75%>" + state + "</size>";
                _options[i].color = i == Level ? Brand.Orange : Brand.Ice;
            }

            _compare.text = Compare(before, next);
            double was = PerformanceEstimate.Run(before).ElapsedSeconds, will = PerformanceEstimate.Run(next).ElapsedSeconds;
            _time.text = Strings.Get("et_estimate", was, will);
            _time.color = will <= was + 0.0005 ? Brand.Green : Brand.Red;

            var chosen = Selected;
            bool owned = chosen == null || G.Owns(chosen.id);
            long missing = owned ? 0 : chosen.priceCredits - G.Credits;
            _action.text = installed ? Strings.Get("installed") : owned ? Strings.Get(chosen == null ? "fit_stock" : "install")
                : missing > 0 ? Strings.Get("missing", missing) : Strings.Get("buy", chosen.priceCredits);
            _action.GetComponentInParent<Button>().interactable = !installed && missing <= 0;
        }

        private static string Compare(VehicleSpec a, VehicleSpec b)
        {
            var (hpA, nmA) = a.Torque.Peaks(a.IdleRpm, a.RedlineRpm);
            var (hpB, nmB) = b.Torque.Peaks(b.IdleRpm, b.RedlineRpm);
            var lines = new List<string>();
            void Add(string key, double x, double y, string format)
            {
                string from = x.ToString(format), to = y.ToString(format);
                if (from != to) lines.Add(Strings.Get(key, from, to));
            }
            Add("cmp_hp", hpA, hpB, "0");
            Add("cmp_nm", nmA, nmB, "0");
            Add("cmp_kg", a.MassKg, b.MassKg, "0");
            Add("cmp_shift", a.ShiftDelaySeconds * 1000, b.ShiftDelaySeconds * 1000, "0");
            Add("cmp_grip", a.TireGrip, b.TireGrip, "0.00");
            return lines.Count == 0 ? Strings.Get("cmp_none") : string.Join("     ", lines);
        }

        private void ShowPeaks(VehicleSpec spec, double untilRpm)
        {
            var (hp, nm) = spec.Torque.Peaks(spec.IdleRpm, Math.Max(spec.IdleRpm, untilRpm));
            _peaks.text = Strings.Get("dyno_peaks", hp, nm);
        }

        private void ShowScreen(VehicleSpec spec)
        {
            var (hp, nm) = spec.Torque.Peaks(spec.IdleRpm, spec.RedlineRpm);
            _screenText.text = Strings.Get("dyno_peaks", hp, nm);
            _screen.Show(_vehicle.ToSpec().Torque, spec.Torque);
            _screen.Progress = 1;
        }

        public void StartPull()
        {
            if (Pulling) { Preview(Level); return; }
            StartCoroutine(Pull());
        }

        private void StopPull()
        {
            StopAllCoroutines();
            Pulling = false;
            if (_audio != null) _audio.gameObject.SetActive(false);
        }

        private void OnDisable() => StopPull();

        /// <summary>Full-throttle sweep of the previewed setup, drawing the curve as it is measured.</summary>
        private IEnumerator Pull()
        {
            Pulling = true;
            var spec = PreviewSpec();
            float boost = Slot == UpgradeSlot.Turbo ? Level * 0.5f : GameSession.Boost;
            if (_audio == null) _audio = new GameObject("Dyno Audio", typeof(AudioSource)).AddComponent<CarAudio>();
            _audio.gameObject.SetActive(true);
            _screen.Show(_vehicle.ToSpec().Torque, spec.Torque);
            for (float t = 0; t < PullSeconds + CoastSeconds; t += Time.deltaTime)
            {
                bool pulling = t < PullSeconds;
                float p = Mathf.Clamp01(t / PullSeconds);
                float rpm = pulling ? Mathf.Lerp(DynoChart.MinRpm, DynoChart.MaxRpm, p)
                    : Mathf.Lerp(DynoChart.MaxRpm, (float)spec.IdleRpm, (t - PullSeconds) / CoastSeconds);
                _chart.Progress = _screen.Progress = p;
                ShowPeaks(spec, Math.Min(rpm, spec.RedlineRpm));
                if (pulling) _screenText.text = _peaks.text;
                else ShowPeaks(spec, spec.RedlineRpm);
                float fade = pulling ? 1 : 1 - (t - PullSeconds) / CoastSeconds;
                _audio.Synth.Set(rpm, pulling ? 1 : 0, false, GameSession.Garage.Data.volume * fade, boost);
                _wheelTravel += rpm / 7000 * 22 * Time.deltaTime;
                _visual.SetDistance(_wheelTravel);
                yield return null;
            }
            StopPull();
            Refresh();
        }
    }
}

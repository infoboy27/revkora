using System;
using Revkora.Core;
using Revkora.Racing;
using Revkora.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Revkora.UI
{
    /// <summary>Cup entry, bracket and the trophies of the selected car.</summary>
    public sealed class CupPanel : MonoBehaviour
    {
        private static readonly float[] ColumnX = { 0.02f, 0.28f, 0.54f };
        private const float ColumnWidth = 0.22f, Top = 0.79f, Step = 0.0975f;

        private Action _race;
        private readonly TextMeshProUGUI[][] _names = new TextMeshProUGUI[Cup.Rounds][];
        private TextMeshProUGUI _title, _back, _info, _trophies, _action, _leave;
        private readonly TextMeshProUGUI[] _rounds = new TextMeshProUGUI[Cup.Rounds];
        private GameObject _bracket;
        private TextMeshProUGUI _champion;
        /// <summary>One connector per driver: out of the box, along the pair and into the next round.</summary>
        private readonly Image[][][] _lines = new Image[Cup.Rounds - 1][][];

        public static CupPanel Create(Transform ui, Action race, Action close)
        {
            var card = UiFactory.Card(ui, "Cup", new Rect(0.03f, 0.04f, 0.94f, 0.82f));
            var panel = card.gameObject.AddComponent<CupPanel>();
            panel._race = race;
            panel.Build(close);
            card.gameObject.SetActive(false);
            return panel;
        }

        private void Build(Action close)
        {
            var t = transform;
            _title = UiFactory.Text(t, "Title", new Rect(0.02f, 0.9f, 0.72f, 0.08f), 44, Brand.Ice, style: FontStyles.Bold);
            _back = UiFactory.Button(t, "CloseCup", new Rect(0.87f, 0.905f, 0.11f, 0.075f), () => close());
            _bracket = UiFactory.Child(t, "Bracket", new Rect(0, 0, 1, 1)).gameObject;
            for (int r = 0; r < Cup.Rounds; r++)
            {
                _rounds[r] = UiFactory.Text(_bracket.transform, "Round" + r, new Rect(ColumnX[r], 0.83f, ColumnWidth, 0.06f), 28, Brand.Orange, TextAlignmentOptions.Center, FontStyles.Bold);
                int count = Cup.Drivers >> r;
                _names[r] = new TextMeshProUGUI[count];
                for (int i = 0; i < count; i++)
                {
                    float centre = Centre(r, i);
                    var box = UiFactory.Skin(UiFactory.Panel(_bracket.transform, $"Slot{r}_{i}", new Rect(ColumnX[r], centre - 0.0415f, ColumnWidth, 0.083f), Brand.Asphalt), "button");
                    _names[r][i] = UiFactory.Text(box.transform, "Name", new Rect(0.06f, 0.06f, 0.9f, 0.88f), 25, Brand.Ice);
                }
            }
            for (int r = 0; r < _lines.Length; r++)
            {
                _lines[r] = new Image[Cup.Drivers >> r][];
                for (int i = 0; i < _lines[r].Length; i++) _lines[r][i] = Connector(r, i);
            }
            // Between the two finalists: what this cup is about.
            float middle = Centre(Cup.Rounds - 1, 0) / 2 + Centre(Cup.Rounds - 1, 1) / 2;
            var prize = UiFactory.Panel(_bracket.transform, "Prize", new Rect(ColumnX[2], middle - 0.035f, ColumnWidth, 0.11f), Brand.Orange);
            UiFactory.Skin(prize, "icon_trophy").preserveAspect = true;
            _champion = UiFactory.Text(_bracket.transform, "Champion", new Rect(ColumnX[2], middle - 0.085f, ColumnWidth, 0.045f), 26, Brand.Orange, TextAlignmentOptions.Center, FontStyles.Bold);
            _info = UiFactory.Text(t, "Info", new Rect(0.785f, 0.53f, 0.2f, 0.35f), 27, Brand.Ice, TextAlignmentOptions.TopLeft);
            _trophies = UiFactory.Text(t, "Trophies", new Rect(0.785f, 0.27f, 0.2f, 0.25f), 25, Brand.Orange, TextAlignmentOptions.TopLeft);
            _action = UiFactory.Button(t, "CupRace", new Rect(0.785f, 0.13f, 0.195f, 0.13f), Act, true);
            _leave = UiFactory.Button(t, "LeaveCup", new Rect(0.785f, 0.03f, 0.195f, 0.08f), Leave);
        }

        private static float Centre(int round, int i)
        {
            float centre = Top - ((i + 0.5f) * (1 << round) - 0.5f) * Step;
            // Pairs sit closer together, so each race reads as one group.
            return round > 0 ? centre : centre + (i % 2 == 0 ? -0.006f : 0.006f);
        }

        private Image[] Connector(int round, int i)
        {
            float x0 = ColumnX[round] + ColumnWidth, x1 = ColumnX[round + 1], middle = (x0 + x1) / 2, from = Centre(round, i), to = Centre(round + 1, i / 2);
            Image Line(float xa, float ya, float xb, float yb)
            {
                var line = UiFactory.Panel(_bracket.transform, $"Line{round}_{i}", Rect.MinMaxRect(Mathf.Min(xa, xb), Mathf.Min(ya, yb), Mathf.Max(xa, xb), Mathf.Max(ya, yb)), Brand.Ice);
                line.rectTransform.offsetMin = -Vector2.one;
                line.rectTransform.offsetMax = Vector2.one;
                line.transform.SetAsFirstSibling();
                return line;
            }
            return new[] { Line(x0, from, middle, from), Line(middle, from, middle, to), Line(middle, to, x1, to) };
        }

        private void Act()
        {
            if (GameSession.Garage.InCup) { _race(); return; }
            GameSession.EnterCup(UnityEngine.Random.Range(0, int.MaxValue));
            Refresh();
        }

        private void Leave()
        {
            GameSession.Garage.LeaveCup();
            Refresh();
        }

        public void Refresh()
        {
            var g = GameSession.Garage;
            var cup = GameSession.Cup;
            bool running = cup != null;
            var c = running ? cup.Class : GameSession.ChosenClass;
            int tier = running ? cup.Tier : TimeCategory.For(GameSession.MatchSeconds());
            _title.text = Strings.Get("cup_title", Strings.Get("class_" + c), Strings.Get("tier_" + tier));
            _back.text = Strings.Get("close");
            _bracket.SetActive(running);
            string carId = running ? g.Data.cup.carId : g.Car.id;
            string car = VehicleCatalog.Default.Find(carId).displayName;
            _info.rectTransform.anchorMin = new Vector2(running ? 0.785f : 0.03f, _info.rectTransform.anchorMin.y);
            _info.fontSize = _info.fontSizeMax = running ? 27 : 36;
            string prize = Strings.Get("cup_prize", Cup.Prize(tier, !g.WonCup((int)c, tier)));
            _info.text = running ? $"<b>{car}</b>\n{prize}\n\n{Strings.Get("cup_locked")}" : $"<b>{car}</b>\n{prize}\n\n{Strings.Get("cup_rules")}";
            var trophies = g.Data.cars.Find(s => s.id == carId)?.trophies;
            _trophies.text = trophies == null || trophies.Count == 0 ? Strings.Get("no_trophies") : Strings.Get("trophies");
            if (trophies != null)
                for (int i = trophies.Count - 1, shown = 0; i >= 0 && shown < 4; i--, shown++)
                    _trophies.text += $"\n<color=#D6E4EF>{Strings.Get("class_" + (RaceClass)trophies[i].raceClass)} · {Strings.Get("tier_" + trophies[i].tier)}  x{trophies[i].count}</color>";
            bool can = running || g.OwnsSelected && GameSession.Allowed(c);
            _action.text = running ? Strings.Get("cup_race", Strings.Get("round_" + g.Data.cup.round)) : Strings.Get(can ? "cup_enter" : g.OwnsSelected ? "cup_illegal" : "cup_own");
            _action.GetComponentInParent<Button>(true).interactable = can;
            _leave.text = Strings.Get("cup_leave");
            _leave.transform.parent.gameObject.SetActive(running);
            if (!running) return;

            int round = g.Data.cup.round;
            _champion.text = Strings.Get("champion_slot");
            for (int r = 0; r < Cup.Rounds; r++)
            {
                string name = Strings.Get("round_" + r);
                _rounds[r].text = r == round ? Strings.Get("round_now", name) : name;
                _rounds[r].color = r == round ? Brand.Orange : Brand.Ice;
                _rounds[r].alpha = r > round ? 0.5f : 1;
                for (int i = 0; i < _names[r].Length; i++)
                {
                    bool known = r <= round;
                    int slot = known ? cup.Slots(r)[i] : -1;
                    bool lost = r < round && cup.Slots(r + 1)[i / 2] != slot;
                    var label = _names[r][i];
                    label.text = !known ? "" : slot == 0 ? $"<b>{Strings.Get("lane_you")}</b>\n<size=80%>{car} · {cup.PlayerSeconds:0.00} s</size>"
                        : $"{GameSession.DriverName(cup, slot)}\n<size=80%>{VehicleCatalog.Default.Find(cup.Rival(slot).Car.Id).displayName} · {cup.Rival(slot).EstimatedSeconds:0.00} s</size>";
                    label.fontStyle = lost ? FontStyles.Strikethrough : FontStyles.Normal;
                    label.alpha = lost ? 0.4f : 1;
                    var box = label.transform.parent.GetComponent<Image>();
                    box.color = slot == 0 ? Brand.Orange : Brand.Asphalt;
                    label.color = slot == 0 ? Brand.Carbon : new Color(Brand.Ice.r, Brand.Ice.g, Brand.Ice.b, label.alpha);
                    if (r == _lines.Length) continue;
                    bool won = r < round && !lost;
                    var colour = won && slot == 0 ? Brand.Orange : Brand.Ice;
                    colour.a = won ? 1 : 0.25f;
                    foreach (var line in _lines[r][i])
                    {
                        line.color = colour;
                        // The way of a winner stays above the lines of the drivers it beat.
                        if (won) line.transform.SetSiblingIndex(_bracket.transform.childCount - 1);
                    }
                }
            }
        }
    }
}

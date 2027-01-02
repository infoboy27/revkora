using System.Collections.Generic;
using Revkora.Persistence;
using Revkora.Vehicles;
using UnityEngine;

namespace Revkora.UI
{
    /// <summary>Paint, rim and flag choices, and the look they produce from a save. Index 0 is always the factory option.</summary>
    public static class StyleOptions
    {
        public static readonly string[] Paints = { "", "#EEF1F4", "#0C0E12", "#5A626B", "#B3121D", "#F97316", "#F2C230", "#1F8F4E", "#0E7C86", "#1A4FB4", "#5B2A91", "#D64C8A" };
        public static readonly string[] Rims = { "", "#14171B", "#F0F2F4", "#8A5A2B", "#F97316", "#B3121D" };
        public static readonly string[] Flags = { "", "race", "do", "pr", "us", "co", "ve", "pa", "cu", "ar", "cl", "pe", "cr", "hn", "gt", "bo", "ht", "es", "it", "fr", "de", "jp" };

        private static readonly Dictionary<string, Texture2D> Loaded = new Dictionary<string, Texture2D>();

        public static Color? Color(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : (Color?)null;

        public static Texture2D Flag(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (!Loaded.TryGetValue(id, out var texture) || texture == null) Loaded[id] = texture = Resources.Load<Texture2D>("Flags/" + id);
            return texture;
        }

        public static CarLook Look(CarSave car, string flag) => new CarLook
        {
            Paint = Color(car.paint), Finish = (PaintFinish)Mathf.Clamp(car.finish, 0, 2), Rims = Color(car.rimColor),
            Wheels = WheelCatalog.Default.Find(car.wheels), Plate = car.plate, Flag = Flag(flag)
        };

        /// <summary>Cars that are not owned are shown as they leave the factory.</summary>
        public static CarLook Player() => GameSession.Garage.OwnsSelected ? Look(GameSession.Garage.Car, GameSession.Garage.Data.flag) : default;

        /// <summary>Repeatable cosmetics for a rival that never match the colour of the player's car.</summary>
        public static CarLook Rival(int seed, string plate, Color playerPaint)
        {
            var random = new System.Random(seed);
            int pick = random.Next(1, Paints.Length);
            while (TooSimilar(Color(Paints[pick]).Value, playerPaint)) pick = pick % (Paints.Length - 1) + 1;
            var styles = WheelCatalog.Default.styles;
            int wheels = random.Next(styles.Length + 1);
            return new CarLook
            {
                Paint = Color(Paints[pick]), Finish = (PaintFinish)random.Next(3), Rims = Color(Rims[random.Next(Rims.Length)]),
                Wheels = wheels < styles.Length ? styles[wheels] : null, Plate = plate, Flag = Flag(Flags[random.Next(1, Flags.Length)])
            };
        }

        private static bool TooSimilar(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.35f;
    }
}

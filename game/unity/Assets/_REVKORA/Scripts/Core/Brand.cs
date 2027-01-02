using UnityEngine;

namespace Revkora.Core
{
    /// <summary>Shift Mark A tokens; mirrors assets/branding/colors.json (PR #21).</summary>
    public static class Brand
    {
        public static readonly Color Carbon = Hex(0x11151B);
        public static readonly Color Asphalt = Hex(0x202833);
        public static readonly Color Orange = Hex(0xF97316);
        public static readonly Color Ice = Hex(0xD6E4EF);
        public static readonly Color Green = Hex(0x2EBB83);
        public static readonly Color Red = Hex(0xE25D60);

        private static Color Hex(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}
